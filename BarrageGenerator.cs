using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using TShockAPI;

namespace BarragePlugin
{
    public class BarrageGenerator
    {
        private TextFontConfig _fontConfig;

        public BarrageGenerator(TextFontConfig fontConfig) => _fontConfig = fontConfig;

        public void ScheduleBarrage(TSPlayer executor, Vector2 center, int owner, Preset preset)
        {
            // 原始 & 子弹幕在主线程执行
            Main.QueueMainThreadAction(() =>
            {
                if (preset.发射原始) GenerateOriginal(center, owner, preset);
                if (preset.子弹幕.是否触发 && preset.子弹幕.数量 > 0) GenerateChild(center, owner, preset);
            });

            // 分裂弹幕：异步执行（带延时），每层批量化到主线程
            bool hasSplitMode = preset.分裂.是否触发 && preset.分裂.分裂次数 > 0 &&
                (preset.分裂.启用差度位 || preset.分裂.启用差度 || preset.分裂.启用差位);

            if (hasSplitMode)
            {
                var parentPositions = GetOriginalPositions(center, preset);
                _ = GenerateSplitAsync(parentPositions, owner, preset, 0);
            }
        }

        /// <summary>
        /// 异步分裂生成：每层在主线程批量生成弹幕，层间使用 Task.Delay 不阻塞主线程
        /// </summary>
        public async Task GenerateSplitAsync(List<Vector2> parents, int owner, Preset preset, int level)
        {
            if (level >= preset.分裂.分裂次数) return;
            if (parents.Count == 0) return;

            // 捕获变量副本，避免闭包在异步上下文中的潜在问题
            var capturedParents = parents.ToList();
            var capturedPreset = preset;
            var capturedOwner = owner;
            var capturedLevel = level;

            // 将本层弹幕生成调度到主线程，并用 TaskCompletionSource 等待完成
            var tcs = new TaskCompletionSource<List<Vector2>>();
            Main.QueueMainThreadAction(() =>
            {
                try
                {
                    var newPositions = new List<Vector2>();

                    // 差度位（环形散射）
                    if (capturedPreset.分裂.启用差度位 && capturedPreset.分裂.差度位射数 > 0 && capturedPreset.分裂.差度位半径 > 0)
                    {
                        float start = capturedPreset.分裂.差度位始角;
                        int count = capturedPreset.分裂.差度位射数;
                        float step = capturedPreset.分裂.差度位射角;
                        float radius = capturedPreset.分裂.差度位半径;
                        foreach (var pos in capturedParents)
                        {
                            for (int i = 0; i < count; i++)
                            {
                                float ang = start + i * step;
                                float rad = ang * MathHelper.Pi / 180f;
                                var off = new Vector2((float)Math.Cos(rad), (float)Math.Sin(rad)) * radius;
                                var spawn = pos + off;
                                int proj = Projectile.NewProjectile(new EntitySource_WorldEvent(), spawn.X, spawn.Y,
                                    capturedPreset.分裂.分裂速度X, capturedPreset.分裂.分裂速度Y,
                                    capturedPreset.原始.弹幕ID, capturedPreset.原始.伤害, 0f, capturedOwner);
                                if (proj >= 0 && proj < Main.maxProjectiles)
                                {
                                    ApplyAreaEffects(spawn, capturedPreset.范围伤害, capturedPreset.伤害半径,
                                        capturedPreset.BuffID, capturedPreset.Buff时长, 0, 0);
                                    if (capturedPreset.立即消失)
                                    {
                                        Main.projectile[proj].active = false;
                                        NetMessage.SendData(28, -1, -1, null, proj, 0f, 0f, 0f, 0, 0, 0);
                                    }
                                    else
                                    {
                                        Main.projectile[proj].netUpdate = true;
                                        NetMessage.SendData(27, -1, -1, null, proj, 0f, 0f, 0f, 0, 0, 0);
                                        newPositions.Add(spawn);
                                    }
                                }
                            }
                        }
                    }

                    // 差度（扇形散射）
                    if (capturedPreset.分裂.启用差度 && capturedPreset.分裂.差度射数 > 0 && capturedPreset.分裂.差度射角 != 0)
                    {
                        var baseDir = new Vector2(capturedPreset.分裂.分裂速度X, capturedPreset.分裂.分裂速度Y);
                        if (baseDir.Length() < 0.001f) baseDir = Vector2.UnitX;
                        float baseAngle = (float)Math.Atan2(baseDir.Y, baseDir.X);
                        float half = capturedPreset.分裂.差度射角 * 0.5f * MathHelper.Pi / 180f;
                        int count = capturedPreset.分裂.差度射数;
                        foreach (var pos in capturedParents)
                        {
                            for (int i = 0; i < count; i++)
                            {
                                float t = count > 1 ? (float)i / (count - 1) : 0.5f;
                                float angleOff = -half + 2 * half * t;
                                float newAngle = baseAngle + angleOff;
                                float speed = baseDir.Length();
                                var vel = new Vector2((float)Math.Cos(newAngle) * speed, (float)Math.Sin(newAngle) * speed);
                                int proj = Projectile.NewProjectile(new EntitySource_WorldEvent(), pos.X, pos.Y, vel.X, vel.Y,
                                    capturedPreset.原始.弹幕ID, capturedPreset.原始.伤害, 0f, capturedOwner);
                                if (proj >= 0 && proj < Main.maxProjectiles)
                                {
                                    ApplyAreaEffects(pos, capturedPreset.范围伤害, capturedPreset.伤害半径,
                                        capturedPreset.BuffID, capturedPreset.Buff时长, 0, 0);
                                    if (capturedPreset.立即消失)
                                    {
                                        Main.projectile[proj].active = false;
                                        NetMessage.SendData(28, -1, -1, null, proj, 0f, 0f, 0f, 0, 0, 0);
                                    }
                                    else
                                    {
                                        Main.projectile[proj].netUpdate = true;
                                        NetMessage.SendData(27, -1, -1, null, proj, 0f, 0f, 0f, 0, 0, 0);
                                        newPositions.Add(pos);
                                    }
                                }
                            }
                        }
                    }

                    // 差位（线性偏移阵列）
                    if (capturedPreset.分裂.启用差位 && capturedPreset.分裂.差位射数 > 0)
                    {
                        float ox = capturedPreset.分裂.差位偏移X;
                        float oy = capturedPreset.分裂.差位偏移Y;
                        int count = capturedPreset.分裂.差位射数;
                        foreach (var pos in capturedParents)
                        {
                            for (int i = 0; i < count; i++)
                            {
                                var spawn = pos + new Vector2(ox * i, oy * i);
                                int proj = Projectile.NewProjectile(new EntitySource_WorldEvent(), spawn.X, spawn.Y,
                                    capturedPreset.分裂.分裂速度X, capturedPreset.分裂.分裂速度Y,
                                    capturedPreset.原始.弹幕ID, capturedPreset.原始.伤害, 0f, capturedOwner);
                                if (proj >= 0 && proj < Main.maxProjectiles)
                                {
                                    ApplyAreaEffects(spawn, capturedPreset.范围伤害, capturedPreset.伤害半径,
                                        capturedPreset.BuffID, capturedPreset.Buff时长, 0, 0);
                                    if (capturedPreset.立即消失)
                                    {
                                        Main.projectile[proj].active = false;
                                        NetMessage.SendData(28, -1, -1, null, proj, 0f, 0f, 0f, 0, 0, 0);
                                    }
                                    else
                                    {
                                        Main.projectile[proj].netUpdate = true;
                                        NetMessage.SendData(27, -1, -1, null, proj, 0f, 0f, 0f, 0, 0, 0);
                                        newPositions.Add(spawn);
                                    }
                                }
                            }
                        }
                    }

                    tcs.SetResult(newPositions);
                }
                catch (Exception ex)
                {
                    tcs.SetException(ex);
                }
            });

            List<Vector2> nextPositions;
            try
            {
                nextPositions = await tcs.Task;
            }
            catch (Exception ex)
            {
                TShock.Log.ConsoleError($"[弹幕插件] 分裂第{level}层执行失败: {ex.Message}");
                return;
            }

            // 层间延时（非阻塞）
            if (preset.分裂.分裂间隔 > 0)
                await Task.Delay(preset.分裂.分裂间隔);

            // 递归下一层
            if (nextPositions.Count > 0 && level + 1 < preset.分裂.分裂次数)
                await GenerateSplitAsync(nextPositions, owner, preset, level + 1);
        }

