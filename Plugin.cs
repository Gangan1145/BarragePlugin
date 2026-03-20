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
    public int SplitCount { get; set; } = 1;
    public float SplitVelX { get; set; } = 0f;
    public float SplitVelY { get; set; } = 0f;
    public float SplitSpreadX { get; set; } = 0f;
    public float SplitSpreadY { get; set; } = 0f;
    public float ScatterAngle { get; set; } = 0f;
    public bool ShootOriginal { get; set; } = true;
    public bool InstantDestroy { get; set; } = false;
    public int SplitLevels { get; set; } = 1;
    public int SplitInterval { get; set; } = 0;
    // 子弹幕独立属性
    public int ChildProjectileId { get; set; } = 0;
    public int ChildCount { get; set; } = 0;
    public float ChildVelX { get; set; } = 0f;
    public float ChildVelY { get; set; } = 0f;
    public int ChildDamage { get; set; } = 0;
    public float ChildScatterAngle { get; set; } = 0f;
    public int HealAmount { get; set; } = 0;
    public float Knockback { get; set; } = 0f;           // 击退力度（标量）
    public float KnockbackVelX { get; set; } = 0f;       // 击退速度X（若不为0则覆盖方向）
    public float KnockbackVelY { get; set; } = 0f;       // 击退速度Y
}

