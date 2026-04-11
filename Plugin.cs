using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using TerrariaApi.Server;
using TShockAPI;
using TShockAPI.Hooks;

namespace BarragePlugin
{
    [ApiVersion(2, 1)]
    public class Barrage : TerrariaPlugin
    {
        public override string Name => "弹幕释放器";
        public override string Author => "淦";
        public override string Description => "指令：/bp（玩家中心）/bn（NPC中心），支持速度XY、数量、范围、XY偏移、伤害、范围伤害、延时、Buff、召唤怪物、子弹幕（独立属性）、治疗；预设支持差度位/差度/差位分裂，子弹幕/分裂弹可独立开关。";
        public override Version Version => new(2026, 4, 11, 2);

        private PresetConfig _presetConfig = new();
        private TextFontConfig _fontConfig = new();
        private WeaponEffectConfig _weaponConfig = new();
        private SummonConfig _summonConfig = new();
        private BarrageGenerator _generator;
        private readonly Dictionary<int, DateTime> _lastWeaponEffectTrigger = new();
        private readonly TimeSpan _weaponEffectCooldown = TimeSpan.FromMilliseconds(200);

        // 召唤物弹幕优化字段
        private readonly Dictionary<int, SummonCooldownTracker> _summonCooldowns = new();
        private List<TSPlayer> _cachedPlayers = new();
        private Dictionary<int, List<Projectile>> _cachedMinions = new();
        private int _globalProjectileCounter = 0;
        private DateTime _lastCounterReset = DateTime.UtcNow;
        private const int MAX_PROJECTILES_PER_SECOND = 100;
        private Dictionary<int, int> _cachedTargets = new();
        private readonly Dictionary<int, int> _sequentialIndex = new(); // 召唤物whoAmI -> 规律模式当前索引

        public Barrage(Main game) : base(game) { }

        public override void Initialize()
        {
            _presetConfig.Load();
            _fontConfig.Load();
            _weaponConfig.Load();
            _summonConfig.Load();
            _generator = new BarrageGenerator(_fontConfig);

            Commands.ChatCommands.Add(new Command("barrage.use", BarragePlayerCommand, "bp", "barrageplayer")
            {
                HelpText = "用法：/bp <弹幕ID> [参数...] 或 /bp preset <预设名> [玩家名] 或 /bp preset list"
            });
            Commands.ChatCommands.Add(new Command("barrage.use", BarrageNpcCommand, "bn", "barragenpc")
            {
                HelpText = "用法：/bn <弹幕ID> [参数...] <NPC ID> 或 /bn preset <预设名> <NPC ID> 或 /bn preset list"
            });
            Commands.ChatCommands.Add(new Command("barrage.use", ReloadCommand, "reload", "barragereload")
            {
                HelpText = "重新加载所有配置文件。"
            });
            Commands.ChatCommands.Add(new Command("barrage.text", BarrageTextCommand, "btext", "barragetext")
            {
                HelpText = "用法：/btext <文字> [弹幕ID] [缩放] [字符间距] [玩家名]"
            });
            Commands.ChatCommands.Add(new Command("barrage.use", HelpCommand, "bhelp", "barragehelp")
            {
                HelpText = "显示弹幕插件所有指令的详细用法。"
            });

            GetDataHandlers.NewProjectile += OnNewProjectile;
            ServerApi.Hooks.GameUpdate.Register(this, OnGameUpdate);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                GetDataHandlers.NewProjectile -= OnNewProjectile;
                ServerApi.Hooks.GameUpdate.Deregister(this, OnGameUpdate);
                Commands.ChatCommands.RemoveAll(c => c.CommandDelegate == BarragePlayerCommand);
                Commands.ChatCommands.RemoveAll(c => c.CommandDelegate == BarrageNpcCommand);
                Commands.ChatCommands.RemoveAll(c => c.CommandDelegate == ReloadCommand);
                Commands.ChatCommands.RemoveAll(c => c.CommandDelegate == BarrageTextCommand);
                Commands.ChatCommands.RemoveAll(c => c.CommandDelegate == HelpCommand);
            }
            base.Dispose(disposing);
        }