        private void GenerateOriginal(Vector2 center, int owner, Preset preset)
        {
            var rand = Random.Shared;
            var fixedOffset = new Vector2(preset.原始.X轴偏移, preset.原始.Y轴偏移);
            var baseVel = new Vector2(preset.原始.速度X, preset.原始.速度Y);
            var spawnPositions = new List<Vector2>();

            for (int i = 0; i < preset.原始.数量; i++)
            {
                var angle = (float)(rand.NextDouble() * Math.PI * 2);
                var dist = (float)(rand.NextDouble() * preset.原始.散布范围);
                var offset = new Vector2((float)Math.Cos(angle) * dist, (float)Math.Sin(angle) * dist);
                var pos = center + fixedOffset + offset;
                spawnPositions.Add(pos);
            }

            Vector2 healCenter = Vector2.Zero;
            if (spawnPositions.Count > 0)
            {
                foreach (var p in spawnPositions) healCenter += p;
                healCenter /= spawnPositions.Count;
            }

            // 治疗
            if (preset.加血量 > 0 && preset.伤害半径 > 0)
            {
                foreach (var pl in TShock.Players)
                {
                    if (pl?.Active == true && Vector2.Distance(pl.TPlayer.Center, healCenter) <= preset.伤害半径)
                        pl.Heal(preset.加血量);
                }
            }

            // 生成原始弹幕
            for (int i = 0; i < preset.原始.数量; i++)
            {
                if (i >= spawnPositions.Count) break;

                int spawnForThis = preset.召唤总数 / preset.原始.数量;
                if (i < preset.召唤总数 % preset.原始.数量) spawnForThis++;
                var pos = spawnPositions[i];
                int proj = Projectile.NewProjectile(new EntitySource_WorldEvent(), pos.X, pos.Y, baseVel.X, baseVel.Y,
                    preset.原始.弹幕ID, preset.原始.伤害, 0f, owner);
                if (proj >= 0 && proj < Main.maxProjectiles)
                {
                    ApplyAreaEffects(pos, preset.范围伤害, preset.伤害半径, preset.BuffID, preset.Buff时长, preset.召唤怪物ID, spawnForThis);
                    if (preset.立即消失)
                    {
                        Main.projectile[proj].active = false;
                        NetMessage.SendData(28, -1, -1, null, proj, 0f, 0f, 0f, 0, 0, 0);
                    }
                    else
                    {
                        Main.projectile[proj].netUpdate = true;
                        NetMessage.SendData(27, -1, -1, null, proj, 0f, 0f, 0f, 0, 0, 0);
                    }
                }
            }
        }

