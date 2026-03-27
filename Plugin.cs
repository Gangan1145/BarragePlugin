using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using TerrariaApi.Server;
using TShockAPI;

namespace BarragePlugin
{
    // 文字生成参数
    public class TextParams
    {
        public string Text { get; set; }
        public int ProjectileId { get; set; }
        public float Scale { get; set; }
        public int CharSpacing { get; set; }
        public Vector2 Position { get; set; }
        public int Owner { get; set; }
        public int Damage { get; set; } = 0;
    }

    [ApiVersion(2, 1)]
    public class Barrage : TerrariaPlugin
    {
        public override string Name => "弹幕释放器";
        public override string Author => "淦";
        public override string Description => "指令：/bp（玩家中心）/bn（NPC中心），支持速度XY、数量、范围、XY偏移、伤害、范围伤害、延时、Buff、召唤怪物、子弹幕（独立属性）、治疗；预设支持传统/环形/阵列/差度位/差度/差位分裂，子弹幕/分裂弹可独立开关；支持AI参数设置（AI0, AI1, AI2, AI风格, 持续时间(帧)）。";
        public override Version Version => new(2026, 3, 27, 2);   // 增加差度/差位/差度位分裂模式

        private PresetConfig _presetConfig = new();
        private TextFontConfig _fontConfig = new();
        private BarrageGenerator _generator;

        public Barrage(Main game) : base(game) { }

        public override void Initialize()
        {
            _presetConfig.Load();
            _fontConfig.Load();
            _generator = new BarrageGenerator(_fontConfig);

            Commands.ChatCommands.Add(new Command("barrage.use", BarragePlayerCommand, "bp", "barrageplayer")
            {
                HelpText = "用法：/bp <弹幕ID> [速度X] [速度Y] [数量] [范围] [X偏移] [Y偏移] [伤害] [范围伤害] [伤害半径] [玩家名] [延时(ms)] [Buff ID] [Buff时长(秒)] [召唤怪物ID] [召唤总数] [每层分裂个数] [分裂速度X] [分裂速度Y] [分裂间隔X] [分裂间隔Y] [散射角度] [发射原始(1/0)] [立即消失(1/0)] [分裂次数] [分裂间隔(ms)] [子弹幕ID] [子弹幕数量] [子弹幕速度X] [子弹幕速度Y] [子弹幕伤害] [子弹幕散布角度] [加血量] [AI0] [AI1] [AI2] [AI风格] [持续时间(帧)]\n" +
                           "或 /bp preset <预设名> [玩家名]\n" +
                           "或 /bp preset list"
            });

            Commands.ChatCommands.Add(new Command("barrage.use", BarrageNpcCommand, "bn", "barragenpc")
            {
                HelpText = "用法：/bn <弹幕ID> [速度X] [速度Y] [数量] [范围] [X偏移] [Y偏移] [伤害] [范围伤害] [伤害半径] <NPC ID> [延时(ms)] [Buff ID] [Buff时长(秒)] [召唤怪物ID] [召唤总数] [每层分裂个数] [分裂速度X] [分裂速度Y] [分裂间隔X] [分裂间隔Y] [散射角度] [发射原始(1/0)] [立即消失(1/0)] [分裂次数] [分裂间隔(ms)] [子弹幕ID] [子弹幕数量] [子弹幕速度X] [子弹幕速度Y] [子弹幕伤害] [子弹幕散布角度] [加血量] [AI0] [AI1] [AI2] [AI风格] [持续时间(帧)]\n" +
                           "或 /bn preset <预设名> <NPC ID>\n" +
                           "或 /bn preset list"
            });

            Commands.ChatCommands.Add(new Command("barrage.use", ReloadCommand, "bpreload", "barragereload")
            {
                HelpText = "重新加载所有配置文件。"
            });

            Commands.ChatCommands.Add(new Command("barrage.text", BarrageTextCommand, "btext", "barragetext")
            {
                HelpText = "用法：/btext <文字> [弹幕ID] [缩放] [字符间距] [玩家名]"
            });
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Commands.ChatCommands.RemoveAll(c => c.CommandDelegate == BarragePlayerCommand);
                Commands.ChatCommands.RemoveAll(c => c.CommandDelegate == BarrageNpcCommand);
                Commands.ChatCommands.RemoveAll(c => c.CommandDelegate == ReloadCommand);
                Commands.ChatCommands.RemoveAll(c => c.CommandDelegate == BarrageTextCommand);
            }
            base.Dispose(disposing);
        }

        // ==================== 重载指令 ====================
        private void ReloadCommand(CommandArgs args)
        {
            try
            {
                _presetConfig.Load();
                _fontConfig.Load();
                _generator = new BarrageGenerator(_fontConfig); // 重新创建生成器以使用最新字体
                args.Player.SendSuccessMessage("[弹幕插件] 所有配置已重新加载。");
            }
            catch (Exception ex)
            {
                args.Player.SendErrorMessage($"重载配置失败：{ex.Message}");
            }
        }

        // ==================== 弹幕写字指令 ====================
        private void BarrageTextCommand(CommandArgs args)
        {
            if (args.Parameters.Count < 1)
            {
                args.Player.SendErrorMessage("用法：/btext <文字> [弹幕ID] [缩放] [字符间距] [玩家名]");
                return;
            }

            string text = args.Parameters[0];
            int projectileId = _fontConfig.Font.默认弹幕ID;
            float scale = _fontConfig.Font.默认缩放;
            int charSpacing = _fontConfig.Font.默认字符间距;
            string targetName = "";

            int idx = 1;
            if (args.Parameters.Count > idx && int.TryParse(args.Parameters[idx], out int pid))
            {
                projectileId = pid;
                idx++;
            }
            if (args.Parameters.Count > idx && float.TryParse(args.Parameters[idx], out float sc))
            {
                scale = sc;
                idx++;
            }
            if (args.Parameters.Count > idx && int.TryParse(args.Parameters[idx], out int spacing))
            {
                charSpacing = spacing;
                idx++;
            }
            if (args.Parameters.Count > idx)
            {
                targetName = args.Parameters[idx];
            }

            if (!TryGetPlayerCenter(args, targetName, out Vector2 center, out int owner))
                return;

            Task.Run(() => _generator.GenerateText(new TextParams
            {
                Text = text,
                ProjectileId = projectileId,
                Scale = scale,
                CharSpacing = charSpacing,
                Position = center,
                Owner = owner,
                Damage = 0
            }));
        }