        private void HelpCommand(CommandArgs args)
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("[弹幕插件] 指令帮助：");
            sb.AppendLine("/bp <弹幕ID> [速度X] [速度Y] [数量] [范围] [X偏移] [Y偏移] [伤害] [范围伤害] [伤害半径] [玩家名] [延时(ms)] [Buff ID] [Buff时长(秒)] [召唤怪物ID] [召唤总数] [每层分裂个数] [分裂速度X] [分裂速度Y] [散射角度] [发射原始(1/0)] [立即消失(1/0)] [分裂次数] [分裂间隔(ms)] [子弹幕ID] [子弹幕数量] [子弹幕速度X] [子弹幕速度Y] [子弹幕伤害] [子弹幕散布角度] [加血量]");
            sb.AppendLine("/bn <弹幕ID> [参数同上...] <NPC ID>");
            sb.AppendLine("/bp preset <预设名> [玩家名]");
            sb.AppendLine("/bn preset <预设名> <NPC ID>");
            sb.AppendLine("/bp preset list");
            sb.AppendLine("/btext <文字> [弹幕ID] [缩放] [字符间距] [玩家名]");
            sb.AppendLine("/reload - 重载配置文件");
            sb.AppendLine("/bhelp - 显示本帮助");
            args.Player.SendInfoMessage(sb.ToString());
        }

        private void OnNewProjectile(object sender, GetDataHandlers.NewProjectileEventArgs e)
        {
            if (e.Player == null || !e.Player.Active) return;
            int itemType = e.Player.TPlayer.HeldItem?.type ?? 0;
            if (itemType <= 0) return;

            var effect = _weaponConfig.GetEffect(itemType);
            if (effect == null) return;

            if (_lastWeaponEffectTrigger.TryGetValue(e.Player.Index, out DateTime last) &&
                DateTime.UtcNow - last < _weaponEffectCooldown)
                return;

            if (Random.Shared.NextDouble() > effect.触发概率)
                return;

            var preset = _presetConfig.GetPreset(effect.预设名);
            if (preset == null)
            {
                TShock.Log.ConsoleError($"[弹幕插件] 武器效果引用的预设 '{effect.预设名}' 不存在，物品ID: {itemType}");
                return;
            }

            Vector2 center = GetEffectSpawnPosition(e.Player, effect);
            _lastWeaponEffectTrigger[e.Player.Index] = DateTime.UtcNow;

            _generator.ScheduleBarrage(e.Player, center, e.Player.Index, preset);
        }

        private Vector2 GetEffectSpawnPosition(TSPlayer player, WeaponEffect effect)
        {
            Vector2 basePos = player.TPlayer.Center;
            return basePos + new Vector2(effect.偏移X, effect.偏移Y);
        }

        private void ReloadCommand(CommandArgs args)
        {
            try
            {
                _presetConfig.Load();
                _fontConfig.Load();
                _weaponConfig.Load();
                _summonConfig.Load();
                _generator = new BarrageGenerator(_fontConfig);
                args.Player.SendSuccessMessage("[弹幕插件] 所有配置已重新加载。");
            }
            catch (Exception ex)
            {
                args.Player.SendErrorMessage($"重载配置失败：{ex.Message}");
            }
        }

        private void BarrageTextCommand(CommandArgs args)
        {
            if (args.Parameters.Count < 1)
            {
                args.Player.SendErrorMessage("缺少参数。使用 /bhelp 查看详细用法。");
                return;
            }
            string text = args.Parameters[0];
            int projId = _fontConfig.Font.默认弹幕ID;
            float scale = _fontConfig.Font.默认缩放;
            int spacing = _fontConfig.Font.默认字符间距;
            string target = "";
            int idx = 1;
            if (args.Parameters.Count > idx && int.TryParse(args.Parameters[idx], out int pid)) { projId = pid; idx++; }
            if (args.Parameters.Count > idx && float.TryParse(args.Parameters[idx], out float sc)) { scale = sc; idx++; }
            if (args.Parameters.Count > idx && int.TryParse(args.Parameters[idx], out int sp)) { spacing = sp; idx++; }
            if (args.Parameters.Count > idx) target = args.Parameters[idx];
            if (!TryGetPlayerCenter(args, target, out Vector2 center, out int owner)) return;
            Task.Run(() => _generator.GenerateText(new TextParams
            {
                Text = text, ProjectileId = projId, Scale = scale, CharSpacing = spacing,
                Position = center, Owner = owner, Damage = 0
            }));
        }

        private void BarragePlayerCommand(CommandArgs args)
        {
            if (args.Parameters.Count < 1)
            {
                args.Player.SendErrorMessage("缺少参数。使用 /bhelp 查看详细用法。");
                return;
            }
            if (args.Parameters[0].Equals("preset", StringComparison.OrdinalIgnoreCase))
            {
                HandlePresetCommand(args, false);
                return;
            }
            if (!ParseCommonParams(args, out int projId, out float vx, out float vy, out int cnt, out float range,
                out float ox, out float oy, out int dmg, out int aDmg, out float aRad, out int idx)) return;
            string target = idx < args.Parameters.Count ? args.Parameters[idx] : "";
            idx++;
            if (!TryGetPlayerCenter(args, target, out Vector2 center, out int owner)) return;
            if (!ParseFullParameters(args, idx, out int delay, out int buffId, out int buffSec,
                out int spawnId, out int spawnCnt, out int splitCnt, out float svx, out float svy,
                out float scatter, out bool shootOrig, out bool instant, out int splitLv, out int splitInt,
                out int childId, out int childCnt, out float cvx, out float cvy, out int cDmg, out float cAng, out int heal))
            {
                args.Player.SendErrorMessage("参数解析失败。使用 /bhelp 查看正确格式。");
                return;
            }
            var preset = BuildTemporaryPreset(projId, vx, vy, cnt, range, ox, oy, dmg, aDmg, aRad,
                delay, buffId, buffSec, spawnId, spawnCnt, splitCnt, svx, svy, scatter,
                shootOrig, instant, splitLv, splitInt, childId, childCnt, cvx, cvy, cDmg, cAng, heal);
            _generator.ScheduleBarrage(args.Player, center, owner, preset);
        }

        private void BarrageNpcCommand(CommandArgs args)
        {
            if (args.Parameters.Count < 2)
            {
                args.Player.SendErrorMessage("缺少参数。使用 /bhelp 查看详细用法。");
                return;
            }
            if (args.Parameters[0].Equals("preset", StringComparison.OrdinalIgnoreCase))
            {
                HandlePresetCommand(args, true);
                return;
            }
            if (!ParseCommonParams(args, out int projId, out float vx, out float vy, out int cnt, out float range,
                out float ox, out float oy, out int dmg, out int aDmg, out float aRad, out int idx)) return;
            if (idx >= args.Parameters.Count)
            {
                args.Player.SendErrorMessage("必须指定NPC ID。使用 /bhelp 查看用法。");
                return;
            }
            string npcArg = args.Parameters[idx];
            idx++;
            if (!TryGetNpcCenter(npcArg, out Vector2 center, out string err))
            {
                args.Player.SendErrorMessage(err);
                return;
            }
            if (!ParseFullParameters(args, idx, out int delay, out int buffId, out int buffSec,
                out int spawnId, out int spawnCnt, out int splitCnt, out float svx, out float svy,
                out float scatter, out bool shootOrig, out bool instant, out int splitLv, out int splitInt,
                out int childId, out int childCnt, out float cvx, out float cvy, out int cDmg, out float cAng, out int heal))
            {
                args.Player.SendErrorMessage("参数解析失败。使用 /bhelp 查看正确格式。");
                return;
            }
            var preset = BuildTemporaryPreset(projId, vx, vy, cnt, range, ox, oy, dmg, aDmg, aRad,
                delay, buffId, buffSec, spawnId, spawnCnt, splitCnt, svx, svy, scatter,
                shootOrig, instant, splitLv, splitInt, childId, childCnt, cvx, cvy, cDmg, cAng, heal);
            _generator.ScheduleBarrage(args.Player, center, args.Player.Index, preset);
        }

        private void HandlePresetCommand(CommandArgs args, bool isNpc)
        {
            if (args.Parameters.Count < 2)
            {
                args.Player.SendErrorMessage($"缺少参数。使用 /bhelp 查看用法。");
                return;
            }
            if (args.Parameters[1].Equals("list", StringComparison.OrdinalIgnoreCase))
            {
                ShowPresetList(args.Player);
                return;
            }
            string name = args.Parameters[1];
            var preset = _presetConfig.GetPreset(name);
            if (preset == null)
            {
                args.Player.SendErrorMessage($"未找到预设 '{name}'。可用：{string.Join(", ", _presetConfig.Presets.Keys)}");
                return;
            }
            if (isNpc)
            {
                if (args.Parameters.Count < 3)
                {
                    args.Player.SendErrorMessage("用法：/bn preset <预设名> <NPC ID>");
                    return;
                }
                if (!TryGetNpcCenter(args.Parameters[2], out Vector2 center, out string err))
                {
                    args.Player.SendErrorMessage(err);
                    return;
                }
                _generator.ScheduleBarrage(args.Player, center, args.Player.Index, preset);
            }
            else
            {
                string target = args.Parameters.Count > 2 ? args.Parameters[2] : "";
                if (!TryGetPlayerCenter(args, target, out Vector2 center, out int owner)) return;
                _generator.ScheduleBarrage(args.Player, center, owner, preset);
            }
        }

        private void ShowPresetList(TSPlayer player)
        {
            var list = _presetConfig.Presets.Keys.ToList();
            player.SendInfoMessage(list.Count == 0 ? "无预设" : "预设列表: " + string.Join(", ", list));
        }

        private bool TryGetPlayerCenter(CommandArgs args, string target, out Vector2 center, out int owner)
        {
            center = Vector2.Zero;
            owner = args.Player.Index;
            if (string.IsNullOrEmpty(target) || target.Equals("self", StringComparison.OrdinalIgnoreCase) || target.Equals("me", StringComparison.OrdinalIgnoreCase))
            {
                center = args.Player.TPlayer.Center;
                return true;
            }
            if (!args.Player.HasPermission("barrage.others"))
            {
                args.Player.SendErrorMessage("无权以其他玩家为中心");
                return false;
            }
            var players = TSPlayer.FindByNameOrID(target);
            if (players.Count == 0) { args.Player.SendErrorMessage($"未找到玩家 '{target}'"); return false; }
            if (players.Count > 1) { args.Player.SendErrorMessage($"多个匹配: {string.Join(", ", players.Select(p => p.Name))}"); return false; }
            var p = players[0];
            if (!p.Active) { args.Player.SendErrorMessage($"玩家 '{p.Name}' 不在线"); return false; }
            center = p.TPlayer.Center;
            owner = p.Index;
            return true;
        }

        private bool TryGetNpcCenter(string arg, out Vector2 center, out string err)
        {
            center = Vector2.Zero;
            if (!int.TryParse(arg, out int id) || id < 0 || id >= Main.maxNPCs || !Main.npc[id].active)
            {
                err = $"无效NPC ID: {arg}";
                return false;
            }
            center = Main.npc[id].Center;
            err = null;
            return true;
        }

        private bool ParseCommonParams(CommandArgs args, out int projId, out float vx, out float vy, out int cnt, out float range,
            out float ox, out float oy, out int dmg, out int aDmg, out float aRad, out int idx)
        {
            projId = 0; vx = 0; vy = 0; cnt = 1; range = 0; ox = 0; oy = 0; dmg = 0; aDmg = 0; aRad = 0; idx = 1;
            if (!int.TryParse(args.Parameters[0], out projId) || projId < 1 || projId >= ProjectileID.Count)
            { args.Player.SendErrorMessage("弹幕ID无效"); return false; }
            if (args.Parameters.Count > idx && float.TryParse(args.Parameters[idx], out float tempVx)) { vx = tempVx; idx++; }
            if (args.Parameters.Count > idx && float.TryParse(args.Parameters[idx], out float tempVy)) { vy = tempVy; idx++; }
            if (args.Parameters.Count > idx && int.TryParse(args.Parameters[idx], out int tempCnt) && tempCnt > 0) { cnt = tempCnt; idx++; }
            if (args.Parameters.Count > idx && float.TryParse(args.Parameters[idx], out float tempRange)) { range = tempRange; idx++; }
            if (args.Parameters.Count > idx && float.TryParse(args.Parameters[idx], out float tempOx)) { ox = tempOx; idx++; }
            if (args.Parameters.Count > idx && float.TryParse(args.Parameters[idx], out float tempOy)) { oy = tempOy; idx++; }
            if (args.Parameters.Count > idx && int.TryParse(args.Parameters[idx], out int tempDmg) && tempDmg >= 0) { dmg = tempDmg; idx++; }
            if (args.Parameters.Count > idx && int.TryParse(args.Parameters[idx], out int tempADmg) && tempADmg >= 0) { aDmg = tempADmg; idx++; }
            if (args.Parameters.Count > idx && float.TryParse(args.Parameters[idx], out float tempARad)) { aRad = tempARad; idx++; }
            return true;
        }

        private bool ParseFullParameters(CommandArgs args, int start,
            out int delay, out int buffId, out int buffSec,
            out int spawnId, out int spawnCnt,
            out int splitCnt, out float svx, out float svy,
            out float scatter, out bool shootOrig, out bool instant,
            out int splitLv, out int splitInt,
            out int childId, out int childCnt, out float cvx, out float cvy, out int cDmg, out float cAng, out int heal)
        {
            int idx = start;
            delay = 0; buffId = 0; buffSec = 0; spawnId = 0; spawnCnt = 0;
            splitCnt = 1; svx = 0; svy = 0; scatter = 0;
            shootOrig = true; instant = false; splitLv = 1; splitInt = 0;
            childId = 0; childCnt = 0; cvx = 0; cvy = 0; cDmg = 0; cAng = 0; heal = 0;
            try
            {
                if (idx < args.Parameters.Count && int.TryParse(args.Parameters[idx], out int tempDelay)) { delay = tempDelay; idx++; }
                if (idx < args.Parameters.Count && int.TryParse(args.Parameters[idx], out int tempBuffId)) { buffId = tempBuffId; idx++; }
                if (idx < args.Parameters.Count && int.TryParse(args.Parameters[idx], out int tempBuffSec)) { buffSec = tempBuffSec; idx++; }
                if (idx < args.Parameters.Count && int.TryParse(args.Parameters[idx], out int tempSpawnId)) { spawnId = tempSpawnId; idx++; }
                if (idx < args.Parameters.Count && int.TryParse(args.Parameters[idx], out int tempSpawnCnt)) { spawnCnt = tempSpawnCnt; idx++; }
                if (idx < args.Parameters.Count && int.TryParse(args.Parameters[idx], out int tempSplitCnt)) { splitCnt = tempSplitCnt; idx++; }
                if (idx < args.Parameters.Count && float.TryParse(args.Parameters[idx], out float tempSvx)) { svx = tempSvx; idx++; }
                if (idx < args.Parameters.Count && float.TryParse(args.Parameters[idx], out float tempSvy)) { svy = tempSvy; idx++; }
                if (idx < args.Parameters.Count && float.TryParse(args.Parameters[idx], out float tempScatter)) { scatter = tempScatter; idx++; }
                if (idx < args.Parameters.Count && int.TryParse(args.Parameters[idx], out int tempShootOrig)) { shootOrig = tempShootOrig != 0; idx++; }
                if (idx < args.Parameters.Count && int.TryParse(args.Parameters[idx], out int tempInstant)) { instant = tempInstant != 0; idx++; }
                if (idx < args.Parameters.Count && int.TryParse(args.Parameters[idx], out int tempSplitLv)) { splitLv = tempSplitLv; idx++; }
                if (idx < args.Parameters.Count && int.TryParse(args.Parameters[idx], out int tempSplitInt)) { splitInt = tempSplitInt; idx++; }
                if (idx < args.Parameters.Count && int.TryParse(args.Parameters[idx], out int tempChildId)) { childId = tempChildId; idx++; }
                if (idx < args.Parameters.Count && int.TryParse(args.Parameters[idx], out int tempChildCnt)) { childCnt = tempChildCnt; idx++; }
                if (idx < args.Parameters.Count && float.TryParse(args.Parameters[idx], out float tempCvx)) { cvx = tempCvx; idx++; }
                if (idx < args.Parameters.Count && float.TryParse(args.Parameters[idx], out float tempCvy)) { cvy = tempCvy; idx++; }
                if (idx < args.Parameters.Count && int.TryParse(args.Parameters[idx], out int tempCDmg)) { cDmg = tempCDmg; idx++; }
                if (idx < args.Parameters.Count && float.TryParse(args.Parameters[idx], out float tempCAng)) { cAng = tempCAng; idx++; }
                if (idx < args.Parameters.Count && int.TryParse(args.Parameters[idx], out int tempHeal)) { heal = tempHeal; idx++; }
                return true;
            }
            catch { return false; }
        }

        private Preset BuildTemporaryPreset(int projId, float vx, float vy, int cnt, float range,
            float ox, float oy, int dmg, int aDmg, float aRad,
            int delay, int buffId, int buffSec, int spawnId, int spawnCnt,
            int splitCnt, float svx, float svy, float scatter,
            bool shootOrig, bool instant, int splitLv, int splitInt,
            int childId, int childCnt, float cvx, float cvy, int cDmg, float cAng, int heal)
        {
            return new Preset
            {
                原始 = new OriginalProjectile { 弹幕ID = projId, 速度X = vx, 速度Y = vy, 数量 = cnt, 散布范围 = range, X轴偏移 = ox, Y轴偏移 = oy, 伤害 = dmg },
                子弹幕 = new ChildProjectile { 是否触发 = true, 子弹幕ID = childId, 数量 = childCnt, 速度X = cvx, 速度Y = cvy, 伤害 = cDmg, 散布角度 = cAng },
                分裂 = new SplitProjectile { 是否触发 = true, 分裂次数 = splitLv, 分裂间隔 = splitInt, 每层分裂个数 = splitCnt, 分裂速度X = svx, 分裂速度Y = svy },
                延时 = delay, 加血量 = heal, 伤害半径 = aRad, 范围伤害 = aDmg, BuffID = buffId, Buff时长 = buffSec,
                召唤怪物ID = spawnId, 召唤总数 = spawnCnt, 立即消失 = instant, 发射原始 = shootOrig
            };
        }

        #region 召唤物弹幕功能（优化版 - 事件驱动 + 缓存 + 多弹幕模式）

        private void OnGameUpdate(EventArgs args)
        {
            var settings = _summonConfig.GetSettings();
            if (!settings.启用) return;

            // 重置全局计数器
            if ((DateTime.UtcNow - _lastCounterReset).TotalSeconds >= 1.0)
            {
                _globalProjectileCounter = 0;
                _lastCounterReset = DateTime.UtcNow;
            }

            // 每10帧更新缓存
            if (Main.GameUpdateCount % 10 == 0)
            {
                _cachedPlayers = TShock.Players.Where(p => p?.Active == true).ToList();
                RebuildMinionCache();
            }

            int processedCount = 0;
            const int MAX_PROCESS_PER_FRAME = 20;

            foreach (var pl in _cachedPlayers)
            {
                if (!_cachedMinions.TryGetValue(pl.Index, out var minions))
                    continue;

                foreach (var proj in minions)
                {
                    if (_globalProjectileCounter >= MAX_PROJECTILES_PER_SECOND)
                        return;

                    if (!proj.active) continue;

                    var entry = _summonConfig.GetEntryForProjectile(proj.type);
                    if (entry == null) continue;

                    TryFireSummonProjectile(pl.Index, proj, entry);

                    processedCount++;
                    if (processedCount >= MAX_PROCESS_PER_FRAME)
                        return;
                }
            }
        }

        private void RebuildMinionCache()
        {
            // 清理已消失召唤物的状态记录
            var activeIds = new HashSet<int>();
            foreach (var list in _cachedMinions.Values)
                foreach (var p in list)
                    if (p.active)
                        activeIds.Add(p.whoAmI);

            foreach (var key in _sequentialIndex.Keys.ToList())
                if (!activeIds.Contains(key))
                    _sequentialIndex.Remove(key);

            _cachedMinions.Clear();
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                var proj = Main.projectile[i];
                if (!proj.active || (!proj.minion && !proj.sentry)) continue;

                int owner = proj.owner;
                if (owner < 0 || owner >= Main.maxPlayers) continue;

                if (!_cachedMinions.ContainsKey(owner))
                    _cachedMinions[owner] = new List<Projectile>();
                _cachedMinions[owner].Add(proj);
            }
        }

        private void TryFireSummonProjectile(int ownerIndex, Projectile proj, SummonEntry entry)
        {
            if (entry.弹幕列表 == null || entry.弹幕列表.Count == 0) return;

            if (!_summonCooldowns.TryGetValue(ownerIndex, out var tracker))
            {
                tracker = new SummonCooldownTracker();
                _summonCooldowns[ownerIndex] = tracker;
            }

            if (tracker.上次发射时间.TryGetValue(proj.whoAmI, out var lastFire) &&
                (DateTime.UtcNow - lastFire).TotalMilliseconds < entry.发射间隔毫秒)
                return;

            int targetIndex = FindTargetForProjectileCached(proj);
            if (targetIndex == -1) return;

            // 根据发射模式选择本次使用的弹幕配置
            ProjectileEntry selectedEntry = null;
            if (entry.发射模式 == FireMode.Sequential)
            {
                if (!_sequentialIndex.TryGetValue(proj.whoAmI, out int idx))
                    idx = 0;
                selectedEntry = entry.弹幕列表[idx];
                _sequentialIndex[proj.whoAmI] = (idx + 1) % entry.弹幕列表.Count;
            }
            else // Random
            {
                double totalWeight = entry.弹幕列表.Sum(p => p.概率权重);
                double roll = Random.Shared.NextDouble() * totalWeight;
                double accum = 0;
                foreach (var p in entry.弹幕列表)
                {
                    accum += p.概率权重;
                    if (roll <= accum)
                    {
                        selectedEntry = p;
                        break;
                    }
                }
                selectedEntry ??= entry.弹幕列表.Last();
            }

            if (selectedEntry == null) return;

            var target = Main.npc[targetIndex];
            Vector2 direction = target.Center - proj.Center;
            if (direction.Length() < 0.1f) direction = Vector2.UnitX;
            direction.Normalize();
            Vector2 velocity = direction * selectedEntry.速度;

            int newProj = Projectile.NewProjectile(
                new Terraria.DataStructures.EntitySource_WorldEvent(),
                proj.Center.X, proj.Center.Y,
                velocity.X, velocity.Y,
                selectedEntry.弹幕ID, selectedEntry.伤害, 0f, ownerIndex);

            if (newProj >= 0 && newProj < Main.maxProjectiles)
            {
                var newProjObj = Main.projectile[newProj];
                newProjObj.ai[0] = targetIndex;
                newProjObj.ai[1] = 1f;
                newProjObj.netUpdate = true;
                NetMessage.SendData(27, -1, -1, null, newProj, 0f, 0f, 0f, 0, 0, 0);
                _globalProjectileCounter++;
            }

            tracker.上次发射时间[proj.whoAmI] = DateTime.UtcNow;
        }

        private int FindTargetForProjectileCached(Projectile proj)
        {
            if (_cachedTargets.TryGetValue(proj.whoAmI, out int cachedTarget) &&
                cachedTarget >= 0 && cachedTarget < Main.maxNPCs &&
                Main.npc[cachedTarget].active && !Main.npc[cachedTarget].friendly)
            {
                return cachedTarget;
            }

            int newTarget = FindTargetForProjectile(proj);
            _cachedTargets[proj.whoAmI] = newTarget;
            return newTarget;
        }

        private int FindTargetForProjectile(Projectile proj)
        {
            for (int i = 0; i < proj.ai.Length; i += 2)
            {
                if (i + 1 < proj.ai.Length && proj.ai[i] >= 0 && proj.ai[i] < Main.maxNPCs)
                {
                    var npc = Main.npc[(int)proj.ai[i]];
                    if (npc.active && !npc.friendly && !npc.immortal && !npc.dontTakeDamage)
                        return (int)proj.ai[i];
                }
            }

            float maxRange = 800f;
            int nearest = -1;
            float nearestDist = maxRange;
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                var npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.immortal || npc.dontTakeDamage) continue;
                float dist = Vector2.Distance(proj.Center, npc.Center);
                if (dist < nearestDist)
                {
                    nearestDist = dist;
                    nearest = i;
                }
            }
            return nearest;
        }

        #endregion
    }
}