        private void GenerateChild(Vector2 center, int owner, Preset preset)
        {
            var rand = Random.Shared;
            var fixedOffset = new Vector2(preset.原始.X轴偏移, preset.原始.Y轴偏移);
            var baseVel = new Vector2(preset.原始.速度X, preset.原始.速度Y);

            for (int i = 0; i < preset.原始.数量; i++)
            {
                var angle = (float)(rand.NextDouble() * Math.PI * 2);
                var dist = (float)(rand.NextDouble() * preset.原始.散布范围);
                var offset = new Vector2((float)Math.Cos(angle) * dist, (float)Math.Sin(angle) * dist);
                var spawnPos = center + fixedOffset + offset;

                var childBaseVel = (preset.子弹幕.速度X != 0 || preset.子弹幕.速度Y != 0) ?
                    new Vector2(preset.子弹幕.速度X, preset.子弹幕.速度Y) : baseVel;
                int childDamage = preset.子弹幕.伤害 > 0 ? preset.子弹幕.伤害 : preset.原始.伤害;

                for (int c = 0; c < preset.子弹幕.数量; c++)
                {
                    Vector2 vel;
                    if (preset.子弹幕.散布角度 > 0)
                    {
                        float baseAngle = (float)Math.Atan2(childBaseVel.Y, childBaseVel.X);
                        float speed = childBaseVel.Length();
                        if (speed < 0.001f) speed = 1f;
                        float half = preset.子弹幕.散布角度 * 0.5f * (float)Math.PI / 180f;
                        float t = preset.子弹幕.数量 > 1 ? (float)c / (preset.子弹幕.数量 - 1) : 0.5f;
                        float off = -half + 2 * half * t;
                        float newAngle = baseAngle + off;
                        vel = new Vector2((float)Math.Cos(newAngle) * speed, (float)Math.Sin(newAngle) * speed);
                    }
                    else vel = childBaseVel;

                    int actualId = preset.子弹幕.子弹幕ID > 0 ? preset.子弹幕.子弹幕ID : preset.原始.弹幕ID;
                    int proj = Projectile.NewProjectile(new EntitySource_WorldEvent(), spawnPos.X, spawnPos.Y, vel.X, vel.Y,
                        actualId, childDamage, 0f, owner);
                    if (proj >= 0 && proj < Main.maxProjectiles)
                    {
                        ApplyAreaEffects(spawnPos, preset.范围伤害, preset.伤害半径, preset.BuffID, preset.Buff时长, 0, 0);
                        if (preset.立即消失)
                        {
                            Main.projectile[proj].active = false;
                            NetMessage.SendData(28, -1, -1, null, proj, 0f, 0f, 0f, 0, 0, 0);
                        }
                        else
                        {
                            Main.projectile[proj].netUpdate = true;
                            NetMessage.SendData(27, -1, -1, null, proj, 0f, 0f, 0f, 0, 0, 0);
                        }
                    }
                }
            }
        }

