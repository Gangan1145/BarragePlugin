using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Xna.Framework;
using Terraria;
using TShockAPI;

namespace BarragePlugin
{
    public class BarrageGenerator
    {
        private ProjectileTracker? _tracker;
        private static int _diagCounter;

        public BarrageGenerator(ProjectileTracker? tracker = null) => _tracker = tracker;
        public void SetTracker(ProjectileTracker? t) => _tracker = t;

        /// <summary>
        /// 寻找最近的非友善 NPC。
        /// 优先找"光标锁定"的目标（仿 playersuodi），没有则找最近。
        /// </summary>
        public static int FindBestTarget(Vector2 pos, TSPlayer? player = null, float range = 1000f)
        {
            int nearest = -1;
            float d = range;
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                var n = Main.npc[i];
                if (n == null || !n.active || n.friendly || n.dontTakeDamage) continue;
                float dist = Vector2.Distance(pos, n.Center);
                if (dist < d) { d = dist; nearest = i; }
            }
            return nearest;
        }

        /// <summary>
        /// 计算拦截预判方向。
        /// 仿 Nightshooter：弹速极快时预判少，弹速慢时预判多。
        /// 使用欠预判系数 0.85 避免飞过头（因为弹幕没有 AI 纠偏）。
        /// </summary>
        private static Vector2 CalculateInterceptDirection(Vector2 pos, float speed, NPC npc)
        {
            Vector2 toTarget = npc.Center - pos;
            float dist = toTarget.Length();

            if (dist < 1f || speed < 0.5f)
                return toTarget.Length() > 1f ? Vector2.Normalize(toTarget) : Vector2.UnitX;

            // 预判帧数 = 距离 / 弹速 × 0.85（欠预判，避免飞过头）
            float predictFrames = dist / speed * 0.85f;
            predictFrames = Math.Clamp(predictFrames, 1.5f, 25f);

            Vector2 predicted = toTarget + npc.velocity * predictFrames;
            return predicted.Length() > 1f ? Vector2.Normalize(predicted) : Vector2.Normalize(toTarget);
        }

        /// <summary>核心弹幕创建方法</summary>
        private int SpawnProjectile(float x, float y, float vx, float vy, int type, int damage, int owner,
            int durationFrames = 0, bool aimAtEnemy = false)
        {
            _tracker?.Record(owner, type, damage);

            Vector2 pos = new(x, y);
            Vector2 vel = new(vx, vy);
            float speed = vel.Length();

            if (aimAtEnemy)
            {
                int tgt = FindBestTarget(pos);
                if (tgt >= 0)
                {
                    var npc = Main.npc[tgt];
                    float effectiveSpeed = speed > 0.5f ? speed : 8f;
                    Vector2 dir = CalculateInterceptDirection(pos, effectiveSpeed, npc);
                    vel = dir * effectiveSpeed;

                    if (++_diagCounter % 60 == 0)
                        TShock.Log.ConsoleInfo(
                            $"[弹幕·瞄准] 目标=#{tgt}({npc.TypeName}) "
                            + $"距离={Vector2.Distance(pos, npc.Center):F0} "
                            + $"弹速={effectiveSpeed:F1} "
                            + $"NPC速度=({npc.velocity.X:F1},{npc.velocity.Y:F1}) "
                            + $"发射方向=({dir.X:F2},{dir.Y:F2})");
                }
                else if (speed < 0.5f)
                {
                    vel = Vector2.UnitX * 8f;
                }
            }

            int proj = Projectile.NewProjectile(null, pos.X, pos.Y, vel.X, vel.Y, type, damage, 0f, owner);
            if (proj >= 0 && proj < Main.maxProjectiles)
            {
                if (durationFrames > 0) Main.projectile[proj].timeLeft = durationFrames;
                Main.projectile[proj].netUpdate = true;
                NetMessage.SendData(27, -1, -1, null, proj);
            }
            return proj;
        }

        // ═══════ 公开入口 ═══════

        /// <summary>按预设释放弹幕（武器效果用）</summary>
        public void FirePreset(Vector2 center, int owner, Preset preset, bool aimAtEnemy, TSPlayer? player = null)
        {
            Main.QueueMainThreadAction(() =>
            {
                if (preset.发射原始) GenerateOriginal(center, owner, preset, aimAtEnemy, player);
                if (preset.子弹幕.是否触发 && preset.子弹幕.数量 > 0) GenerateChild(center, owner, preset, aimAtEnemy, player);
            });

            bool split = preset.分裂.是否触发 && preset.分裂.分裂次数 > 0
                && (preset.分裂.启用差度位 || preset.分裂.启用差度 || preset.分裂.启用差位);
            if (split)
                _ = SplitAsync(GetPositions(center, preset), owner, preset, 0, aimAtEnemy, player);
        }