        // ==================== 玩家中心指令 ====================
        private void BarragePlayerCommand(CommandArgs args)
        {
            if (args.Parameters.Count < 1)
            {
                args.Player.SendErrorMessage("用法：/bp <弹幕ID> [速度X] [速度Y] [数量] [范围] [X偏移] [Y偏移] [伤害] [范围伤害] [伤害半径] [玩家名] [延时(ms)] [Buff ID] [Buff时长(秒)] [召唤怪物ID] [召唤总数] [每层分裂个数] [分裂速度X] [分裂速度Y] [分裂间隔X] [分裂间隔Y] [散射角度] [发射原始(1/0)] [立即消失(1/0)] [分裂次数] [分裂间隔(ms)] [子弹幕ID] [子弹幕数量] [子弹幕速度X] [子弹幕速度Y] [子弹幕伤害] [子弹幕散布角度] [加血量] [AI0] [AI1] [AI2] [AI风格] [持续时间(帧)] 或 /bp preset <预设名> [玩家名] 或 /bp preset list");
                return;
            }

            if (args.Parameters[0].Equals("preset", StringComparison.OrdinalIgnoreCase))
            {
                if (args.Parameters.Count < 2)
                {
                    args.Player.SendErrorMessage("用法：/bp preset <预设名> [玩家名] 或 /bp preset list");
                    return;
                }

                if (args.Parameters[1].Equals("list", StringComparison.OrdinalIgnoreCase))
                {
                    ShowPresetList(args.Player);
                    return;
                }

                string presetName = args.Parameters[1];
                var preset = _presetConfig.GetPreset(presetName);
                if (preset == null)
                {
                    var available = string.Join(", ", _presetConfig.Presets.Keys);
                    args.Player.SendErrorMessage($"未找到预设 '{presetName}'。可用预设：{available}");
                    return;
                }

                string targetArg = args.Parameters.Count > 2 ? args.Parameters[2] : "";
                if (!TryGetPlayerCenter(args, targetArg, out Vector2 center, out int owner))
                    return;

                _generator.ScheduleBarrage(args.Player, center, owner, preset);
                return;
            }

            // 解析直接参数（临时预设）
            if (!ParseCommonParams(args, out int projectileId, out float velX, out float velY, out int count, out float range,
                out float offsetX, out float offsetY, out int damage, out int areaDamage, out float damageRadius, out int paramIndex))
                return;

            string target = "";
            if (paramIndex < args.Parameters.Count)
            {
                target = args.Parameters[paramIndex];
                paramIndex++;
            }

            if (!TryGetPlayerCenter(args, target, out Vector2 centerPos, out int ownerId))
                return;

            // 解析所有后续参数
            if (!ParseFullParameters(args, paramIndex, out int delay, out int buffId, out int buffDuration,
                out int spawnNpcId, out int spawnNpcCount, out int splitCount, out float splitVelX, out float splitVelY,
                out float splitSpreadX, out float splitSpreadY, out float scatterAngle, out bool shootOriginal,
                out bool instantDestroy, out int splitLevels, out int splitInterval, out int childId, out int childCount,
                out float childVelX, out float childVelY, out int childDamage, out float childScatterAngle, out int healAmount,
                out float ai0, out float ai1, out float ai2, out int aiStyle, out int duration))
            {
                args.Player.SendErrorMessage("参数解析失败，请检查输入格式。");
                return;
            }

            Preset simplePreset = BuildTemporaryPreset(projectileId, velX, velY, count, range, offsetX, offsetY, damage,
                areaDamage, damageRadius, delay, buffId, buffDuration, spawnNpcId, spawnNpcCount, splitCount, splitVelX, splitVelY,
                splitSpreadX, splitSpreadY, scatterAngle, shootOriginal, instantDestroy, splitLevels, splitInterval, childId,
                childCount, childVelX, childVelY, childDamage, childScatterAngle, healAmount, ai0, ai1, ai2, aiStyle, duration);

            _generator.ScheduleBarrage(args.Player, centerPos, ownerId, simplePreset);
        }

        // ==================== NPC中心指令 ====================
        private void BarrageNpcCommand(CommandArgs args)
        {
            if (args.Parameters.Count < 2)
            {
                args.Player.SendErrorMessage("用法：/bn <弹幕ID> [速度X] [速度Y] [数量] [范围] [X偏移] [Y偏移] [伤害] [范围伤害] [伤害半径] <NPC ID> [延时(ms)] [Buff ID] [Buff时长(秒)] [召唤怪物ID] [召唤总数] [每层分裂个数] [分裂速度X] [分裂速度Y] [分裂间隔X] [分裂间隔Y] [散射角度] [发射原始(1/0)] [立即消失(1/0)] [分裂次数] [分裂间隔(ms)] [子弹幕ID] [子弹幕数量] [子弹幕速度X] [子弹幕速度Y] [子弹幕伤害] [子弹幕散布角度] [加血量] [AI0] [AI1] [AI2] [AI风格] [持续时间(帧)] 或 /bn preset <预设名> <NPC ID> 或 /bn preset list");
                return;
            }

            if (args.Parameters[0].Equals("preset", StringComparison.OrdinalIgnoreCase))
            {
                if (args.Parameters.Count < 2)
                {
                    args.Player.SendErrorMessage("用法：/bn preset <预设名> <NPC ID> 或 /bn preset list");
                    return;
                }

                if (args.Parameters[1].Equals("list", StringComparison.OrdinalIgnoreCase))
                {
                    ShowPresetList(args.Player);
                    return;
                }

                string presetName = args.Parameters[1];
                var preset = _presetConfig.GetPreset(presetName);
                if (preset == null)
                {
                    var available = string.Join(", ", _presetConfig.Presets.Keys);
                    args.Player.SendErrorMessage($"未找到预设 '{presetName}'。可用预设：{available}");
                    return;
                }

                if (args.Parameters.Count < 3)
                {
                    args.Player.SendErrorMessage("用法：/bn preset <预设名> <NPC ID>");
                    return;
                }

                string presetNpcArg = args.Parameters[2];
                if (!TryGetNpcCenter(presetNpcArg, out Vector2 presetCenter, out string npcError))
                {
                    args.Player.SendErrorMessage(npcError);
                    return;
                }

                _generator.ScheduleBarrage(args.Player, presetCenter, args.Player.Index, preset);
                return;
            }

            if (!ParseCommonParams(args, out int projectileId, out float velX, out float velY, out int count, out float range,
                out float offsetX, out float offsetY, out int damage, out int areaDamage, out float damageRadius, out int paramIndex))
                return;

            if (paramIndex >= args.Parameters.Count)
            {
                args.Player.SendErrorMessage("必须指定NPC ID。");
                return;
            }

            string npcArg = args.Parameters[paramIndex];
            paramIndex++;

            if (!TryGetNpcCenter(npcArg, out Vector2 center, out string error))
            {
                args.Player.SendErrorMessage(error);
                return;
            }

            if (!ParseFullParameters(args, paramIndex, out int delay, out int buffId, out int buffDuration,
                out int spawnNpcId, out int spawnNpcCount, out int splitCount, out float splitVelX, out float splitVelY,
                out float splitSpreadX, out float splitSpreadY, out float scatterAngle, out bool shootOriginal,
                out bool instantDestroy, out int splitLevels, out int splitInterval, out int childId, out int childCount,
                out float childVelX, out float childVelY, out int childDamage, out float childScatterAngle, out int healAmount,
                out float ai0, out float ai1, out float ai2, out int aiStyle, out int duration))
            {
                args.Player.SendErrorMessage("参数解析失败，请检查输入格式。");
                return;
            }

            Preset simplePreset = BuildTemporaryPreset(projectileId, velX, velY, count, range, offsetX, offsetY, damage,
                areaDamage, damageRadius, delay, buffId, buffDuration, spawnNpcId, spawnNpcCount, splitCount, splitVelX, splitVelY,
                splitSpreadX, splitSpreadY, scatterAngle, shootOriginal, instantDestroy, splitLevels, splitInterval, childId,
                childCount, childVelX, childVelY, childDamage, childScatterAngle, healAmount, ai0, ai1, ai2, aiStyle, duration);

            _generator.ScheduleBarrage(args.Player, center, args.Player.Index, simplePreset);
        }