        private List<Vector2> GetOriginalPositions(Vector2 center, Preset preset)
        {
            var rand = Random.Shared;
            var fixedOffset = new Vector2(preset.原始.X轴偏移, preset.原始.Y轴偏移);
            var positions = new List<Vector2>();
            for (int i = 0; i < preset.原始.数量; i++)
            {
                var angle = (float)(rand.NextDouble() * Math.PI * 2);
                var dist = (float)(rand.NextDouble() * preset.原始.散布范围);
                var offset = new Vector2((float)Math.Cos(angle) * dist, (float)Math.Sin(angle) * dist);
                positions.Add(center + fixedOffset + offset);
            }
            return positions;
        }

        private void ApplyAreaEffects(Vector2 pos, int areaDamage, float radius, int buffId, int buffSec, int spawnId, int spawnCount)
        {
            if (areaDamage > 0 && radius > 0)
            {
                foreach (var pl in TShock.Players)
                    if (pl?.Active == true && Vector2.Distance(pl.TPlayer.Center, pos) <= radius)
                        pl.DamagePlayer(areaDamage);
                for (int j = 0; j < Main.maxNPCs; j++)
                {
                    var npc = Main.npc[j];
                    if (npc.active && !npc.friendly && Vector2.Distance(npc.Center, pos) <= radius)
                        npc.StrikeNPC(areaDamage, 0f, 0);
                }
            }
            if (buffId > 0 && buffSec > 0 && radius > 0)
            {
                int ticks = buffSec * 60;
                foreach (var pl in TShock.Players)
                    if (pl?.Active == true && Vector2.Distance(pl.TPlayer.Center, pos) <= radius)
                        pl.SetBuff(buffId, ticks);
                for (int j = 0; j < Main.maxNPCs; j++)
                {
                    var npc = Main.npc[j];
                    if (npc.active && !npc.friendly && Vector2.Distance(npc.Center, pos) <= radius)
                        npc.AddBuff(buffId, ticks);
                }
            }
            if (spawnId > 0 && spawnCount > 0)
                for (int s = 0; s < spawnCount; s++)
                    NPC.NewNPC(new EntitySource_WorldEvent(), (int)pos.X, (int)pos.Y, spawnId);
        }

        public void GenerateText(TextParams p)
        {
            int w = 5, h = 5;
            int totalW = 0;
            foreach (char c in p.Text) totalW += w + p.CharSpacing;
            totalW -= p.CharSpacing;
            var start = p.Position - new Vector2(totalW * p.Scale / 2f, h * p.Scale / 2f);
            int xOff = 0;
            foreach (char c in p.Text)
            {
                string pattern = _fontConfig.GetCharacterPattern(c);
                var rows = pattern.Split('\n');
                if (rows.Length != h) { TShock.Log.ConsoleError($"字符 '{c}' 高度错误"); xOff += w + p.CharSpacing; continue; }
                bool valid = true;
                for (int row = 0; row < h; row++)
                {
                    string line = rows[row];
                    if (line.Length > w) line = line.Substring(0, w);
                    else if (line.Length < w) line = line.PadRight(w, '0');
                    rows[row] = line;
                    if (line.Any(ch => ch != '0' && ch != '1')) { valid = false; break; }
                }
                if (!valid) { xOff += w + p.CharSpacing; continue; }
                for (int row = 0; row < h; row++)
                {
                    string line = rows[row];
                    for (int col = 0; col < w; col++)
                    {
                        if (line[col] == '1')
                        {
                            float x = start.X + (xOff + col) * p.Scale;
                            float y = start.Y + row * p.Scale;
                            int proj = Projectile.NewProjectile(new EntitySource_WorldEvent(), x, y, 0, 0, p.ProjectileId, p.Damage, 0, p.Owner);
                            if (proj >= 0 && proj < Main.maxProjectiles) NetMessage.SendData(27, -1, -1, null, proj, 0f, 0f, 0f, 0, 0, 0);
                        }
                    }
                }
                xOff += w + p.CharSpacing;
            }
        }
    }
}