        /// <summary>召唤物发射单颗弹幕（已瞄准方向）</summary>
        public int FireSummonProjectile(Vector2 from, NPC targetNpc, int owner,
            int type, int damage, float speed, int durationFrames, bool aimAtEnemy)
        {
            Vector2 dir;
            if (aimAtEnemy)
            {
                dir = CalculateInterceptDirection(from, speed, targetNpc);
            }
            else
            {
                dir = targetNpc.Center - from;
                if (dir.Length() > 1f) dir.Normalize();
                else dir = Vector2.UnitX;
            }
            return SpawnProjectile(from.X, from.Y, dir.X * speed, dir.Y * speed,
                type, damage, owner, durationFrames, false);
        }

        // ═══════ 内部实现 ═══════

        private async Task SplitAsync(List<Vector2> parents, int owner, Preset preset, int level, bool aim, TSPlayer? player = null)
        {
            if (level >= preset.分裂.分裂次数 || parents.Count == 0) return;
            var capParents = parents.ToList();
            var capPreset = preset;
            int capOwner = owner;
            bool capAim = aim;
            var capPlayer = player;

            var tcs = new TaskCompletionSource<List<Vector2>>();
            Main.QueueMainThreadAction(() =>
            {
                try
                {
                    var next = new List<Vector2>();
                    int dur = capPreset.原始.持续时间帧;

                    void HandleSplit(Vector2 spawn, float svx, float svy)
                    {
                        int p = SpawnProjectile(spawn.X, spawn.Y, svx, svy,
                            capPreset.原始.弹幕ID, capPreset.原始.伤害, capOwner, dur, capAim);
                        if (p >= 0 && p < Main.maxProjectiles)
                        {
                            ApplyArea(spawn, capPreset);
                            if (capPreset.立即消失) { Main.projectile[p].active = false; NetMessage.SendData(28, -1, -1, null, p); }
                            else next.Add(spawn);
                        }
                    }

                    if (capPreset.分裂.启用差度位 && capPreset.分裂.差度位射数 > 0 && capPreset.分裂.差度位半径 > 0)
                        foreach (var pos in capParents)
                            for (int i = 0; i < capPreset.分裂.差度位射数; i++)
                            {
                                float rad = (capPreset.分裂.差度位始角 + i * capPreset.分裂.差度位射角) * MathHelper.Pi / 180f;
                                HandleSplit(pos + new Vector2((float)Math.Cos(rad), (float)Math.Sin(rad)) * capPreset.分裂.差度位半径,
                                    capPreset.分裂.分裂速度X, capPreset.分裂.分裂速度Y);
                            }

                    if (capPreset.分裂.启用差度 && capPreset.分裂.差度射数 > 0 && capPreset.分裂.差度射角 != 0)
                    {
                        var bd = new Vector2(capPreset.分裂.分裂速度X, capPreset.分裂.分裂速度Y);
                        if (bd.Length() < 0.001f) bd = Vector2.UnitX;
                        float ba = (float)Math.Atan2(bd.Y, bd.X);
                        float half = capPreset.分裂.差度射角 * 0.5f * MathHelper.Pi / 180f;
                        float spd = bd.Length();
                        foreach (var pos in capParents)
                            for (int i = 0; i < capPreset.分裂.差度射数; i++)
                            {
                                float t = capPreset.分裂.差度射数 > 1 ? (float)i / (capPreset.分裂.差度射数 - 1) : 0.5f;
                                float na = ba - half + 2 * half * t;
                                HandleSplit(pos, (float)Math.Cos(na) * spd, (float)Math.Sin(na) * spd);
                            }
                    }

                    if (capPreset.分裂.启用差位 && capPreset.分裂.差位射数 > 0)
                        foreach (var pos in capParents)
                            for (int i = 0; i < capPreset.分裂.差位射数; i++)
                                HandleSplit(pos + new Vector2(capPreset.分裂.差位偏移X * i, capPreset.分裂.差位偏移Y * i),
                                    capPreset.分裂.分裂速度X, capPreset.分裂.分裂速度Y);

                    tcs.SetResult(next);
                }
                catch (Exception ex) { tcs.SetException(ex); }
            });

            List<Vector2> nxt;
            try { nxt = await tcs.Task; }
            catch (Exception ex) { TShock.Log.ConsoleError($"[弹幕] 分裂L{level}失败: {ex.Message}"); return; }

            if (preset.分裂.分裂间隔 > 0) await Task.Delay(preset.分裂.分裂间隔);
            if (nxt.Count > 0 && level + 1 < preset.分裂.分裂次数)
                await SplitAsync(nxt, owner, preset, level + 1, aim, player);
        }

        private void GenerateOriginal(Vector2 center, int owner, Preset preset, bool aim, TSPlayer? player = null)
        {
            var positions = GetPositions(center, preset);
            Vector2 hc = Vector2.Zero;
            if (positions.Count > 0) { foreach (var p in positions) hc += p; hc /= positions.Count; }
            if (preset.加血量 > 0 && preset.伤害半径 > 0)
                foreach (var pl in TShock.Players)
                    if (pl?.Active == true && Vector2.Distance(pl.TPlayer.Center, hc) <= preset.伤害半径)
                        pl.Heal(preset.加血量);

            for (int i = 0; i < preset.原始.数量; i++)
            {
                if (i >= positions.Count) break;
                int sc = preset.召唤总数 / preset.原始.数量 + (i < preset.召唤总数 % preset.原始.数量 ? 1 : 0);
                var pos = positions[i];
                int p = SpawnProjectile(pos.X, pos.Y, preset.原始.速度X, preset.原始.速度Y,
                    preset.原始.弹幕ID, preset.原始.伤害, owner, preset.原始.持续时间帧, aim);
                if (p >= 0 && p < Main.maxProjectiles)
                {
                    ApplyArea(pos, preset, preset.召唤怪物ID, sc);
                    if (preset.立即消失) { Main.projectile[p].active = false; NetMessage.SendData(28, -1, -1, null, p); }
                }
            }
        }

