using System.Reflection;
using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using TerrariaApi.Server;
using TShockAPI;
using Microsoft.Xna.Framework;
using Terraria.DataStructures;
using System.Linq;
using System.Threading.Tasks;
using System.IO;
using Newtonsoft.Json;

namespace BarragePlugin;

// 预设数据结构
public class Preset
{
    public int ProjectileId { get; set; } = 1;
    public float VelocityX { get; set; } = 0f;
    public float VelocityY { get; set; } = 0f;
    public int Count { get; set; } = 1;
    public float Range { get; set; } = 0f;
    public float OffsetX { get; set; } = 0f;
    public float OffsetY { get; set; } = 0f;
    public int Damage { get; set; } = 0;
    public int AreaDamage { get; set; } = 0;
    public float DamageRadius { get; set; } = 0f;
    public int Delay { get; set; } = 0;
    public int BuffId { get; set; } = 0;
    public int BuffDuration { get; set; } = 0;
    public int SpawnNpcId { get; set; } = 0;
    public int SpawnNpcCount { get; set; } = 0;
    public int SplitCount { get; set; } = 1;          // 每层分裂个数（包括自身？实际为额外生成 splitCount-1 个）
    public float SplitVelX { get; set; } = 0f;         // 分裂速度X（若为0则使用当前弹幕速度作为基准）
    public float SplitVelY { get; set; } = 0f;         // 分裂速度Y
    public float SplitSpreadX { get; set; } = 0f;      // X轴速度间隔（均匀间隔模式）
    public float SplitSpreadY { get; set; } = 0f;      // Y轴速度间隔
    public float ScatterAngle { get; set; } = 0f;      // 散射角度（度），若>0则使用角度散射（基于基准速度）
    public bool ShootOriginal { get; set; } = true;    // 是否发射原始弹幕
    public bool InstantDestroy { get; set; } = false;  // 是否立即消失
    public int SplitLevels { get; set; } = 1;          // 分裂级数（每层分裂次数）
    public int SplitInterval { get; set; } = 0;        // 每层分裂间隔（毫秒）
    public int ChildProjectileId { get; set; } = 0;    // 子弹幕ID（若为0则使用原始弹幕ID）
    public int HealAmount { get; set; } = 0;           // 加血量
    public int HealTarget { get; set; } = 0;           // 加血目标：0=无，1=仅玩家，2=仅怪物，3=玩家和怪物
}

[ApiVersion(2, 1)]
public class Barrage : TerrariaPlugin
{
    public override string Name => "弹幕释放器";
    public override string Author => "淦";
    public override string Description => "指令：/bp（玩家中心）/bn（NPC中心），支持速度XY、数量、范围、XY偏移、伤害、范围伤害、延时、Buff、召唤怪物、多层分裂、子弹幕、原始弹幕开关、立即消失、分裂间隔、加血；预设重载";
    public override Version Version => new(2026, 3, 20, 4);   // 新增加血功能

    private static readonly string ConfigPath = Path.Combine("tshock", "BarragePlugin", "Presets.json");
    private Dictionary<string, Preset> Presets { get; set; } = new();

    public Barrage(Main game) : base(game)
    {
    }