[ApiVersion(2, 1)]
public class Barrage : TerrariaPlugin
{
    public override string Name => "弹幕释放器";
    public override string Author => "淦";
    public override string Description => "指令：/bp（玩家中心）/bn（NPC中心），支持速度XY、数量、范围、XY偏移、伤害、范围伤害、延时、Buff、召唤怪物、多层分裂、子弹幕（独立属性）、治疗、击退（可指定方向）；预设重载";
    public override Version Version => new(2026, 3, 21, 0);   // 新增击退方向控制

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
            HelpText = "用法：/bp <弹幕ID> [速度X] [速度Y] [数量] [范围] [X偏移] [Y偏移] [伤害] [范围伤害] [伤害半径] [玩家名] [延时(ms)] [Buff ID] [Buff时长(秒)] [召唤怪物ID] [召唤总数] [每层分裂个数] [分裂速度X] [分裂速度Y] [分裂间隔X] [分裂间隔Y] [散射角度] [发射原始(1/0)] [立即消失(1/0)] [分裂级数] [分裂间隔(ms)] [子弹幕ID] [子弹幕数量] [子弹幕速度X] [子弹幕速度Y] [子弹幕伤害] [子弹幕散布角度] [加血量] [击退力度] [击退速度X] [击退速度Y]\n" +
                       "注意：所有可选参数必须按顺序填写，不需要的请用0占位。子弹幕由原始弹幕发射，拥有独立属性。加血量>0时治疗范围内的玩家一次。击退力度>0时，若击退速度X/Y均为0则从中心向外击退，否则按指定方向施加击退。"
        });

        // 注册NPC中心指令
        Commands.ChatCommands.Add(new Command("barrage.use", BarrageNpcCommand, "bn", "barragenpc")
        {
            HelpText = "用法：/bn <弹幕ID> [速度X] [速度Y] [数量] [范围] [X偏移] [Y偏移] [伤害] [范围伤害] [伤害半径] <NPC ID> [延时(ms)] [Buff ID] [Buff时长(秒)] [召唤怪物ID] [召唤总数] [每层分裂个数] [分裂速度X] [分裂速度Y] [分裂间隔X] [分裂间隔Y] [散射角度] [发射原始(1/0)] [立即消失(1/0)] [分裂级数] [分裂间隔(ms)] [子弹幕ID] [子弹幕数量] [子弹幕速度X] [子弹幕速度Y] [子弹幕伤害] [子弹幕散布角度] [加血量] [击退力度] [击退速度X] [击退速度Y]\n" +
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
            args.Player.SendErrorMessage("用法：/bp <弹幕ID> [速度X] [速度Y] [数量] [范围] [X偏移] [Y偏移] [伤害] [范围伤害] [伤害半径] [玩家名] [延时(ms)] [Buff ID] [Buff时长(秒)] [召唤怪物ID] [召唤总数] [每层分裂个数] [分裂速度X] [分裂速度Y] [分裂间隔X] [分裂间隔Y] [散射角度] [发射原始(1/0)] [立即消失(1/0)] [分裂级数] [分裂间隔(ms)] [子弹幕ID] [子弹幕数量] [子弹幕速度X] [子弹幕速度Y] [子弹幕伤害] [子弹幕散布角度] [加血量] [击退力度] [击退速度X] [击退速度Y] 或 /bp preset <预设名> [玩家名]");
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

            string targetArg = args.Parameters.Count > 2 ? args.Parameters[2] : "";
            if (!TryGetPlayerCenter(args, targetArg, out Vector2 center, out int owner))
                return;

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
                preset.ChildCount,
                preset.ChildVelX,
                preset.ChildVelY,
                preset.ChildDamage,
                preset.ChildScatterAngle,
                preset.HealAmount,
                preset.Knockback,
                preset.KnockbackVelX,
                preset.KnockbackVelY);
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

        float scatterAngle = 0f;
        if (paramIndex < args.Parameters.Count && float.TryParse(args.Parameters[paramIndex], out float scatterAngleVal))
        {
            scatterAngle = scatterAngleVal;
            paramIndex++;
        }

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

        int splitLevels = 1;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int splitLevelsVal) && splitLevelsVal > 0)
        {
            splitLevels = splitLevelsVal;
            paramIndex++;
        }

        int splitInterval = 0;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int splitIntervalVal) && splitIntervalVal >= 0)
        {
            splitInterval = splitIntervalVal;
            paramIndex++;
        }

        // 子弹幕参数
        int childId = 0;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int childIdVal))
        {
            childId = childIdVal;
            paramIndex++;
        }

        int childCount = 0;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int childCountVal) && childCountVal > 0)
        {
            childCount = childCountVal;
            paramIndex++;
        }

        float childVelX = 0f;
        if (paramIndex < args.Parameters.Count && float.TryParse(args.Parameters[paramIndex], out float childVelXVal))
        {
            childVelX = childVelXVal;
            paramIndex++;
        }

        float childVelY = 0f;
        if (paramIndex < args.Parameters.Count && float.TryParse(args.Parameters[paramIndex], out float childVelYVal))
        {
            childVelY = childVelYVal;
            paramIndex++;
        }

        int childDamage = 0;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int childDamageVal) && childDamageVal >= 0)
        {
            childDamage = childDamageVal;
            paramIndex++;
        }

        float childScatterAngle = 0f;
        if (paramIndex < args.Parameters.Count && float.TryParse(args.Parameters[paramIndex], out float childScatterAngleVal))
        {
            childScatterAngle = childScatterAngleVal;
            paramIndex++;
        }

        int healAmount = 0;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int healAmountVal) && healAmountVal >= 0)
        {
            healAmount = healAmountVal;
            paramIndex++;
        }

        float knockback = 0f;
        if (paramIndex < args.Parameters.Count && float.TryParse(args.Parameters[paramIndex], out float knockbackVal) && knockbackVal >= 0)
        {
            knockback = knockbackVal;
            paramIndex++;
        }

        float knockbackVelX = 0f;
        if (paramIndex < args.Parameters.Count && float.TryParse(args.Parameters[paramIndex], out float knockbackVelXVal))
        {
            knockbackVelX = knockbackVelXVal;
            paramIndex++;
        }

        float knockbackVelY = 0f;
        if (paramIndex < args.Parameters.Count && float.TryParse(args.Parameters[paramIndex], out float knockbackVelYVal))
        {
            knockbackVelY = knockbackVelYVal;
            paramIndex++;
        }

        ScheduleBarrage(args.Player, centerPos, ownerId, projectileId, velX, velY, count, range, offsetX, offsetY, damage, areaDamage, damageRadius, delay, buffId, buffDuration, spawnNpcId, spawnNpcCount, splitCount, splitVelX, splitVelY, splitSpreadX, splitSpreadY, scatterAngle, shootOriginal, instantDestroy, splitLevels, splitInterval, childId, childCount, childVelX, childVelY, childDamage, childScatterAngle, healAmount, knockback, knockbackVelX, knockbackVelY);
    }

    // ==================== NPC中心指令 ====================
    private void BarrageNpcCommand(CommandArgs args)
    {
        if (args.Parameters.Count < 2)
        {
            args.Player.SendErrorMessage("用法：/bn <弹幕ID> [速度X] [速度Y] [数量] [范围] [X偏移] [Y偏移] [伤害] [范围伤害] [伤害半径] <NPC ID> [延时(ms)] [Buff ID] [Buff时长(秒)] [召唤怪物ID] [召唤总数] [每层分裂个数] [分裂速度X] [分裂速度Y] [分裂间隔X] [分裂间隔Y] [散射角度] [发射原始(1/0)] [立即消失(1/0)] [分裂级数] [分裂间隔(ms)] [子弹幕ID] [子弹幕数量] [子弹幕速度X] [子弹幕速度Y] [子弹幕伤害] [子弹幕散布角度] [加血量] [击退力度] [击退速度X] [击退速度Y] 或 /bn preset <预设名> <NPC ID>");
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
                preset.ChildCount,
                preset.ChildVelX,
                preset.ChildVelY,
                preset.ChildDamage,
                preset.ChildScatterAngle,
                preset.HealAmount,
                preset.Knockback,
                preset.KnockbackVelX,
                preset.KnockbackVelY);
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

        float scatterAngle = 0f;
        if (paramIndex < args.Parameters.Count && float.TryParse(args.Parameters[paramIndex], out float scatterAngleVal))
        {
            scatterAngle = scatterAngleVal;
            paramIndex++;
        }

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

        int splitLevels = 1;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int splitLevelsVal) && splitLevelsVal > 0)
        {
            splitLevels = splitLevelsVal;
            paramIndex++;
        }

        int splitInterval = 0;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int splitIntervalVal) && splitIntervalVal >= 0)
        {
            splitInterval = splitIntervalVal;
            paramIndex++;
        }

        // 子弹幕参数
        int childId = 0;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int childIdVal))
        {
            childId = childIdVal;
            paramIndex++;
        }

        int childCount = 0;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int childCountVal) && childCountVal > 0)
        {
            childCount = childCountVal;
            paramIndex++;
        }

        float childVelX = 0f;
        if (paramIndex < args.Parameters.Count && float.TryParse(args.Parameters[paramIndex], out float childVelXVal))
        {
            childVelX = childVelXVal;
            paramIndex++;
        }

        float childVelY = 0f;
        if (paramIndex < args.Parameters.Count && float.TryParse(args.Parameters[paramIndex], out float childVelYVal))
        {
            childVelY = childVelYVal;
            paramIndex++;
        }

        int childDamage = 0;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int childDamageVal) && childDamageVal >= 0)
        {
            childDamage = childDamageVal;
            paramIndex++;
        }

        float childScatterAngle = 0f;
        if (paramIndex < args.Parameters.Count && float.TryParse(args.Parameters[paramIndex], out float childScatterAngleVal))
        {
            childScatterAngle = childScatterAngleVal;
            paramIndex++;
        }

        int healAmount = 0;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int healAmountVal) && healAmountVal >= 0)
        {
            healAmount = healAmountVal;
            paramIndex++;
        }

        float knockback = 0f;
        if (paramIndex < args.Parameters.Count && float.TryParse(args.Parameters[paramIndex], out float knockbackVal) && knockbackVal >= 0)
        {
            knockback = knockbackVal;
            paramIndex++;
        }

        float knockbackVelX = 0f;
        if (paramIndex < args.Parameters.Count && float.TryParse(args.Parameters[paramIndex], out float knockbackVelXVal))
        {
            knockbackVelX = knockbackVelXVal;
            paramIndex++;
        }

        float knockbackVelY = 0f;
        if (paramIndex < args.Parameters.Count && float.TryParse(args.Parameters[paramIndex], out float knockbackVelYVal))
        {
            knockbackVelY = knockbackVelYVal;
            paramIndex++;
        }

        ScheduleBarrage(args.Player, center, args.Player.Index, projectileId, velX, velY, count, range, offsetX, offsetY, damage, areaDamage, damageRadius, delay, buffId, buffDuration, spawnNpcId, spawnNpcCount, splitCount, splitVelX, splitVelY, splitSpreadX, splitSpreadY, scatterAngle, shootOriginal, instantDestroy, splitLevels, splitInterval, childId, childCount, childVelX, childVelY, childDamage, childScatterAngle, healAmount, knockback, knockbackVelX, knockbackVelY);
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

    // ==================== 调度弹幕生成 ====================
    private void ScheduleBarrage(TSPlayer executor, Vector2 center, int owner,
        int projectileId, float velX, float velY, int count, float range,
        float offsetX, float offsetY, int damage, int areaDamage, float damageRadius,
        int delayMs, int buffId, int buffDurationSec,
        int spawnNpcId, int spawnNpcCount,
        int splitCount, float splitVelX, float splitVelY, float splitSpreadX, float splitSpreadY, float scatterAngle,
        bool shootOriginal, bool instantDestroy, int splitLevels, int splitInterval,
        int childId, int childCount, float childVelX, float childVelY, int childDamage, float childScatterAngle,
        int healAmount, float knockback, float knockbackVelX, float knockbackVelY)
    {
        if (delayMs <= 0)
        {
            Task.Run(async () => await PerformMultiLayerSplit(executor, center, owner,
                projectileId, velX, velY, count, range, offsetX, offsetY, damage, areaDamage, damageRadius,
                buffId, buffDurationSec, spawnNpcId, spawnNpcCount,
                splitCount, splitVelX, splitVelY, splitSpreadX, splitSpreadY, scatterAngle,
                shootOriginal, instantDestroy, splitLevels, splitInterval,
                childId, childCount, childVelX, childVelY, childDamage, childScatterAngle,
                healAmount, knockback, knockbackVelX, knockbackVelY));
        }
        else
        {
            Task.Delay(delayMs).ContinueWith(_ =>
            {
                Task.Run(async () => await PerformMultiLayerSplit(executor, center, owner,
                    projectileId, velX, velY, count, range, offsetX, offsetY, damage, areaDamage, damageRadius,
                    buffId, buffDurationSec, spawnNpcId, spawnNpcCount,
                    splitCount, splitVelX, splitVelY, splitSpreadX, splitSpreadY, scatterAngle,
                    shootOriginal, instantDestroy, splitLevels, splitInterval,
                    childId, childCount, childVelX, childVelY, childDamage, childScatterAngle,
                    healAmount, knockback, knockbackVelX, knockbackVelY));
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
        int childId, int childCount, float childVelX, float childVelY, int childDamage, float childScatterAngle,
        int healAmount, float knockback, float knockbackVelX, float knockbackVelY)
    {
        int totalSuccess = 0;
        Random rand = Random.Shared;
        Vector2 fixedOffset = new Vector2(offsetX, offsetY);

        // 生成基础位置列表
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

        // 计算治疗和击退中心（所有原始弹幕位置的平均值）
        Vector2 effectCenter = Vector2.Zero;
        if (shootOriginal && (healAmount > 0 || knockback > 0) && damageRadius > 0 && parentPositions.Count > 0)
        {
            foreach (var pos in parentPositions)
                effectCenter += pos;
            effectCenter /= parentPositions.Count;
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
                            ApplyAreaEffects(spawnPos, areaDamage, damageRadius, buffId, buffDurationSec, spawnNpcId, spawnForThis);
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

        // 生成子弹幕（由原始弹幕发射）
        if (childCount > 0 && parentPositions.Count > 0)
        {
            var tcsChild = new TaskCompletionSource<bool>();
            Main.QueueMainThreadAction(() =>
            {
                try
                {
                    for (int i = 0; i < parentPositions.Count; i++)
                    {
                        Vector2 spawnPos = parentPositions[i];
                        Vector2 baseVel = parentVelocities[i];

                        // 子弹幕基准速度：如果未指定则使用原始速度
                        Vector2 childBaseVel = (childVelX != 0f || childVelY != 0f) ? new Vector2(childVelX, childVelY) : baseVel;

                        // 子弹幕伤害：如果未指定则继承原始伤害
                        int childDamageVal = (childDamage > 0) ? childDamage : damage;

                        // 子弹幕散布
                        for (int c = 0; c < childCount; c++)
                        {
                            Vector2 vel;
                            if (childScatterAngle > 0f)
                            {
                                float baseAngle = (float)Math.Atan2(childBaseVel.Y, childBaseVel.X);
                                float baseSpeed = childBaseVel.Length();
                                if (baseSpeed < 0.001f) baseSpeed = 1f;
                                float halfAngle = childScatterAngle * 0.5f * (float)Math.PI / 180f;
                                float t = (childCount > 1) ? (float)c / (childCount - 1) : 0.5f;
                                float offsetAngle = -halfAngle + 2 * halfAngle * t;
                                float newAngle = baseAngle + offsetAngle;
                                vel = new Vector2((float)Math.Cos(newAngle) * baseSpeed, (float)Math.Sin(newAngle) * baseSpeed);
                            }
                            else
                            {
                                vel = childBaseVel;
                            }

                            int actualChildId = (childId > 0) ? childId : projectileId;
                            int projIndex = Projectile.NewProjectile(
                                new EntitySource_WorldEvent(),
                                spawnPos.X, spawnPos.Y,
                                vel.X, vel.Y,
                                actualChildId,
                                childDamageVal,
                                0f,
                                owner
                            );

                            if (projIndex >= 0 && projIndex < Main.maxProjectiles)
                            {
                                totalSuccess++;
                                // 子弹幕也触发范围效果（但可能不需要重复召唤怪物）
                                ApplyAreaEffects(spawnPos, areaDamage, damageRadius, buffId, buffDurationSec, 0, 0);
                                if (instantDestroy)
                                {
                                    Main.projectile[projIndex].active = false;
                                    NetMessage.SendData(28, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
                                }
                                else
                                {
                                    // 子弹幕不需要记录为下一级父本
                                    NetMessage.SendData((int)PacketTypes.ProjectileNew, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
                                }
                            }
                        }
                    }
                }
                finally { tcsChild.SetResult(true); }
            });
            await tcsChild.Task;
        }

        // 在生成原始弹幕后，执行一次治疗（如果启用）
        if (healAmount > 0 && damageRadius > 0 && parentPositions.Count > 0)
        {
            var tcsHeal = new TaskCompletionSource<bool>();
            Main.QueueMainThreadAction(() =>
            {
                try
                {
                    foreach (TSPlayer player in TShock.Players)
                    {
                        if (player?.Active == true)
                        {
                            float dist = Vector2.Distance(player.TPlayer.Center, effectCenter);
                            if (dist <= damageRadius)
                            {
                                player.Heal(healAmount);
                            }
                        }
                    }
                }
                finally { tcsHeal.SetResult(true); }
            });
            await tcsHeal.Task;
        }

        // 在生成原始弹幕后，执行一次击退（如果启用）
        if (knockback > 0 && damageRadius > 0 && parentPositions.Count > 0)
        {
            var tcsKnockback = new TaskCompletionSource<bool>();
            Main.QueueMainThreadAction(() =>
            {
                try
                {
                    Vector2 knockbackVelocity = Vector2.Zero;
                    if (knockbackVelX != 0f || knockbackVelY != 0f)
                    {
                        // 使用指定方向
                        knockbackVelocity = new Vector2(knockbackVelX, knockbackVelY);
                    }

                    // 对玩家击退
                    foreach (TSPlayer player in TShock.Players)
                    {
                        if (player?.Active == true)
                        {
                            float dist = Vector2.Distance(player.TPlayer.Center, effectCenter);
                            if (dist <= damageRadius)
                            {
                                Vector2 direction;
                                if (knockbackVelocity == Vector2.Zero)
                                {
                                    direction = player.TPlayer.Center - effectCenter;
                                    if (direction.Length() > 0.001f)
                                        direction.Normalize();
                                    else
                                        direction = new Vector2(1, 0);
                                }
                                else
                                {
                                    direction = knockbackVelocity;
                                    direction.Normalize();
                                }
                                player.TPlayer.velocity += direction * knockback;
                                NetMessage.SendData((int)PacketTypes.PlayerUpdate, -1, -1, null, player.Index, 0f, 0f, 0f, 0, 0, 0);
                            }
                        }
                    }

                    // 对怪物击退
                    for (int j = 0; j < Main.maxNPCs; j++)
                    {
                        NPC npc = Main.npc[j];
                        if (npc.active && !npc.friendly)
                        {
                            float dist = Vector2.Distance(npc.Center, effectCenter);
                            if (dist <= damageRadius)
                            {
                                Vector2 direction;
                                if (knockbackVelocity == Vector2.Zero)
                                {
                                    direction = npc.Center - effectCenter;
                                    if (direction.Length() > 0.001f)
                                        direction.Normalize();
                                    else
                                        direction = new Vector2(1, 0);
                                }
                                else
                                {
                                    direction = knockbackVelocity;
                                    direction.Normalize();
                                }
                                npc.velocity += direction * knockback;
                                NetMessage.SendData((int)PacketTypes.NpcUpdate, -1, -1, null, j, 0f, 0f, 0f, 0, 0, 0);
                            }
                        }
                    }
                }
                finally { tcsKnockback.SetResult(true); }
            });
            await tcsKnockback.Task;
        }

        // 当前层父本（用于分裂）
        List<Vector2> currentPositions = parentPositions;
        List<Vector2> currentVelocities = parentVelocities;

        // 逐层分裂
        for (int level = 0; level < splitLevels; level++)
        {
            if (currentPositions.Count == 0) break;

            List<Vector2> nextPositions = new List<Vector2>();
            List<Vector2> nextVelocities = new List<Vector2>();
            List<int> layerProjectiles = new List<int>();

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

                            int actualProjectileId = projectileId; // 分裂弹使用原始ID（不覆盖）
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
                                ApplyAreaEffects(pos, areaDamage, damageRadius, buffId, buffDurationSec, 0, 0);
                                if (instantDestroy)
                                {
                                    Main.projectile[projIndex].active = false;
                                    NetMessage.SendData(28, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
                                }
                                else
                                {
                                    layerProjectiles.Add(projIndex);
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

            if (layerProjectiles.Count > 0)
            {
                var tcsSync = new TaskCompletionSource<bool>();
                Main.QueueMainThreadAction(() =>
                {
                    foreach (int idx in layerProjectiles)
                        NetMessage.SendData((int)PacketTypes.ProjectileNew, -1, -1, null, idx, 0f, 0f, 0f, 0, 0, 0);
                    tcsSync.SetResult(true);
                });
                await tcsSync.Task;
            }

            currentPositions = nextPositions;
            currentVelocities = nextVelocities;

            if (level < splitLevels - 1 && splitInterval > 0)
                await Task.Delay(splitInterval);
        }

        // 发送成功消息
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
                string childInfo = (childCount > 0) ? $"，子弹幕 {childCount} 个" : "";
                if (childCount > 0)
                {
                    if (childId > 0) childInfo += $"(ID {childId})";
                    if (childVelX != 0f || childVelY != 0f) childInfo += $"(速度 {childVelX},{childVelY})";
                    if (childDamage > 0) childInfo += $"(伤害 {childDamage})";
                    if (childScatterAngle > 0f) childInfo += $"(散射 {childScatterAngle}°)";
                }
                string healInfo = (healAmount > 0) ? $"，治疗玩家 {healAmount} 点生命" : "";
                string knockbackInfo = (knockback > 0) ? $"，击退力度 {knockback}" : "";
                if (knockback > 0 && (knockbackVelX != 0f || knockbackVelY != 0f))
                    knockbackInfo += $"(方向 {knockbackVelX},{knockbackVelY})";
                executor.SendSuccessMessage($"成功生成 {totalSuccess} 个弹幕 [c/55FF55:{projectileId}]，速度({velX},{velY})，范围 {range}，偏移 ({offsetX}, {offsetY}){areaInfo}{buffInfo}{spawnInfo}{splitInfo}{originalInfo}{destroyInfo}{intervalInfo}{childInfo}{healInfo}{knockbackInfo}");
            }
        });
    }

    // 辅助方法：应用范围效果（伤害、Buff、召唤）
    private void ApplyAreaEffects(Vector2 spawnPos, int areaDamage, float damageRadius, int buffId, int buffDurationSec, int spawnNpcId, int spawnCount)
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
    }
}