        // ==================== 辅助方法 ====================
        private void ShowPresetList(TSPlayer player)
        {
            var presets = _presetConfig.Presets;
            if (presets.Count == 0)
            {
                player.SendInfoMessage("[弹幕插件] 当前没有可用的预设。");
                return;
            }

            var presetNames = presets.Keys.ToList();
            var message = "预设列表: " + string.Join(", ", presetNames);
            player.SendInfoMessage(message);
        }

        private bool TryGetPlayerCenter(CommandArgs args, string targetArg, out Vector2 center, out int owner)
        {
            center = Vector2.Zero;
            owner = args.Player.Index;

            if (string.IsNullOrEmpty(targetArg) ||
                targetArg.Equals("self", StringComparison.OrdinalIgnoreCase) ||
                targetArg.Equals("me", StringComparison.OrdinalIgnoreCase))
            {
                center = args.Player.TPlayer.Center;
                return true;
            }

            if (!args.Player.HasPermission("barrage.others"))
            {
                args.Player.SendErrorMessage("您没有权限以其他玩家为中心释放弹幕。");
                return false;
            }

            var players = TSPlayer.FindByNameOrID(targetArg);
            if (players.Count == 0)
            {
                args.Player.SendErrorMessage($"未找到玩家 '{targetArg}'。");
                return false;
            }
            if (players.Count > 1)
            {
                args.Player.SendErrorMessage($"找到多个匹配的玩家：{string.Join(", ", players.Select(p => p.Name))}");
                return false;
            }
            var targetPlayer = players[0];
            if (!targetPlayer.Active)
            {
                args.Player.SendErrorMessage($"玩家 '{targetPlayer.Name}' 不在线。");
                return false;
            }
            center = targetPlayer.TPlayer.Center;
            owner = targetPlayer.Index;
            return true;
        }

        private bool TryGetNpcCenter(string npcArg, out Vector2 center, out string errorMsg)
        {
            center = Vector2.Zero;
            if (!int.TryParse(npcArg, out int npcId) || npcId < 0 || npcId >= Main.maxNPCs || !Main.npc[npcId].active)
            {
                errorMsg = $"无效的NPC ID：{npcArg}，必须是一个有效的、存在的NPC数字ID。";
                return false;
            }
            center = Main.npc[npcId].Center;
            errorMsg = null;
            return true;
        }

        private bool ParseCommonParams(CommandArgs args, out int projectileId, out float velX, out float velY, out int count, out float range,
            out float offsetX, out float offsetY, out int damage, out int areaDamage, out float damageRadius, out int paramIndex)
        {
            projectileId = 0; velX = 0f; velY = 0f; count = 1; range = 0f;
            offsetX = 0f; offsetY = 0f; damage = 0; areaDamage = 0; damageRadius = 0f;
            paramIndex = 1;

            if (!int.TryParse(args.Parameters[0], out projectileId) || projectileId < 1 || projectileId >= ProjectileID.Count)
            {
                args.Player.SendErrorMessage("弹幕ID无效，必须是一个有效的数字！");
                return false;
            }

            if (args.Parameters.Count > paramIndex && float.TryParse(args.Parameters[paramIndex], out float velXVal))
            {
                velX = velXVal;
                paramIndex++;
            }
            if (args.Parameters.Count > paramIndex && float.TryParse(args.Parameters[paramIndex], out float velYVal))
            {
                velY = velYVal;
                paramIndex++;
            }
            if (args.Parameters.Count > paramIndex && int.TryParse(args.Parameters[paramIndex], out int countVal) && countVal > 0)
            {
                count = countVal;
                paramIndex++;
            }
            if (args.Parameters.Count > paramIndex && float.TryParse(args.Parameters[paramIndex], out float rangeVal))
            {
                range = rangeVal;
                paramIndex++;
            }
            if (args.Parameters.Count > paramIndex && float.TryParse(args.Parameters[paramIndex], out float offsetXVal))
            {
                offsetX = offsetXVal;
                paramIndex++;
            }
            if (args.Parameters.Count > paramIndex && float.TryParse(args.Parameters[paramIndex], out float offsetYVal))
            {
                offsetY = offsetYVal;
                paramIndex++;
            }
            if (args.Parameters.Count > paramIndex && int.TryParse(args.Parameters[paramIndex], out int damageVal) && damageVal >= 0)
            {
                damage = damageVal;
                paramIndex++;
            }
            if (args.Parameters.Count > paramIndex && int.TryParse(args.Parameters[paramIndex], out int areaDamageVal) && areaDamageVal >= 0)
            {
                areaDamage = areaDamageVal;
                paramIndex++;
            }
            if (args.Parameters.Count > paramIndex && float.TryParse(args.Parameters[paramIndex], out float damageRadiusVal))
            {
                damageRadius = damageRadiusVal;
                paramIndex++;
            }
            return true;
        }