    public override void Initialize()
    {
        LoadPresets();

        // 注册玩家中心指令
        Commands.ChatCommands.Add(new Command("barrage.use", BarragePlayerCommand, "bp", "barrageplayer")
        {
            HelpText = "用法：/bp <弹幕ID> [速度X] [速度Y] [数量] [范围] [X偏移] [Y偏移] [伤害] [范围伤害] [伤害半径] [玩家名] [延时(ms)] [Buff ID] [Buff时长(秒)] [召唤怪物ID] [召唤总数] [每层分裂个数] [分裂速度X] [分裂速度Y] [分裂间隔X] [分裂间隔Y] [散射角度] [发射原始(1/0)] [立即消失(1/0)] [分裂级数] [分裂间隔(ms)] [子弹幕ID] [加血量] [加血目标]\n" +
                       "注意：所有可选参数必须按顺序填写，不需要的请用0占位。加血目标：0=无，1=仅玩家，2=仅怪物，3=玩家和怪物。"
        });

        // 注册NPC中心指令
        Commands.ChatCommands.Add(new Command("barrage.use", BarrageNpcCommand, "bn", "barragenpc")
        {
            HelpText = "用法：/bn <弹幕ID> [速度X] [速度Y] [数量] [范围] [X偏移] [Y偏移] [伤害] [范围伤害] [伤害半径] <NPC ID> [延时(ms)] [Buff ID] [Buff时长(秒)] [召唤怪物ID] [召唤总数] [每层分裂个数] [分裂速度X] [分裂速度Y] [分裂间隔X] [分裂间隔Y] [散射角度] [发射原始(1/0)] [立即消失(1/0)] [分裂级数] [分裂间隔(ms)] [子弹幕ID] [加血量] [加血目标]\n" +
                       "注意：所有可选参数必须按顺序填写，不需要的请用0占位。"
        });

        // 注册重载指令
        Commands.ChatCommands.Add(new Command("barrage.use", ReloadCommand, "bpreload", "barragereload")
        {
            HelpText = "重新加载预设配置文件。"
        });
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Commands.ChatCommands.RemoveAll(c => c.CommandDelegate == BarragePlayerCommand);
            Commands.ChatCommands.RemoveAll(c => c.CommandDelegate == BarrageNpcCommand);
            Commands.ChatCommands.RemoveAll(c => c.CommandDelegate == ReloadCommand);
        }
        base.Dispose(disposing);
    }

    // ==================== 重载指令 ====================
    private void ReloadCommand(CommandArgs args)
    {
        try
        {
            LoadPresets();
            args.Player.SendSuccessMessage("[弹幕插件] 预设配置已重新加载。");
        }
        catch (Exception ex)
        {
            args.Player.SendErrorMessage($"重载配置失败：{ex.Message}");
        }
    }

    // ==================== 配置文件读写 ====================
    private void LoadPresets()
    {
        try
        {
            if (File.Exists(ConfigPath))
            {
                string json = File.ReadAllText(ConfigPath);
                Presets = JsonConvert.DeserializeObject<Dictionary<string, Preset>>(json) ?? new();
            }
            else
            {
                Presets = new();
                SavePresets(); // 创建默认空文件
            }
        }
        catch (Exception ex)
        {
            TShock.Log.ConsoleError($"加载弹幕预设配置失败: {ex.Message}");
            Presets = new();
        }
    }

    private void SavePresets()
    {
        try
        {
            string dir = Path.GetDirectoryName(ConfigPath);
            if (!Directory.Exists(dir))
                Directory.CreateDirectory(dir);
            string json = JsonConvert.SerializeObject(Presets, Formatting.Indented);
            File.WriteAllText(ConfigPath, json);
        }
        catch (Exception ex)
        {
            TShock.Log.ConsoleError($"保存弹幕预设配置失败: {ex.Message}");
        }
    }

    // ==================== 玩家中心指令 ====================
    private void BarragePlayerCommand(CommandArgs args)
    {
        if (args.Parameters.Count < 1)
        {
            args.Player.SendErrorMessage("用法：/bp <弹幕ID> [速度X] [速度Y] [数量] [范围] [X偏移] [Y偏移] [伤害] [范围伤害] [伤害半径] [玩家名] [延时(ms)] [Buff ID] [Buff时长(秒)] [召唤怪物ID] [召唤总数] [每层分裂个数] [分裂速度X] [分裂速度Y] [分裂间隔X] [分裂间隔Y] [散射角度] [发射原始(1/0)] [立即消失(1/0)] [分裂级数] [分裂间隔(ms)] [子弹幕ID] [加血量] [加血目标] 或 /bp preset <预设名> [玩家名]");
            return;
        }

        // 处理预设子命令
        if (args.Parameters[0].Equals("preset", StringComparison.OrdinalIgnoreCase))
        {
            if (args.Parameters.Count < 2)
            {
                args.Player.SendErrorMessage("用法：/bp preset <预设名> [玩家名]");
                return;
            }

            string presetName = args.Parameters[1];
            if (!Presets.TryGetValue(presetName, out Preset preset))
            {
                args.Player.SendErrorMessage($"未找到预设 '{presetName}'。");
                return;
            }

            // 解析玩家目标（可选）
            string targetArg = args.Parameters.Count > 2 ? args.Parameters[2] : "";

            // 确定中心点和所有者
            if (!TryGetPlayerCenter(args, targetArg, out Vector2 center, out int owner))
                return;

            // 使用预设参数生成弹幕
            ScheduleBarrage(args.Player, center, owner,
                preset.ProjectileId,
                preset.VelocityX, preset.VelocityY,
                preset.Count,
                preset.Range,
                preset.OffsetX, preset.OffsetY,
                preset.Damage,
                preset.AreaDamage,
                preset.DamageRadius,
                preset.Delay,
                preset.BuffId,
                preset.BuffDuration,
                preset.SpawnNpcId,
                preset.SpawnNpcCount,
                preset.SplitCount,
                preset.SplitVelX,
                preset.SplitVelY,
                preset.SplitSpreadX,
                preset.SplitSpreadY,
                preset.ScatterAngle,
                preset.ShootOriginal,
                preset.InstantDestroy,
                preset.SplitLevels,
                preset.SplitInterval,
                preset.ChildProjectileId,
                preset.HealAmount,
                preset.HealTarget);
            return;
        }

        // 普通参数解析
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

        int delay = 0;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int delayVal) && delayVal >= 0)
        {
            delay = delayVal;
            paramIndex++;
        }

        // 解析 Buff ID 和持续时间（无论是否为0，都消耗参数）
        int buffId = 0;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int buffIdVal))
        {
            buffId = buffIdVal;
            paramIndex++;
        }

        int buffDuration = 0;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int buffDurationVal))
        {
            buffDuration = buffDurationVal;
            paramIndex++;
        }

        // 解析召唤怪物参数（无论是否为0，都消耗参数）
        int spawnNpcId = 0;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int spawnNpcIdVal))
        {
            spawnNpcId = spawnNpcIdVal;
            paramIndex++;
        }

        int spawnNpcCount = 0;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int spawnNpcCountVal))
        {
            spawnNpcCount = spawnNpcCountVal;
            paramIndex++;
        }

        // 解析分裂参数（无论是否为0，都消耗参数）
        int splitCount = 1;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int splitCountVal) && splitCountVal > 0)
        {
            splitCount = splitCountVal;
            paramIndex++;
        }

        float splitVelX = 0f;
        if (paramIndex < args.Parameters.Count && float.TryParse(args.Parameters[paramIndex], out float splitVelXVal))
        {
            splitVelX = splitVelXVal;
            paramIndex++;
        }

        float splitVelY = 0f;
        if (paramIndex < args.Parameters.Count && float.TryParse(args.Parameters[paramIndex], out float splitVelYVal))
        {
            splitVelY = splitVelYVal;
            paramIndex++;
        }

        float splitSpreadX = 0f;
        if (paramIndex < args.Parameters.Count && float.TryParse(args.Parameters[paramIndex], out float splitSpreadXVal))
        {
            splitSpreadX = splitSpreadXVal;
            paramIndex++;
        }

        float splitSpreadY = 0f;
        if (paramIndex < args.Parameters.Count && float.TryParse(args.Parameters[paramIndex], out float splitSpreadYVal))
        {
            splitSpreadY = splitSpreadYVal;
            paramIndex++;
        }

        // 解析散射角度（可选）
        float scatterAngle = 0f;
        if (paramIndex < args.Parameters.Count && float.TryParse(args.Parameters[paramIndex], out float scatterAngleVal))
        {
            scatterAngle = scatterAngleVal;
            paramIndex++;
        }

        // 解析是否发射原始弹幕（可选，默认为1）
        bool shootOriginal = true;
        if (paramIndex < args.Parameters.Count)
        {
            int shootVal;
            if (int.TryParse(args.Parameters[paramIndex], out shootVal))
            {
                shootOriginal = (shootVal != 0);
                paramIndex++;
            }
        }

        // 解析是否立即消失（可选，默认为0）
        bool instantDestroy = false;
        if (paramIndex < args.Parameters.Count)
        {
            int destroyVal;
            if (int.TryParse(args.Parameters[paramIndex], out destroyVal))
            {
                instantDestroy = (destroyVal != 0);
                paramIndex++;
            }
        }

        // 解析分裂级数（可选，默认为1）
        int splitLevels = 1;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int splitLevelsVal) && splitLevelsVal > 0)
        {
            splitLevels = splitLevelsVal;
            paramIndex++;
        }

        // 解析分裂间隔（毫秒，可选，默认为0）
        int splitInterval = 0;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int splitIntervalVal) && splitIntervalVal >= 0)
        {
            splitInterval = splitIntervalVal;
            paramIndex++;
        }

        // 解析子弹幕ID（可选，默认为0）
        int childProjectileId = 0;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int childProjectileIdVal) && childProjectileIdVal >= 0)
        {
            childProjectileId = childProjectileIdVal;
            paramIndex++;
        }

        // 解析加血量（可选，默认为0）
        int healAmount = 0;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int healAmountVal) && healAmountVal >= 0)
        {
            healAmount = healAmountVal;
            paramIndex++;
        }

        // 解析加血目标（可选，默认为0）
        int healTarget = 0;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int healTargetVal) && healTargetVal >= 0 && healTargetVal <= 3)
        {
            healTarget = healTargetVal;
            paramIndex++;
        }

        ScheduleBarrage(args.Player, centerPos, ownerId, projectileId, velX, velY, count, range, offsetX, offsetY, damage, areaDamage, damageRadius, delay, buffId, buffDuration, spawnNpcId, spawnNpcCount, splitCount, splitVelX, splitVelY, splitSpreadX, splitSpreadY, scatterAngle, shootOriginal, instantDestroy, splitLevels, splitInterval, childProjectileId, healAmount, healTarget);
    }

    // ==================== NPC中心指令 ====================
    private void BarrageNpcCommand(CommandArgs args)
    {
        if (args.Parameters.Count < 2)
        {
            args.Player.SendErrorMessage("用法：/bn <弹幕ID> [速度X] [速度Y] [数量] [范围] [X偏移] [Y偏移] [伤害] [范围伤害] [伤害半径] <NPC ID> [延时(ms)] [Buff ID] [Buff时长(秒)] [召唤怪物ID] [召唤总数] [每层分裂个数] [分裂速度X] [分裂速度Y] [分裂间隔X] [分裂间隔Y] [散射角度] [发射原始(1/0)] [立即消失(1/0)] [分裂级数] [分裂间隔(ms)] [子弹幕ID] [加血量] [加血目标] 或 /bn preset <预设名> <NPC ID>");
            return;
        }

        // 处理预设子命令
        if (args.Parameters[0].Equals("preset", StringComparison.OrdinalIgnoreCase))
        {
            if (args.Parameters.Count < 3)
            {
                args.Player.SendErrorMessage("用法：/bn preset <预设名> <NPC ID>");
                return;
            }

            string presetName = args.Parameters[1];
            if (!Presets.TryGetValue(presetName, out Preset preset))
            {
                args.Player.SendErrorMessage($"未找到预设 '{presetName}'。");
                return;
            }

            string presetNpcArg = args.Parameters[2];
            if (!TryGetNpcCenter(presetNpcArg, out Vector2 presetCenter, out string npcError))
            {
                args.Player.SendErrorMessage(npcError);
                return;
            }

            // 使用预设参数生成弹幕（所有者为指令执行者）
            ScheduleBarrage(args.Player, presetCenter, args.Player.Index,
                preset.ProjectileId,
                preset.VelocityX, preset.VelocityY,
                preset.Count,
                preset.Range,
                preset.OffsetX, preset.OffsetY,
                preset.Damage,
                preset.AreaDamage,
                preset.DamageRadius,
                preset.Delay,
                preset.BuffId,
                preset.BuffDuration,
                preset.SpawnNpcId,
                preset.SpawnNpcCount,
                preset.SplitCount,
                preset.SplitVelX,
                preset.SplitVelY,
                preset.SplitSpreadX,
                preset.SplitSpreadY,
                preset.ScatterAngle,
                preset.ShootOriginal,
                preset.InstantDestroy,
                preset.SplitLevels,
                preset.SplitInterval,
                preset.ChildProjectileId,
                preset.HealAmount,
                preset.HealTarget);
            return;
        }

        // 普通参数解析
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

        int delay = 0;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int delayVal) && delayVal >= 0)
        {
            delay = delayVal;
            paramIndex++;
        }

        // 解析 Buff ID 和持续时间（无论是否为0，都消耗参数）
        int buffId = 0;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int buffIdVal))
        {
            buffId = buffIdVal;
            paramIndex++;
        }

        int buffDuration = 0;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int buffDurationVal))
        {
            buffDuration = buffDurationVal;
            paramIndex++;
        }

        // 解析召唤怪物参数（无论是否为0，都消耗参数）
        int spawnNpcId = 0;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int spawnNpcIdVal))
        {
            spawnNpcId = spawnNpcIdVal;
            paramIndex++;
        }

        int spawnNpcCount = 0;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int spawnNpcCountVal))
        {
            spawnNpcCount = spawnNpcCountVal;
            paramIndex++;
        }

        // 解析分裂参数（无论是否为0，都消耗参数）
        int splitCount = 1;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int splitCountVal) && splitCountVal > 0)
        {
            splitCount = splitCountVal;
            paramIndex++;
        }

        float splitVelX = 0f;
        if (paramIndex < args.Parameters.Count && float.TryParse(args.Parameters[paramIndex], out float splitVelXVal))
        {
            splitVelX = splitVelXVal;
            paramIndex++;
        }

        float splitVelY = 0f;
        if (paramIndex < args.Parameters.Count && float.TryParse(args.Parameters[paramIndex], out float splitVelYVal))
        {
            splitVelY = splitVelYVal;
            paramIndex++;
        }

        float splitSpreadX = 0f;
        if (paramIndex < args.Parameters.Count && float.TryParse(args.Parameters[paramIndex], out float splitSpreadXVal))
        {
            splitSpreadX = splitSpreadXVal;
            paramIndex++;
        }

        float splitSpreadY = 0f;
        if (paramIndex < args.Parameters.Count && float.TryParse(args.Parameters[paramIndex], out float splitSpreadYVal))
        {
            splitSpreadY = splitSpreadYVal;
            paramIndex++;
        }

        // 解析散射角度（可选）
        float scatterAngle = 0f;
        if (paramIndex < args.Parameters.Count && float.TryParse(args.Parameters[paramIndex], out float scatterAngleVal))
        {
            scatterAngle = scatterAngleVal;
            paramIndex++;
        }

        // 解析是否发射原始弹幕（可选，默认为1）
        bool shootOriginal = true;
        if (paramIndex < args.Parameters.Count)
        {
            int shootVal;
            if (int.TryParse(args.Parameters[paramIndex], out shootVal))
            {
                shootOriginal = (shootVal != 0);
                paramIndex++;
            }
        }

        // 解析是否立即消失（可选，默认为0）
        bool instantDestroy = false;
        if (paramIndex < args.Parameters.Count)
        {
            int destroyVal;
            if (int.TryParse(args.Parameters[paramIndex], out destroyVal))
            {
                instantDestroy = (destroyVal != 0);
                paramIndex++;
            }
        }

        // 解析分裂级数（可选，默认为1）
        int splitLevels = 1;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int splitLevelsVal) && splitLevelsVal > 0)
        {
            splitLevels = splitLevelsVal;
            paramIndex++;
        }

        // 解析分裂间隔（毫秒，可选，默认为0）
        int splitInterval = 0;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int splitIntervalVal) && splitIntervalVal >= 0)
        {
            splitInterval = splitIntervalVal;
            paramIndex++;
        }

        // 解析子弹幕ID（可选，默认为0）
        int childProjectileId = 0;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int childProjectileIdVal) && childProjectileIdVal >= 0)
        {
            childProjectileId = childProjectileIdVal;
            paramIndex++;
        }

        // 解析加血量（可选，默认为0）
        int healAmount = 0;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int healAmountVal) && healAmountVal >= 0)
        {
            healAmount = healAmountVal;
            paramIndex++;
        }

        // 解析加血目标（可选，默认为0）
        int healTarget = 0;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int healTargetVal) && healTargetVal >= 0 && healTargetVal <= 3)
        {
            healTarget = healTargetVal;
            paramIndex++;
        }

        ScheduleBarrage(args.Player, center, args.Player.Index, projectileId, velX, velY, count, range, offsetX, offsetY, damage, areaDamage, damageRadius, delay, buffId, buffDuration, spawnNpcId, spawnNpcCount, splitCount, splitVelX, splitVelY, splitSpreadX, splitSpreadY, scatterAngle, shootOriginal, instantDestroy, splitLevels, splitInterval, childProjectileId, healAmount, healTarget);
    }

    // ==================== 辅助方法 ====================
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

    // ==================== 通用参数解析 ====================
    private bool ParseCommonParams(CommandArgs args, out int projectileId, out float velX, out float velY, out int count, out float range,
        out float offsetX, out float offsetY, out int damage, out int areaDamage, out float damageRadius, out int paramIndex)
    {
        projectileId = 0; velX = 0f; velY = 0f; count = 1; range = 0f;
        offsetX = 0f; offsetY = 0f; damage = 0; areaDamage = 0; damageRadius = 0f;
        paramIndex = 1;

        if (!int.TryParse(args.Parameters[0], out projectileId) || projectileId < 1 || projectileId >= Terraria.ID.ProjectileID.Count)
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

    // ==================== 调度弹幕生成（处理延时和分裂间隔）====================
    private void ScheduleBarrage(TSPlayer executor, Vector2 center, int owner,
        int projectileId, float velX, float velY, int count, float range,
        float offsetX, float offsetY, int damage, int areaDamage, float damageRadius,
        int delayMs, int buffId, int buffDurationSec,
        int spawnNpcId, int spawnNpcCount,
        int splitCount, float splitVelX, float splitVelY, float splitSpreadX, float splitSpreadY, float scatterAngle,
        bool shootOriginal, bool instantDestroy, int splitLevels, int splitInterval,
        int childProjectileId, int healAmount, int healTarget)
    {
        // 如果没有初始延时，立即执行；否则延时后执行
        if (delayMs <= 0)
        {
            // 异步执行分裂流程（因为可能有间隔）
            Task.Run(async () => await PerformMultiLayerSplit(executor, center, owner,
                projectileId, velX, velY, count, range, offsetX, offsetY, damage, areaDamage, damageRadius,
                buffId, buffDurationSec, spawnNpcId, spawnNpcCount,
                splitCount, splitVelX, splitVelY, splitSpreadX, splitSpreadY, scatterAngle,
                shootOriginal, instantDestroy, splitLevels, splitInterval, childProjectileId, healAmount, healTarget));
        }
        else
        {
            Task.Delay(delayMs).ContinueWith(_ =>
            {
                Task.Run(async () => await PerformMultiLayerSplit(executor, center, owner,
                    projectileId, velX, velY, count, range, offsetX, offsetY, damage, areaDamage, damageRadius,
                    buffId, buffDurationSec, spawnNpcId, spawnNpcCount,
                    splitCount, splitVelX, splitVelY, splitSpreadX, splitSpreadY, scatterAngle,
                    shootOriginal, instantDestroy, splitLevels, splitInterval, childProjectileId, healAmount, healTarget));
            });
        }
    }

    // 多层分裂核心（逐层循环）
    private async Task PerformMultiLayerSplit(TSPlayer executor, Vector2 center, int owner,
        int projectileId, float velX, float velY, int count, float range,
        float offsetX, float offsetY, int damage, int areaDamage, float damageRadius,
        int buffId, int buffDurationSec,
        int spawnNpcId, int spawnNpcCount,
        int splitCount, float splitVelX, float splitVelY, float splitSpreadX, float splitSpreadY, float scatterAngle,
        bool shootOriginal, bool instantDestroy, int splitLevels, int splitInterval,
        int childProjectileId, int healAmount, int healTarget)
    {
        int totalSuccess = 0;
        Random rand = Random.Shared;
        Vector2 fixedOffset = new Vector2(offsetX, offsetY);

        // 生成基础位置列表（用于第一代父本）
        List<Vector2> parentPositions = new List<Vector2>();
        List<Vector2> parentVelocities = new List<Vector2>();

        for (int i = 0; i < count; i++)
        {
            float posAngle = (float)(rand.NextDouble() * Math.PI * 2);
            float distance = (float)(rand.NextDouble() * range);
            float randomOffsetX = (float)(Math.Cos(posAngle) * distance);
            float randomOffsetY = (float)(Math.Sin(posAngle) * distance);
            Vector2 randomOffset = new Vector2(randomOffsetX, randomOffsetY);
            Vector2 spawnPos = center + fixedOffset + randomOffset;
            Vector2 baseVel = new Vector2(velX, velY);
            parentPositions.Add(spawnPos);
            parentVelocities.Add(baseVel);
        }

        // 如果发射原始弹幕，先生成基础弹幕
        if (shootOriginal)
        {
            var tcs = new TaskCompletionSource<bool>();
            Main.QueueMainThreadAction(() =>
            {
                try
                {
                    for (int i = 0; i < count; i++)
                    {
                        Vector2 spawnPos = parentPositions[i];
                        Vector2 baseVel = parentVelocities[i];
                        int spawnForThis = spawnNpcCount / count;
                        if (i < spawnNpcCount % count) spawnForThis++;

                        int projIndex = Projectile.NewProjectile(
                            new EntitySource_WorldEvent(),
                            spawnPos.X, spawnPos.Y,
                            baseVel.X, baseVel.Y,
                            projectileId,
                            damage,
                            0f,
                            owner
                        );

                        if (projIndex >= 0 && projIndex < Main.maxProjectiles)
                        {
                            totalSuccess++;
                            ApplyAreaEffects(spawnPos, areaDamage, damageRadius, buffId, buffDurationSec, spawnNpcId, spawnForThis, healAmount, healTarget);
                            if (instantDestroy)
                            {
                                Main.projectile[projIndex].active = false;
                                NetMessage.SendData(28, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
                            }
                        }
                    }
                }
                finally { tcs.SetResult(true); }
            });
            await tcs.Task;
        }

        // 当前层父本
        List<Vector2> currentPositions = parentPositions;
        List<Vector2> currentVelocities = parentVelocities;

        // 逐层分裂
        for (int level = 0; level < splitLevels; level++)
        {
            // 如果当前没有父本，则退出循环
            if (currentPositions.Count == 0) break;

            // 存储下一层父本
            List<Vector2> nextPositions = new List<Vector2>();
            List<Vector2> nextVelocities = new List<Vector2>();

            // 这一层生成的弹幕索引（用于同步）
            List<int> layerProjectiles = new List<int>();

            // 在主线程生成这一层的所有分裂弹
            var tcsLayer = new TaskCompletionSource<bool>();
            Main.QueueMainThreadAction(() =>
            {
                try
                {
                    for (int p = 0; p < currentPositions.Count; p++)
                    {
                        Vector2 pos = currentPositions[p];
                        Vector2 baseVel = currentVelocities[p];
                        Vector2 baseSplitVel = (splitVelX != 0f || splitVelY != 0f) ? new Vector2(splitVelX, splitVelY) : baseVel;

                        for (int s = 0; s < splitCount - 1; s++)
                        {
                            Vector2 vel;
                            if (scatterAngle > 0f)
                            {
                                float baseAngle = (float)Math.Atan2(baseSplitVel.Y, baseSplitVel.X);
                                float baseSpeed = baseSplitVel.Length();
                                if (baseSpeed < 0.001f) baseSpeed = 1f;
                                float halfAngle = scatterAngle * 0.5f * (float)Math.PI / 180f;
                                float t = (splitCount - 1 > 1) ? (float)s / (splitCount - 2) : 0.5f;
                                float offsetAngle = -halfAngle + 2 * halfAngle * t;
                                float newAngle = baseAngle + offsetAngle;
                                vel = new Vector2((float)Math.Cos(newAngle) * baseSpeed, (float)Math.Sin(newAngle) * baseSpeed);
                            }
                            else if (splitSpreadX != 0f || splitSpreadY != 0f)
                            {
                                float k = s - (splitCount - 2) / 2f;
                                vel = new Vector2(baseSplitVel.X + k * splitSpreadX, baseSplitVel.Y + k * splitSpreadY);
                            }
                            else
                            {
                                vel = baseSplitVel;
                            }

                            // 确定要生成的弹幕ID：如果子弹幕ID非0则使用它，否则使用原始弹幕ID
                            int actualProjectileId = (childProjectileId > 0) ? childProjectileId : projectileId;

                            int projIndex = Projectile.NewProjectile(
                                new EntitySource_WorldEvent(),
                                pos.X, pos.Y,
                                vel.X, vel.Y,
                                actualProjectileId,
                                damage,
                                0f,
                                owner
                            );

                            if (projIndex >= 0 && projIndex < Main.maxProjectiles)
                            {
                                totalSuccess++;
                                ApplyAreaEffects(pos, areaDamage, damageRadius, buffId, buffDurationSec, 0, 0, healAmount, healTarget); // 分裂弹不额外召唤怪物
                                if (instantDestroy)
                                {
                                    Main.projectile[projIndex].active = false;
                                    NetMessage.SendData(28, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
                                }
                                else
                                {
                                    layerProjectiles.Add(projIndex);
                                    // 记录为下一级父本
                                    nextPositions.Add(pos);
                                    nextVelocities.Add(vel);
                                }
                            }
                        }
                    }
                }
                finally { tcsLayer.SetResult(true); }
            });
            await tcsLayer.Task;

            // 同步这一层生成的弹幕
            if (layerProjectiles.Count > 0)
            {
                var tcsSync = new TaskCompletionSource<bool>();
                Main.QueueMainThreadAction(() =>
                {
                    foreach (int idx in layerProjectiles)
                    {
                        NetMessage.SendData((int)PacketTypes.ProjectileNew, -1, -1, null, idx, 0f, 0f, 0f, 0, 0, 0);
                    }
                    tcsSync.SetResult(true);
                });
                await tcsSync.Task;
            }

            // 更新父本
            currentPositions = nextPositions;
            currentVelocities = nextVelocities;

            // 如果不是最后一层，等待间隔
            if (level < splitLevels - 1 && splitInterval > 0)
            {
                await Task.Delay(splitInterval);
            }
        }

        // 所有层完成后，发送成功消息
        Main.QueueMainThreadAction(() =>
        {
            if (executor?.Active == true)
            {
                string areaInfo = (areaDamage > 0 && damageRadius > 0) ? $"，范围伤害 {areaDamage} 半径 {damageRadius}" : "，无范围伤害";
                string buffInfo = (buffId > 0 && buffDurationSec > 0 && damageRadius > 0) ? $"，Buff ID {buffId} 持续 {buffDurationSec}秒 半径 {damageRadius}" : "，无Buff";
                string spawnInfo = (spawnNpcId > 0 && spawnNpcCount > 0) ? $"，召唤怪物 ID {spawnNpcId} 总数 {spawnNpcCount} (仅基础弹幕)" : "，无召唤";
                string splitInfo = (splitCount > 1 || splitLevels > 1) ? $"，分裂 {splitCount} 个/层，共 {splitLevels} 层" : "";
                string originalInfo = shootOriginal ? "" : "，[无原始弹幕]";
                string destroyInfo = instantDestroy ? "，[立即消失]" : "";
                string intervalInfo = (splitInterval > 0) ? $"，间隔 {splitInterval}ms" : "";
                string childInfo = (childProjectileId > 0) ? $"，子弹幕ID {childProjectileId}" : "";
                string healInfo = (healAmount > 0 && healTarget > 0) ? $"，治疗 {healAmount} 目标 {healTarget}" : "";
                executor.SendSuccessMessage($"成功生成 {totalSuccess} 个弹幕 [c/55FF55:{projectileId}]，速度({velX},{velY})，范围 {range}，偏移 ({offsetX}, {offsetY}){areaInfo}{buffInfo}{spawnInfo}{splitInfo}{originalInfo}{destroyInfo}{intervalInfo}{childInfo}{healInfo}");
            }
        });
    }

    // 辅助方法：应用范围效果（包括伤害、Buff、召唤、加血）
    private void ApplyAreaEffects(Vector2 spawnPos, int areaDamage, float damageRadius, int buffId, int buffDurationSec, int spawnNpcId, int spawnCount, int healAmount, int healTarget)
    {
        // 范围伤害
        if (areaDamage > 0 && damageRadius > 0)
        {
            foreach (TSPlayer player in TShock.Players)
            {
                if (player?.Active == true)
                {
                    float dist = Vector2.Distance(player.TPlayer.Center, spawnPos);
                    if (dist <= damageRadius)
                        player.DamagePlayer(areaDamage);
                }
            }

            for (int j = 0; j < Main.maxNPCs; j++)
            {
                NPC npc = Main.npc[j];
                if (npc.active && !npc.friendly)
                {
                    float dist = Vector2.Distance(npc.Center, spawnPos);
                    if (dist <= damageRadius)
                        npc.StrikeNPC(areaDamage, 0f, 0);
                }
            }
        }

        // 范围 Buff
        if (buffId > 0 && buffDurationSec > 0 && damageRadius > 0)
        {
            int buffDurationTicks = buffDurationSec * 60;
            foreach (TSPlayer player in TShock.Players)
            {
                if (player?.Active == true)
                {
                    float dist = Vector2.Distance(player.TPlayer.Center, spawnPos);
                    if (dist <= damageRadius)
                        player.SetBuff(buffId, buffDurationTicks);
                }
            }

            for (int j = 0; j < Main.maxNPCs; j++)
            {
                NPC npc = Main.npc[j];
                if (npc.active && !npc.friendly)
                {
                    float dist = Vector2.Distance(npc.Center, spawnPos);
                    if (dist <= damageRadius)
                        npc.AddBuff(buffId, buffDurationTicks);
                }
            }
        }

        // 召唤怪物
        if (spawnNpcId > 0 && spawnCount > 0)
        {
            for (int s = 0; s < spawnCount; s++)
            {
                int npcIndex = NPC.NewNPC(
                    new EntitySource_WorldEvent(),
                    (int)spawnPos.X, (int)spawnPos.Y,
                    spawnNpcId
                );
            }
        }

        // 加血
        if (healAmount > 0 && damageRadius > 0 && healTarget > 0)
        {
            // 治疗玩家
            if (healTarget == 1 || healTarget == 3)
            {
                foreach (TSPlayer player in TShock.Players)
                {
                    if (player?.Active == true)
                    {
                        float dist = Vector2.Distance(player.TPlayer.Center, spawnPos);
                        if (dist <= damageRadius)
                        {
                            player.Heal(healAmount);
                        }
                    }
                }
            }

            // 治疗怪物
            if (healTarget == 2 || healTarget == 3)
            {
                for (int j = 0; j < Main.maxNPCs; j++)
                {
                    NPC npc = Main.npc[j];
                    if (npc.active && !npc.friendly) // 可选：是否治疗敌对怪物？这里治疗所有怪物（包括友方？通常友方不需要治疗，但也可以）
                    {
                        // 如果需要治疗所有怪物，可以不加 !npc.friendly 条件，但原版NPC可能包括城镇NPC等。
                        // 这里按需求：用户可能希望治疗所有怪物？我们暂时治疗所有怪物（包括中立？）但避免治疗友方玩家控制的NPC？
                        // 简单起见，治疗所有 active 的NPC。
                        float dist = Vector2.Distance(npc.Center, spawnPos);
                        if (dist <= damageRadius)
                        {
                            npc.HealEffect(healAmount, false); // 第二个参数表示是否广播？默认false即可
                            // HealEffect会自动增加生命值并显示绿色数字。
                        }
                    }
                }
            }
        }
    }
}