        private void GenerateChild(Vector2 center, int owner, Preset preset, bool aim, TSPlayer? player = null)
        {
            var positions = GetPositions(center, preset);
            var baseVel = new Vector2(preset.原始.速度X, preset.原始.速度Y);
            for (int i = 0; i < preset.原始.数量; i++)
            {
                if (i >= positions.Count) break;
                var childVel = (preset.子弹幕.速度X != 0 || preset.子弹幕.速度Y != 0)
                    ? new Vector2(preset.子弹幕.速度X, preset.子弹幕.速度Y) : baseVel;
                int cdmg = preset.子弹幕.伤害 > 0 ? preset.子弹幕.伤害 : preset.原始.伤害;
                int cid = preset.子弹幕.子弹幕ID > 0 ? preset.子弹幕.子弹幕ID : preset.原始.弹幕ID;

                for (int c = 0; c < preset.子弹幕.数量; c++)
                {
                    Vector2 vel;
                    if (preset.子弹幕.散布角度 > 0)
                    {
                        float ba = (float)Math.Atan2(childVel.Y, childVel.X);
                        float spd = childVel.Length(); if (spd < 0.001f) spd = 1f;
                        float half = preset.子弹幕.散布角度 * 0.5f * (float)Math.PI / 180f;
                        float t = preset.子弹幕.数量 > 1 ? (float)c / (preset.子弹幕.数量 - 1) : 0.5f;
                        vel = new Vector2((float)Math.Cos(ba - half + 2 * half * t) * spd,
                                          (float)Math.Sin(ba - half + 2 * half * t) * spd);
                    }
                    else vel = childVel;

                    int p = SpawnProjectile(positions[i].X, positions[i].Y, vel.X, vel.Y,
                        cid, cdmg, owner, preset.子弹幕.持续时间帧, aim);
                    if (p >= 0 && p < Main.maxProjectiles)
                    {
                        ApplyArea(positions[i], preset);
                        if (preset.立即消失) { Main.projectile[p].active = false; NetMessage.SendData(28, -1, -1, null, p); }
                    }
                }
            }
        }

        private List<Vector2> GetPositions(Vector2 center, Preset preset)
        {
            var r = Random.Shared;
            var fo = new Vector2(preset.原始.X轴偏移, preset.原始.Y轴偏移);
            var list = new List<Vector2>();
            for (int i = 0; i < preset.原始.数量; i++)
            {
                var a = (float)(r.NextDouble() * Math.PI * 2);
                var d = (float)(r.NextDouble() * preset.原始.散布范围);
                list.Add(center + fo + new Vector2((float)Math.Cos(a) * d, (float)Math.Sin(a) * d));
            }
            return list;
        }

        private void ApplyArea(Vector2 pos, Preset p, int spawnId = 0, int spawnCnt = 0)
        {
            if (p.范围伤害 > 0 && p.伤害半径 > 0)
            {
                foreach (var pl in TShock.Players)
                    if (pl?.Active == true && Vector2.Distance(pl.TPlayer.Center, pos) <= p.伤害半径)
                        pl.DamagePlayer(p.范围伤害);
                for (int j = 0; j < Main.maxNPCs; j++)
                    if (Main.npc[j].active && !Main.npc[j].friendly && Vector2.Distance(Main.npc[j].Center, pos) <= p.伤害半径)
                        Main.npc[j].StrikeNPC(p.范围伤害, 0f, 0);
            }
            if (p.BuffID > 0 && p.Buff时长 > 0 && p.伤害半径 > 0)
            {
                int ticks = p.Buff时长 * 60;
                foreach (var pl in TShock.Players)
                    if (pl?.Active == true && Vector2.Distance(pl.TPlayer.Center, pos) <= p.伤害半径)
                        pl.SetBuff(p.BuffID, ticks);
                for (int j = 0; j < Main.maxNPCs; j++)
                    if (Main.npc[j].active && !Main.npc[j].friendly && Vector2.Distance(Main.npc[j].Center, pos) <= p.伤害半径)
                        Main.npc[j].AddBuff(p.BuffID, ticks);
            }
            int sid = spawnId > 0 ? spawnId : p.召唤怪物ID;
            int sc = spawnCnt > 0 ? spawnCnt : p.召唤总数;
            if (sid > 0 && sc > 0)
                for (int s = 0; s < sc; s++)
                    NPC.NewNPC(null, (int)pos.X, (int)pos.Y, sid);
        }
    }
}