        private bool ParseFullParameters(CommandArgs args, int startIndex,
            out int delay, out int buffId, out int buffDuration,
            out int spawnNpcId, out int spawnNpcCount,
            out int splitCount, out float splitVelX, out float splitVelY,
            out float splitSpreadX, out float splitSpreadY, out float scatterAngle,
            out bool shootOriginal, out bool instantDestroy,
            out int splitLevels, out int splitInterval,
            out int childId, out int childCount,
            out float childVelX, out float childVelY, out int childDamage, out float childScatterAngle,
            out int healAmount,
            out float ai0, out float ai1, out float ai2, out int aiStyle, out int duration)
        {
            int idx = startIndex;

            // 默认值
            delay = 0; buffId = 0; buffDuration = 0;
            spawnNpcId = 0; spawnNpcCount = 0;
            splitCount = 1; splitVelX = 0f; splitVelY = 0f;
            splitSpreadX = 0f; splitSpreadY = 0f; scatterAngle = 0f;
            shootOriginal = true; instantDestroy = false;
            splitLevels = 1; splitInterval = 0;
            childId = 0; childCount = 0;
            childVelX = 0f; childVelY = 0f; childDamage = 0; childScatterAngle = 0f;
            healAmount = 0;
            ai0 = 0f; ai1 = 0f; ai2 = 0f; aiStyle = -1; duration = -1;

            try
            {
                if (idx < args.Parameters.Count && int.TryParse(args.Parameters[idx], out int d)) { delay = d; idx++; }
                if (idx < args.Parameters.Count && int.TryParse(args.Parameters[idx], out int b)) { buffId = b; idx++; }
                if (idx < args.Parameters.Count && int.TryParse(args.Parameters[idx], out int bd)) { buffDuration = bd; idx++; }
                if (idx < args.Parameters.Count && int.TryParse(args.Parameters[idx], out int sn)) { spawnNpcId = sn; idx++; }
                if (idx < args.Parameters.Count && int.TryParse(args.Parameters[idx], out int snc)) { spawnNpcCount = snc; idx++; }
                if (idx < args.Parameters.Count && int.TryParse(args.Parameters[idx], out int sc)) { splitCount = sc; idx++; }
                if (idx < args.Parameters.Count && float.TryParse(args.Parameters[idx], out float svx)) { splitVelX = svx; idx++; }
                if (idx < args.Parameters.Count && float.TryParse(args.Parameters[idx], out float svy)) { splitVelY = svy; idx++; }
                if (idx < args.Parameters.Count && float.TryParse(args.Parameters[idx], out float ssx)) { splitSpreadX = ssx; idx++; }
                if (idx < args.Parameters.Count && float.TryParse(args.Parameters[idx], out float ssy)) { splitSpreadY = ssy; idx++; }
                if (idx < args.Parameters.Count && float.TryParse(args.Parameters[idx], out float sa)) { scatterAngle = sa; idx++; }
                if (idx < args.Parameters.Count && int.TryParse(args.Parameters[idx], out int so)) { shootOriginal = so != 0; idx++; }
                if (idx < args.Parameters.Count && int.TryParse(args.Parameters[idx], out int id)) { instantDestroy = id != 0; idx++; }
                if (idx < args.Parameters.Count && int.TryParse(args.Parameters[idx], out int sl)) { splitLevels = sl; idx++; }
                if (idx < args.Parameters.Count && int.TryParse(args.Parameters[idx], out int si)) { splitInterval = si; idx++; }
                if (idx < args.Parameters.Count && int.TryParse(args.Parameters[idx], out int cid)) { childId = cid; idx++; }
                if (idx < args.Parameters.Count && int.TryParse(args.Parameters[idx], out int cc)) { childCount = cc; idx++; }
                if (idx < args.Parameters.Count && float.TryParse(args.Parameters[idx], out float cvx)) { childVelX = cvx; idx++; }
                if (idx < args.Parameters.Count && float.TryParse(args.Parameters[idx], out float cvy)) { childVelY = cvy; idx++; }
                if (idx < args.Parameters.Count && int.TryParse(args.Parameters[idx], out int cd)) { childDamage = cd; idx++; }
                if (idx < args.Parameters.Count && float.TryParse(args.Parameters[idx], out float csa)) { childScatterAngle = csa; idx++; }
                if (idx < args.Parameters.Count && int.TryParse(args.Parameters[idx], out int ha)) { healAmount = ha; idx++; }
                if (idx < args.Parameters.Count && float.TryParse(args.Parameters[idx], out float a0)) { ai0 = a0; idx++; }
                if (idx < args.Parameters.Count && float.TryParse(args.Parameters[idx], out float a1)) { ai1 = a1; idx++; }
                if (idx < args.Parameters.Count && float.TryParse(args.Parameters[idx], out float a2)) { ai2 = a2; idx++; }
                if (idx < args.Parameters.Count && int.TryParse(args.Parameters[idx], out int ast)) { aiStyle = ast; idx++; }
                if (idx < args.Parameters.Count && int.TryParse(args.Parameters[idx], out int dur)) { duration = dur; idx++; }

                return true;
            }
            catch
            {
                return false;
            }
        }

        private Preset BuildTemporaryPreset(int projectileId, float velX, float velY, int count, float range,
            float offsetX, float offsetY, int damage, int areaDamage, float damageRadius,
            int delay, int buffId, int buffDuration, int spawnNpcId, int spawnNpcCount,
            int splitCount, float splitVelX, float splitVelY, float splitSpreadX, float splitSpreadY, float scatterAngle,
            bool shootOriginal, bool instantDestroy, int splitLevels, int splitInterval,
            int childId, int childCount, float childVelX, float childVelY, int childDamage, float childScatterAngle,
            int healAmount, float ai0, float ai1, float ai2, int aiStyle, int duration)
        {
            return new Preset
            {
                原始 = new OriginalProjectile
                {
                    弹幕ID = projectileId,
                    速度X = velX,
                    速度Y = velY,
                    数量 = count,
                    散布范围 = range,
                    X轴偏移 = offsetX,
                    Y轴偏移 = offsetY,
                    伤害 = damage,
                    AI0 = ai0,
                    AI1 = ai1,
                    AI2 = ai2,
                    AI风格 = aiStyle,
                    持续时间 = duration
                },
                子弹幕 = new ChildProjectile
                {
                    是否触发 = true,
                    子弹幕ID = childId,
                    数量 = childCount,
                    速度X = childVelX,
                    速度Y = childVelY,
                    伤害 = childDamage,
                    散布角度 = childScatterAngle,
                    AI0 = ai0,
                    AI1 = ai1,
                    AI2 = ai2,
                    AI风格 = aiStyle,
                    持续时间 = duration
                },
                分裂 = new SplitProjectile
                {
                    是否触发 = true,
                    分裂次数 = splitLevels,
                    分裂间隔 = splitInterval,
                    每层分裂个数 = splitCount,
                    分裂速度X = splitVelX,
                    分裂速度Y = splitVelY,
                    分裂间隔X = splitSpreadX,
                    分裂间隔Y = splitSpreadY,
                    散射角度 = scatterAngle,
                    启用传统 = false,
                    AI0 = ai0,
                    AI1 = ai1,
                    AI2 = ai2,
                    AI风格 = aiStyle,
                    持续时间 = duration
                },
                延时 = delay,
                加血量 = healAmount,
                伤害半径 = damageRadius,
                范围伤害 = areaDamage,
                BuffID = buffId,
                Buff时长 = buffDuration,
                召唤怪物ID = spawnNpcId,
                召唤总数 = spawnNpcCount,
                立即消失 = instantDestroy,
                发射原始 = shootOriginal
            };
        }
    }

    // ==================== 弹幕生成器（核心逻辑） ====================
    public class BarrageGenerator
    {
        private TextFontConfig _fontConfig;

        public BarrageGenerator(TextFontConfig fontConfig)
        {
            _fontConfig = fontConfig;
        }

        public void ScheduleBarrage(TSPlayer executor, Vector2 center, int owner, Preset preset)
        {
            Task.Run(async () =>
            {
                if (preset.发射原始)
                {
                    GenerateOriginal(center, owner, preset);
                }
                if (preset.子弹幕.是否触发 && preset.子弹幕.数量 > 0)
                {
                    GenerateChild(center, owner, preset);
                }
                if (preset.分裂.是否触发 && preset.分裂.分裂次数 > 0 && preset.分裂.每层分裂个数 > 1)
                {
                    List<Vector2> parentPositions = GetOriginalPositions(center, preset);
                    await GenerateSplitAsync(parentPositions, owner, preset, 0);
                }

                Main.QueueMainThreadAction(() =>
                {
                    if (executor?.Active == true)
                        executor.SendSuccessMessage("弹幕生成完成");
                });
            });
        }

        private void GenerateOriginal(Vector2 center, int owner, Preset preset)
        {
            Random rand = Random.Shared;
            Vector2 fixedOffset = new Vector2(preset.原始.X轴偏移, preset.原始.Y轴偏移);
            Vector2 baseVel = new Vector2(preset.原始.速度X, preset.原始.速度Y);

            // 计算治疗中心
            Vector2 healCenter = Vector2.Zero;
            List<Vector2> spawnPositions = new List<Vector2>();

            for (int i = 0; i < preset.原始.数量; i++)
            {
                float posAngle = (float)(rand.NextDouble() * Math.PI * 2);
                float distance = (float)(rand.NextDouble() * preset.原始.散布范围);
                float randomOffsetX = (float)(Math.Cos(posAngle) * distance);
                float randomOffsetY = (float)(Math.Sin(posAngle) * distance);
                Vector2 randomOffset = new Vector2(randomOffsetX, randomOffsetY);
                Vector2 spawnPos = center + fixedOffset + randomOffset;
                spawnPositions.Add(spawnPos);
                healCenter += spawnPos;
            }
            if (spawnPositions.Count > 0) healCenter /= spawnPositions.Count;

            // 治疗
            if (preset.加血量 > 0 && preset.伤害半径 > 0)
            {
                Main.QueueMainThreadAction(() =>
                {
                    foreach (TSPlayer player in TShock.Players)
                    {
                        if (player?.Active == true && Vector2.Distance(player.TPlayer.Center, healCenter) <= preset.伤害半径)
                            player.Heal(preset.加血量);
                    }
                });
            }

            // 生成原始弹幕
            for (int i = 0; i < preset.原始.数量; i++)
            {
                int spawnForThis = preset.召唤总数 / preset.原始.数量;
                if (i < preset.召唤总数 % preset.原始.数量) spawnForThis++;

                int projIndex = Projectile.NewProjectile(
                    new EntitySource_WorldEvent(),
                    spawnPositions[i].X, spawnPositions[i].Y,
                    baseVel.X, baseVel.Y,
                    preset.原始.弹幕ID,
                    preset.原始.伤害,
                    0f,
                    owner,
                    preset.原始.AI0,
                    preset.原始.AI1,
                    preset.原始.AI2,
                    null
                );
                if (projIndex >= 0 && projIndex < Main.maxProjectiles)
                {
                    ApplyAreaEffects(spawnPositions[i], preset.范围伤害, preset.伤害半径, preset.BuffID, preset.Buff时长, preset.召唤怪物ID, spawnForThis);
                    if (preset.立即消失)
                    {
                        Main.projectile[projIndex].active = false;
                        NetMessage.SendData(28, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
                    }
                    else
                    {
                        if (preset.原始.持续时间 > 0)
                        {
                            Main.projectile[projIndex].timeLeft = preset.原始.持续时间;
                        }
                        if (preset.原始.AI风格 >= 0)
                        {
                            Main.projectile[projIndex].aiStyle = preset.原始.AI风格;
                        }
                        Main.projectile[projIndex].netUpdate = true;
                        NetMessage.SendData(27, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
                    }
                }
            }
        }

        private void GenerateChild(Vector2 center, int owner, Preset preset)
        {
            Random rand = Random.Shared;
            Vector2 fixedOffset = new Vector2(preset.原始.X轴偏移, preset.原始.Y轴偏移);
            Vector2 baseVel = new Vector2(preset.原始.速度X, preset.原始.速度Y);

            for (int i = 0; i < preset.原始.数量; i++)
            {
                float posAngle = (float)(rand.NextDouble() * Math.PI * 2);
                float distance = (float)(rand.NextDouble() * preset.原始.散布范围);
                float randomOffsetX = (float)(Math.Cos(posAngle) * distance);
                float randomOffsetY = (float)(Math.Sin(posAngle) * distance);
                Vector2 randomOffset = new Vector2(randomOffsetX, randomOffsetY);
                Vector2 spawnPos = center + fixedOffset + randomOffset;

                Vector2 childBaseVel = (preset.子弹幕.速度X != 0f || preset.子弹幕.速度Y != 0f) ?
                    new Vector2(preset.子弹幕.速度X, preset.子弹幕.速度Y) : baseVel;
                int childDamageVal = (preset.子弹幕.伤害 > 0) ? preset.子弹幕.伤害 : preset.原始.伤害;

                for (int c = 0; c < preset.子弹幕.数量; c++)
                {
                    Vector2 vel;
                    if (preset.子弹幕.散布角度 > 0f)
                    {
                        float baseAngle = (float)Math.Atan2(childBaseVel.Y, childBaseVel.X);
                        float baseSpeed = childBaseVel.Length();
                        if (baseSpeed < 0.001f) baseSpeed = 1f;
                        float halfAngle = preset.子弹幕.散布角度 * 0.5f * (float)Math.PI / 180f;
                        float t = (preset.子弹幕.数量 > 1) ? (float)c / (preset.子弹幕.数量 - 1) : 0.5f;
                        float offsetAngle = -halfAngle + 2 * halfAngle * t;
                        float newAngle = baseAngle + offsetAngle;
                        vel = new Vector2((float)Math.Cos(newAngle) * baseSpeed, (float)Math.Sin(newAngle) * baseSpeed);
                    }
                    else
                    {
                        vel = childBaseVel;
                    }

                    int actualChildId = (preset.子弹幕.子弹幕ID > 0) ? preset.子弹幕.子弹幕ID : preset.原始.弹幕ID;
                    int projIndex = Projectile.NewProjectile(
                        new EntitySource_WorldEvent(),
                        spawnPos.X, spawnPos.Y,
                        vel.X, vel.Y,
                        actualChildId,
                        childDamageVal,
                        0f,
                        owner,
                        preset.子弹幕.AI0,
                        preset.子弹幕.AI1,
                        preset.子弹幕.AI2,
                        null
                    );
                    if (projIndex >= 0 && projIndex < Main.maxProjectiles)
                    {
                        ApplyAreaEffects(spawnPos, preset.范围伤害, preset.伤害半径, preset.BuffID, preset.Buff时长, 0, 0);
                        if (preset.立即消失)
                        {
                            Main.projectile[projIndex].active = false;
                            NetMessage.SendData(28, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
                        }
                        else
                        {
                            if (preset.子弹幕.持续时间 > 0)
                            {
                                Main.projectile[projIndex].timeLeft = preset.子弹幕.持续时间;
                            }
                            if (preset.子弹幕.AI风格 >= 0)
                            {
                                Main.projectile[projIndex].aiStyle = preset.子弹幕.AI风格;
                            }
                            Main.projectile[projIndex].netUpdate = true;
                            NetMessage.SendData(27, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
                        }
                    }
                }
            }
        }

        private List<Vector2> GetOriginalPositions(Vector2 center, Preset preset)
        {
            List<Vector2> positions = new List<Vector2>();
            Random rand = Random.Shared;
            Vector2 fixedOffset = new Vector2(preset.原始.X轴偏移, preset.原始.Y轴偏移);
            for (int i = 0; i < preset.原始.数量; i++)
            {
                float posAngle = (float)(rand.NextDouble() * Math.PI * 2);
                float distance = (float)(rand.NextDouble() * preset.原始.散布范围);
                float randomOffsetX = (float)(Math.Cos(posAngle) * distance);
                float randomOffsetY = (float)(Math.Sin(posAngle) * distance);
                Vector2 randomOffset = new Vector2(randomOffsetX, randomOffsetY);
                Vector2 spawnPos = center + fixedOffset + randomOffset;
                positions.Add(spawnPos);
            }
            return positions;
        }

        private async Task GenerateSplitAsync(List<Vector2> parentPositions, int owner, Preset preset, int level)
        {
            if (level >= preset.分裂.分裂次数) return;
            if (parentPositions.Count == 0) return;

            Random rand = Random.Shared;
            Vector2 baseVel = new Vector2(preset.原始.速度X, preset.原始.速度Y);
            List<Vector2> newPositions = new List<Vector2>();

            // 优先级：传统 > 环形/阵列 > 差度位/差度/差位 > 无分裂
            if (preset.分裂.启用传统)
            {
                Vector2 baseSplitVel = (preset.分裂.分裂速度X != 0f || preset.分裂.分裂速度Y != 0f) ?
                    new Vector2(preset.分裂.分裂速度X, preset.分裂.分裂速度Y) : baseVel;

                for (int p = 0; p < parentPositions.Count; p++)
                {
                    Vector2 pos = parentPositions[p];
                    for (int s = 0; s < preset.分裂.每层分裂个数 - 1; s++)
                    {
                        Vector2 vel;
                        if (preset.分裂.散射角度 > 0f)
                        {
                            float baseAngle = (float)Math.Atan2(baseSplitVel.Y, baseSplitVel.X);
                            float baseSpeed = baseSplitVel.Length();
                            if (baseSpeed < 0.001f) baseSpeed = 1f;
                            float halfAngle = preset.分裂.散射角度 * 0.5f * (float)Math.PI / 180f;
                            float t = (preset.分裂.每层分裂个数 - 1 > 1) ? (float)s / (preset.分裂.每层分裂个数 - 2) : 0.5f;
                            float offsetAngle = -halfAngle + 2 * halfAngle * t;
                            float newAngle = baseAngle + offsetAngle;
                            vel = new Vector2((float)Math.Cos(newAngle) * baseSpeed, (float)Math.Sin(newAngle) * baseSpeed);
                        }
                        else if (preset.分裂.分裂间隔X != 0f || preset.分裂.分裂间隔Y != 0f)
                        {
                            float k = s - (preset.分裂.每层分裂个数 - 2) / 2f;
                            vel = new Vector2(baseSplitVel.X + k * preset.分裂.分裂间隔X, baseSplitVel.Y + k * preset.分裂.分裂间隔Y);
                        }
                        else
                        {
                            vel = baseSplitVel;
                        }

                        int projIndex = Projectile.NewProjectile(
                            new EntitySource_WorldEvent(),
                            pos.X, pos.Y,
                            vel.X, vel.Y,
                            preset.原始.弹幕ID,
                            preset.原始.伤害,
                            0f,
                            owner,
                            preset.分裂.AI0,
                            preset.分裂.AI1,
                            preset.分裂.AI2,
                            null
                        );
                        if (projIndex >= 0 && projIndex < Main.maxProjectiles)
                        {
                            ApplyAreaEffects(pos, preset.范围伤害, preset.伤害半径, preset.BuffID, preset.Buff时长, 0, 0);
                            if (preset.立即消失)
                            {
                                Main.projectile[projIndex].active = false;
                                NetMessage.SendData(28, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
                            }
                            else
                            {
                                if (preset.分裂.持续时间 > 0)
                                {
                                    Main.projectile[projIndex].timeLeft = preset.分裂.持续时间;
                                }
                                if (preset.分裂.AI风格 >= 0)
                                {
                                    Main.projectile[projIndex].aiStyle = preset.分裂.AI风格;
                                }
                                Main.projectile[projIndex].netUpdate = true;
                                NetMessage.SendData(27, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
                                newPositions.Add(pos);
                            }
                        }
                    }
                }
            }
            else if (preset.分裂.启用环形 || preset.分裂.启用阵列)
            {
                // 环形散射
                if (preset.分裂.启用环形)
                {
                    int ringCount = preset.分裂.环形数量;
                    if (ringCount > 0)
                    {
                        float angleStep = preset.分裂.环形角度步长;
                        if (angleStep == 0) angleStep = 360f / ringCount;

                        Vector2 baseSplitVel = (preset.分裂.分裂速度X != 0f || preset.分裂.分裂速度Y != 0f) ?
                            new Vector2(preset.分裂.分裂速度X, preset.分裂.分裂速度Y) : baseVel;

                        for (int p = 0; p < parentPositions.Count; p++)
                        {
                            Vector2 pos = parentPositions[p];
                            for (int s = 0; s < ringCount; s++)
                            {
                                float angle = preset.分裂.环形起始角度 + s * angleStep;
                                float rad = angle * MathHelper.Pi / 180f;
                                Vector2 offset = new Vector2((float)Math.Cos(rad), (float)Math.Sin(rad)) * preset.分裂.环形半径;
                                Vector2 spawnPos = pos + offset;
                                Vector2 velocity = baseSplitVel;

                                int projIndex = Projectile.NewProjectile(
                                    new EntitySource_WorldEvent(),
                                    spawnPos.X, spawnPos.Y,
                                    velocity.X, velocity.Y,
                                    preset.原始.弹幕ID,
                                    preset.原始.伤害,
                                    0f,
                                    owner,
                                    preset.分裂.AI0,
                                    preset.分裂.AI1,
                                    preset.分裂.AI2,
                                    null
                                );
                                if (projIndex >= 0 && projIndex < Main.maxProjectiles)
                                {
                                    ApplyAreaEffects(spawnPos, preset.范围伤害, preset.伤害半径, preset.BuffID, preset.Buff时长, 0, 0);
                                    if (preset.立即消失)
                                    {
                                        Main.projectile[projIndex].active = false;
                                        NetMessage.SendData(28, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
                                    }
                                    else
                                    {
                                        if (preset.分裂.持续时间 > 0)
                                        {
                                            Main.projectile[projIndex].timeLeft = preset.分裂.持续时间;
                                        }
                                        if (preset.分裂.AI风格 >= 0)
                                        {
                                            Main.projectile[projIndex].aiStyle = preset.分裂.AI风格;
                                        }
                                        Main.projectile[projIndex].netUpdate = true;
                                        NetMessage.SendData(27, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
                                        newPositions.Add(spawnPos);
                                    }
                                }
                            }
                        }
                    }
                }

                // 直线阵列
                if (preset.分裂.启用阵列)
                {
                    int arrayCnt = preset.分裂.阵列数量;
                    if (arrayCnt > 0)
                    {
                        Vector2 dir = new Vector2(preset.分裂.阵列方向X, preset.分裂.阵列方向Y);
                        if (dir.Length() < 0.001f) dir = Vector2.UnitX;
                        dir.Normalize();
                        Vector2 perp = new Vector2(-dir.Y, dir.X);

                        Vector2 baseSplitVel = (preset.分裂.分裂速度X != 0f || preset.分裂.分裂速度Y != 0f) ?
                            new Vector2(preset.分裂.分裂速度X, preset.分裂.分裂速度Y) : baseVel;

                        for (int p = 0; p < parentPositions.Count; p++)
                        {
                            Vector2 pos = parentPositions[p];
                            for (int s = 0; s < arrayCnt; s++)
                            {
                                float offsetAmt = (s - (arrayCnt - 1) / 2f);
                                Vector2 offset = dir * offsetAmt * preset.分裂.阵列X间距 + perp * offsetAmt * preset.分裂.阵列Y间距;
                                Vector2 spawnPos = pos + offset;
                                Vector2 velocity = baseSplitVel;

                                int projIndex = Projectile.NewProjectile(
                                    new EntitySource_WorldEvent(),
                                    spawnPos.X, spawnPos.Y,
                                    velocity.X, velocity.Y,
                                    preset.原始.弹幕ID,
                                    preset.原始.伤害,
                                    0f,
                                    owner,
                                    preset.分裂.AI0,
                                    preset.分裂.AI1,
                                    preset.分裂.AI2,
                                    null
                                );
                                if (projIndex >= 0 && projIndex < Main.maxProjectiles)
                                {
                                    ApplyAreaEffects(spawnPos, preset.范围伤害, preset.伤害半径, preset.BuffID, preset.Buff时长, 0, 0);
                                    if (preset.立即消失)
                                    {
                                        Main.projectile[projIndex].active = false;
                                        NetMessage.SendData(28, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
                                    }
                                    else
                                    {
                                        if (preset.分裂.持续时间 > 0)
                                        {
                                            Main.projectile[projIndex].timeLeft = preset.分裂.持续时间;
                                        }
                                        if (preset.分裂.AI风格 >= 0)
                                        {
                                            Main.projectile[projIndex].aiStyle = preset.分裂.AI风格;
                                        }
                                        Main.projectile[projIndex].netUpdate = true;
                                        NetMessage.SendData(27, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
                                        newPositions.Add(spawnPos);
                                    }
                                }
                            }
                        }
                    }
                }
            }
            else if (preset.分裂.启用差度位 || preset.分裂.启用差度 || preset.分裂.启用差位)
            {
                // 差度位模式（环形散射，半径和角度可控）
                if (preset.分裂.启用差度位 && preset.分裂.差度位射数 > 0 && preset.分裂.差度位半径 > 0)
                {
                    float startAngle = preset.分裂.差度位始角;
                    int count = preset.分裂.差度位射数;
                    float angleStep = preset.分裂.差度位射角;
                    float radius = preset.分裂.差度位半径;

                    for (int p = 0; p < parentPositions.Count; p++)
                    {
                        Vector2 pos = parentPositions[p];
                        for (int i = 0; i < count; i++)
                        {
                            float angle = startAngle + i * angleStep;
                            float rad = angle * MathHelper.Pi / 180f;
                            Vector2 offset = new Vector2((float)Math.Cos(rad), (float)Math.Sin(rad)) * radius;
                            Vector2 spawnPos = pos + offset;

                            int projIndex = Projectile.NewProjectile(
                                new EntitySource_WorldEvent(),
                                spawnPos.X, spawnPos.Y,
                                preset.分裂.分裂速度X, preset.分裂.分裂速度Y,
                                preset.原始.弹幕ID,
                                preset.原始.伤害,
                                0f,
                                owner,
                                preset.分裂.AI0,
                                preset.分裂.AI1,
                                preset.分裂.AI2,
                                null
                            );
                            if (projIndex >= 0 && projIndex < Main.maxProjectiles)
                            {
                                ApplyAreaEffects(spawnPos, preset.范围伤害, preset.伤害半径, preset.BuffID, preset.Buff时长, 0, 0);
                                if (preset.立即消失)
                                {
                                    Main.projectile[projIndex].active = false;
                                    NetMessage.SendData(28, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
                                }
                                else
                                {
                                    if (preset.分裂.持续时间 > 0)
                                    {
                                        Main.projectile[projIndex].timeLeft = preset.分裂.持续时间;
                                    }
                                    if (preset.分裂.AI风格 >= 0)
                                    {
                                        Main.projectile[projIndex].aiStyle = preset.分裂.AI风格;
                                    }
                                    Main.projectile[projIndex].netUpdate = true;
                                    NetMessage.SendData(27, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
                                    newPositions.Add(spawnPos);
                                }
                            }
                        }
                    }
                }

                // 差度模式（扇形散射）
                if (preset.分裂.启用差度 && preset.分裂.差度射数 > 0 && preset.分裂.差度射角 != 0f)
                {
                    Vector2 baseDir = new Vector2(preset.分裂.分裂速度X, preset.分裂.分裂速度Y);
                    if (baseDir.Length() < 0.001f) baseDir = new Vector2(1, 0);
                    float baseAngle = (float)Math.Atan2(baseDir.Y, baseDir.X);
                    float halfAngle = preset.分裂.差度射角 * 0.5f * MathHelper.Pi / 180f;
                    int count = preset.分裂.差度射数;

                    for (int p = 0; p < parentPositions.Count; p++)
                    {
                        Vector2 pos = parentPositions[p];
                        for (int i = 0; i < count; i++)
                        {
                            float t = (count > 1) ? (float)i / (count - 1) : 0.5f;
                            float offsetAngle = -halfAngle + 2 * halfAngle * t;
                            float newAngle = baseAngle + offsetAngle;
                            float speed = baseDir.Length();
                            Vector2 vel = new Vector2((float)Math.Cos(newAngle) * speed, (float)Math.Sin(newAngle) * speed);

                            int projIndex = Projectile.NewProjectile(
                                new EntitySource_WorldEvent(),
                                pos.X, pos.Y,
                                vel.X, vel.Y,
                                preset.原始.弹幕ID,
                                preset.原始.伤害,
                                0f,
                                owner,
                                preset.分裂.AI0,
                                preset.分裂.AI1,
                                preset.分裂.AI2,
                                null
                            );
                            if (projIndex >= 0 && projIndex < Main.maxProjectiles)
                            {
                                ApplyAreaEffects(pos, preset.范围伤害, preset.伤害半径, preset.BuffID, preset.Buff时长, 0, 0);
                                if (preset.立即消失)
                                {
                                    Main.projectile[projIndex].active = false;
                                    NetMessage.SendData(28, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
                                }
                                else
                                {
                                    if (preset.分裂.持续时间 > 0)
                                    {
                                        Main.projectile[projIndex].timeLeft = preset.分裂.持续时间;
                                    }
                                    if (preset.分裂.AI风格 >= 0)
                                    {
                                        Main.projectile[projIndex].aiStyle = preset.分裂.AI风格;
                                    }
                                    Main.projectile[projIndex].netUpdate = true;
                                    NetMessage.SendData(27, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
                                    newPositions.Add(pos);
                                }
                            }
                        }
                    }
                }

                // 差位模式（线性偏移）
                if (preset.分裂.启用差位 && preset.分裂.差位射数 > 0)
                {
                    float offsetX = preset.分裂.差位偏移X;
                    float offsetY = preset.分裂.差位偏移Y;
                    int count = preset.分裂.差位射数;

                    for (int p = 0; p < parentPositions.Count; p++)
                    {
                        Vector2 pos = parentPositions[p];
                        for (int i = 0; i < count; i++)
                        {
                            float dx = offsetX * i;
                            float dy = offsetY * i;
                            Vector2 spawnPos = pos + new Vector2(dx, dy);

                            int projIndex = Projectile.NewProjectile(
                                new EntitySource_WorldEvent(),
                                spawnPos.X, spawnPos.Y,
                                preset.分裂.分裂速度X, preset.分裂.分裂速度Y,
                                preset.原始.弹幕ID,
                                preset.原始.伤害,
                                0f,
                                owner,
                                preset.分裂.AI0,
                                preset.分裂.AI1,
                                preset.分裂.AI2,
                                null
                            );
                            if (projIndex >= 0 && projIndex < Main.maxProjectiles)
                            {
                                ApplyAreaEffects(spawnPos, preset.范围伤害, preset.伤害半径, preset.BuffID, preset.Buff时长, 0, 0);
                                if (preset.立即消失)
                                {
                                    Main.projectile[projIndex].active = false;
                                    NetMessage.SendData(28, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
                                }
                                else
                                {
                                    if (preset.分裂.持续时间 > 0)
                                    {
                                        Main.projectile[projIndex].timeLeft = preset.分裂.持续时间;
                                    }
                                    if (preset.分裂.AI风格 >= 0)
                                    {
                                        Main.projectile[projIndex].aiStyle = preset.分裂.AI风格;
                                    }
                                    Main.projectile[projIndex].netUpdate = true;
                                    NetMessage.SendData(27, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
                                    newPositions.Add(spawnPos);
                                }
                            }
                        }
                    }
                }
            }
            else
            {
                return;
            }

            if (preset.分裂.分裂间隔 > 0)
                await Task.Delay(preset.分裂.分裂间隔);

            if (newPositions.Count > 0 && level + 1 < preset.分裂.分裂次数)
            {
                await GenerateSplitAsync(newPositions, owner, preset, level + 1);
            }
        }

        private void ApplyAreaEffects(Vector2 spawnPos, int areaDamage, float damageRadius, int buffId, int buffDurationSec, int spawnNpcId, int spawnCount)
        {
            if (areaDamage > 0 && damageRadius > 0)
            {
                foreach (TSPlayer player in TShock.Players)
                {
                    if (player?.Active == true && Vector2.Distance(player.TPlayer.Center, spawnPos) <= damageRadius)
                        player.DamagePlayer(areaDamage);
                }
                for (int j = 0; j < Main.maxNPCs; j++)
                {
                    NPC npc = Main.npc[j];
                    if (npc.active && !npc.friendly && Vector2.Distance(npc.Center, spawnPos) <= damageRadius)
                        npc.StrikeNPC(areaDamage, 0f, 0);
                }
            }

            if (buffId > 0 && buffDurationSec > 0 && damageRadius > 0)
            {
                int buffDurationTicks = buffDurationSec * 60;
                foreach (TSPlayer player in TShock.Players)
                {
                    if (player?.Active == true && Vector2.Distance(player.TPlayer.Center, spawnPos) <= damageRadius)
                        player.SetBuff(buffId, buffDurationTicks);
                }
                for (int j = 0; j < Main.maxNPCs; j++)
                {
                    NPC npc = Main.npc[j];
                    if (npc.active && !npc.friendly && Vector2.Distance(npc.Center, spawnPos) <= damageRadius)
                        npc.AddBuff(buffId, buffDurationTicks);
                }
            }

            if (spawnNpcId > 0 && spawnCount > 0)
            {
                for (int s = 0; s < spawnCount; s++)
                {
                    NPC.NewNPC(new EntitySource_WorldEvent(), (int)spawnPos.X, (int)spawnPos.Y, spawnNpcId);
                }
            }
        }

        // ==================== 弹幕写字 ====================
        public void GenerateText(TextParams p)
        {
            int charWidth = 5;
            int charHeight = 5;

            int totalWidth = 0;
            foreach (char c in p.Text)
            {
                totalWidth += charWidth + p.CharSpacing;
            }
            totalWidth -= p.CharSpacing;

            Vector2 startPos = p.Position - new Vector2(totalWidth * p.Scale / 2f, charHeight * p.Scale / 2f);

            int xOffset = 0;
            foreach (char c in p.Text)
            {
                string pattern = _fontConfig.GetCharacterPattern(c);
                var rows = pattern.Split('\n');
                if (rows.Length != charHeight)
                {
                    TShock.Log.ConsoleError($"[弹幕插件] 字符 '{c}' 的点阵高度为 {rows.Length}，应为 {charHeight}，已跳过");
                    xOffset += charWidth + p.CharSpacing;
                    continue;
                }

                bool valid = true;
                for (int row = 0; row < charHeight; row++)
                {
                    string line = rows[row];
                    if (line.Length > charWidth) line = line.Substring(0, charWidth);
                    else if (line.Length < charWidth) line = line.PadRight(charWidth, '0');
                    rows[row] = line;

                    if (line.Any(ch => ch != '0' && ch != '1'))
                    {
                        TShock.Log.ConsoleError($"[弹幕插件] 字符 '{c}' 第 {row + 1} 行包含非法字符 '{line}'，已跳过");
                        valid = false;
                        break;
                    }
                }
                if (!valid)
                {
                    xOffset += charWidth + p.CharSpacing;
                    continue;
                }

                for (int row = 0; row < charHeight; row++)
                {
                    string line = rows[row];
                    for (int col = 0; col < charWidth; col++)
                    {
                        if (line[col] == '1')
                        {
                            float posX = startPos.X + (xOffset + col) * p.Scale;
                            float posY = startPos.Y + row * p.Scale;
                            int projIndex = Projectile.NewProjectile(
                                new EntitySource_WorldEvent(),
                                posX, posY,
                                0f, 0f,
                                p.ProjectileId,
                                p.Damage,
                                0f,
                                p.Owner
                            );
                            if (projIndex >= 0 && projIndex < Main.maxProjectiles)
                            {
                                NetMessage.SendData(27, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
                            }
                        }
                    }
                }
                xOffset += charWidth + p.CharSpacing;
            }
        }
    }
}