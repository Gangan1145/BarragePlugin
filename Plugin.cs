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
    public int OriginalLifetime { get; set; } = 0;   // 原始弹幕存在时间（毫秒）
    public int ChildLifetime { get; set; } = 0;      // 子弹幕存在时间（毫秒）
    public int SplitLifetime { get; set; } = 0;      // 分裂弹存在时间（毫秒）

    // 新增分裂模式（环形/阵列）
    public int SplitMode { get; set; } = 0;           // 0=默认（随机偏差/角度散射），1=环形散射，2=直线阵列
    public float RingRadius { get; set; } = 0f;       // 环形半径（像素）
    public float RingStartAngle { get; set; } = 0f;   // 环形起始角度（度）
    public float RingAngleStep { get; set; } = 0f;    // 环形角度步长（度），0则自动计算 360/(splitCount-1)
    public int ArrayCount { get; set; } = 0;          // 直线阵列数量（0则使用 splitCount-1）
    public float ArraySpacingX { get; set; } = 0f;    // 直线阵列X间距
    public float ArraySpacingY { get; set; } = 0f;    // 直线阵列Y间距
    public float ArrayDirX { get; set; } = 1f;        // 阵列方向X
    public float ArrayDirY { get; set; } = 0f;        // 阵列方向Y
}

[ApiVersion(2, 1)]
public class Barrage : TerrariaPlugin
{
    public override string Name => "弹幕释放器";
    public override string Author => "淦";
    public override string Description => "指令：/bp（玩家中心）/bn（NPC中心），支持速度XY、数量、范围、XY偏移、伤害、范围伤害、延时、Buff、召唤怪物、多层分裂、子弹幕（独立属性）、治疗、独立存在时间；预设支持环形/阵列分裂";
    public override Version Version => new(2026, 3, 22, 2);   // 新增环形/阵列分裂模式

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
            HelpText = "用法：/bp <弹幕ID> [速度X] [速度Y] [数量] [范围] [X偏移] [Y偏移] [伤害] [范围伤害] [伤害半径] [玩家名] [延时(ms)] [Buff ID] [Buff时长(秒)] [召唤怪物ID] [召唤总数] [每层分裂个数] [分裂速度X] [分裂速度Y] [分裂间隔X] [分裂间隔Y] [散射角度] [发射原始(1/0)] [立即消失(1/0)] [分裂级数] [分裂间隔(ms)] [子弹幕ID] [子弹幕数量] [子弹幕速度X] [子弹幕速度Y] [子弹幕伤害] [子弹幕散布角度] [加血量] [原始存在时间(ms)] [子弹幕存在时间(ms)] [分裂弹存在时间(ms)]\n" +
                       "注意：所有可选参数必须按顺序填写，不需要的请用0占位。子弹幕由原始弹幕发射，拥有独立属性。加血量>0时治疗范围内的玩家一次。存在时间>0时，对应弹幕在指定毫秒后自动消失。"
        });

        // 注册NPC中心指令
        Commands.ChatCommands.Add(new Command("barrage.use", BarrageNpcCommand, "bn", "barragenpc")
        {
            HelpText = "用法：/bn <弹幕ID> [速度X] [速度Y] [数量] [范围] [X偏移] [Y偏移] [伤害] [范围伤害] [伤害半径] <NPC ID> [延时(ms)] [Buff ID] [Buff时长(秒)] [召唤怪物ID] [召唤总数] [每层分裂个数] [分裂速度X] [分裂速度Y] [分裂间隔X] [分裂间隔Y] [散射角度] [发射原始(1/0)] [立即消失(1/0)] [分裂级数] [分裂间隔(ms)] [子弹幕ID] [子弹幕数量] [子弹幕速度X] [子弹幕速度Y] [子弹幕伤害] [子弹幕散布角度] [加血量] [原始存在时间(ms)] [子弹幕存在时间(ms)] [分裂弹存在时间(ms)]\n" +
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
            args.Player.SendErrorMessage("用法：/bp <弹幕ID> [速度X] [速度Y] [数量] [范围] [X偏移] [Y偏移] [伤害] [范围伤害] [伤害半径] [玩家名] [延时(ms)] [Buff ID] [Buff时长(秒)] [召唤怪物ID] [召唤总数] [每层分裂个数] [分裂速度X] [分裂速度Y] [分裂间隔X] [分裂间隔Y] [散射角度] [发射原始(1/0)] [立即消失(1/0)] [分裂级数] [分裂间隔(ms)] [子弹幕ID] [子弹幕数量] [子弹幕速度X] [子弹幕速度Y] [子弹幕伤害] [子弹幕散布角度] [加血量] [原始存在时间(ms)] [子弹幕存在时间(ms)] [分裂弹存在时间(ms)] 或 /bp preset <预设名> [玩家名]");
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
                preset.OriginalLifetime,
                preset.ChildLifetime,
                preset.SplitLifetime,
                preset.SplitMode,
                preset.RingRadius,
                preset.RingStartAngle,
                preset.RingAngleStep,
                preset.ArrayCount,
                preset.ArraySpacingX,
                preset.ArraySpacingY,
                preset.ArrayDirX,
                preset.ArrayDirY);
            return;
        }

        // 普通参数解析（保持不变，只取原有参数，新模式仅预设支持）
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

        int originalLifetime = 0;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int originalLifetimeVal) && originalLifetimeVal >= 0)
        {
            originalLifetime = originalLifetimeVal;
            paramIndex++;
        }

        int childLifetime = 0;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int childLifetimeVal) && childLifetimeVal >= 0)
        {
            childLifetime = childLifetimeVal;
            paramIndex++;
        }

        int splitLifetime = 0;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int splitLifetimeVal) && splitLifetimeVal >= 0)
        {
            splitLifetime = splitLifetimeVal;
            paramIndex++;
        }

        // 新模式仅预设支持，指令中不使用，因此传入默认值
        ScheduleBarrage(args.Player, centerPos, ownerId, projectileId, velX, velY, count, range, offsetX, offsetY, damage, areaDamage, damageRadius, delay, buffId, buffDuration, spawnNpcId, spawnNpcCount, splitCount, splitVelX, splitVelY, splitSpreadX, splitSpreadY, scatterAngle, shootOriginal, instantDestroy, splitLevels, splitInterval, childId, childCount, childVelX, childVelY, childDamage, childScatterAngle, healAmount, originalLifetime, childLifetime, splitLifetime, 0, 0f, 0f, 0f, 0, 0f, 0f, 1f, 0f);
    }

    // ==================== NPC中心指令 ====================
    private void BarrageNpcCommand(CommandArgs args)
    {
        if (args.Parameters.Count < 2)
        {
            args.Player.SendErrorMessage("用法：/bn <弹幕ID> [速度X] [速度Y] [数量] [范围] [X偏移] [Y偏移] [伤害] [范围伤害] [伤害半径] <NPC ID> [延时(ms)] [Buff ID] [Buff时长(秒)] [召唤怪物ID] [召唤总数] [每层分裂个数] [分裂速度X] [分裂速度Y] [分裂间隔X] [分裂间隔Y] [散射角度] [发射原始(1/0)] [立即消失(1/0)] [分裂级数] [分裂间隔(ms)] [子弹幕ID] [子弹幕数量] [子弹幕速度X] [子弹幕速度Y] [子弹幕伤害] [子弹幕散布角度] [加血量] [原始存在时间(ms)] [子弹幕存在时间(ms)] [分裂弹存在时间(ms)] 或 /bn preset <预设名> <NPC ID>");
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
                preset.OriginalLifetime,
                preset.ChildLifetime,
                preset.SplitLifetime,
                preset.SplitMode,
                preset.RingRadius,
                preset.RingStartAngle,
                preset.RingAngleStep,
                preset.ArrayCount,
                preset.ArraySpacingX,
                preset.ArraySpacingY,
                preset.ArrayDirX,
                preset.ArrayDirY);
            return;
        }

        // 普通参数解析（与玩家指令相同）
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

        int originalLifetime = 0;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int originalLifetimeVal) && originalLifetimeVal >= 0)
        {
            originalLifetime = originalLifetimeVal;
            paramIndex++;
        }

        int childLifetime = 0;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int childLifetimeVal) && childLifetimeVal >= 0)
        {
            childLifetime = childLifetimeVal;
            paramIndex++;
        }

        int splitLifetime = 0;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int splitLifetimeVal) && splitLifetimeVal >= 0)
        {
            splitLifetime = splitLifetimeVal;
            paramIndex++;
        }

        ScheduleBarrage(args.Player, center, args.Player.Index, projectileId, velX, velY, count, range, offsetX, offsetY, damage, areaDamage, damageRadius, delay, buffId, buffDuration, spawnNpcId, spawnNpcCount, splitCount, splitVelX, splitVelY, splitSpreadX, splitSpreadY, scatterAngle, shootOriginal, instantDestroy, splitLevels, splitInterval, childId, childCount, childVelX, childVelY, childDamage, childScatterAngle, healAmount, originalLifetime, childLifetime, splitLifetime, 0, 0f, 0f, 0f, 0, 0f, 0f, 1f, 0f);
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
        int healAmount, int originalLifetime, int childLifetime, int splitLifetime,
        int splitMode, float ringRadius, float ringStartAngle, float ringAngleStep,
        int arrayCount, float arraySpacingX, float arraySpacingY, float arrayDirX, float arrayDirY)
    {
        if (delayMs <= 0)
        {
            Task.Run(async () => await PerformMultiLayerSplit(executor, center, owner,
                projectileId, velX, velY, count, range, offsetX, offsetY, damage, areaDamage, damageRadius,
                buffId, buffDurationSec, spawnNpcId, spawnNpcCount,
                splitCount, splitVelX, splitVelY, splitSpreadX, splitSpreadY, scatterAngle,
                shootOriginal, instantDestroy, splitLevels, splitInterval,
                childId, childCount, childVelX, childVelY, childDamage, childScatterAngle,
                healAmount, originalLifetime, childLifetime, splitLifetime,
                splitMode, ringRadius, ringStartAngle, ringAngleStep,
                arrayCount, arraySpacingX, arraySpacingY, arrayDirX, arrayDirY));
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
                    healAmount, originalLifetime, childLifetime, splitLifetime,
                    splitMode, ringRadius, ringStartAngle, ringAngleStep,
                    arrayCount, arraySpacingX, arraySpacingY, arrayDirX, arrayDirY));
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
        int healAmount, int originalLifetime, int childLifetime, int splitLifetime,
        int splitMode, float ringRadius, float ringStartAngle, float ringAngleStep,
        int arrayCount, float arraySpacingX, float arraySpacingY, float arrayDirX, float arrayDirY)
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

        // 计算治疗中心（所有原始弹幕位置的平均值）
        Vector2 healCenter = Vector2.Zero;
        if (shootOriginal && healAmount > 0 && damageRadius > 0 && parentPositions.Count > 0)
        {
            foreach (var pos in parentPositions)
                healCenter += pos;
            healCenter /= parentPositions.Count;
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
                            else
                            {
                                if (originalLifetime > 0)
                                {
                                    Main.projectile[projIndex].timeLeft = originalLifetime * 60 / 1000;
                                    if (Main.projectile[projIndex].timeLeft < 1) Main.projectile[projIndex].timeLeft = 1;
                                    Main.projectile[projIndex].netUpdate = true;
                                }
                                NetMessage.SendData((int)PacketTypes.ProjectileNew, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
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

                        Vector2 childBaseVel = (childVelX != 0f || childVelY != 0f) ? new Vector2(childVelX, childVelY) : baseVel;
                        int childDamageVal = (childDamage > 0) ? childDamage : damage;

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
                                ApplyAreaEffects(spawnPos, areaDamage, damageRadius, buffId, buffDurationSec, 0, 0);
                                if (instantDestroy)
                                {
                                    Main.projectile[projIndex].active = false;
                                    NetMessage.SendData(28, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
                                }
                                else
                                {
                                    if (childLifetime > 0)
                                    {
                                        Main.projectile[projIndex].timeLeft = childLifetime * 60 / 1000;
                                        if (Main.projectile[projIndex].timeLeft < 1) Main.projectile[projIndex].timeLeft = 1;
                                        Main.projectile[projIndex].netUpdate = true;
                                    }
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

        // 治疗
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
                            float dist = Vector2.Distance(player.TPlayer.Center, healCenter);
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

        // 分裂：逐层处理
        List<Vector2> currentPositions = parentPositions;
        List<Vector2> currentVelocities = parentVelocities;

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
                        // 基准速度：若指定分裂速度则用分裂速度，否则用当前速度
                        Vector2 baseSplitVel = (splitVelX != 0f || splitVelY != 0f) ? new Vector2(splitVelX, splitVelY) : baseVel;

                        // 根据分裂模式生成子弹幕
                        if (splitMode == 1) // 环形散射
                        {
                            int ringCount = splitCount - 1;
                            if (ringCount <= 0) continue;

                            float angleStep = ringAngleStep;
                            if (angleStep == 0) angleStep = 360f / ringCount;

                            for (int s = 0; s < ringCount; s++)
                            {
                                float angle = ringStartAngle + s * angleStep;
                                float rad = angle * MathHelper.Pi / 180f;
                                Vector2 offset = new Vector2((float)Math.Cos(rad), (float)Math.Sin(rad)) * ringRadius;
                                Vector2 spawnPos = pos + offset;

                                // 速度方向：可选向外或固定方向，这里使用基准速度（若需要径向速度，可另行处理）
                                Vector2 velocity = baseSplitVel;

                                // 可增加径向速度：如速度大小与基准速度相同，方向向外
                                // velocity = offset.Normalized() * baseSplitVel.Length();

                                int projIndex = Projectile.NewProjectile(
                                    new EntitySource_WorldEvent(),
                                    spawnPos.X, spawnPos.Y,
                                    velocity.X, velocity.Y,
                                    projectileId,
                                    damage,
                                    0f,
                                    owner
                                );

                                if (projIndex >= 0 && projIndex < Main.maxProjectiles)
                                {
                                    totalSuccess++;
                                    ApplyAreaEffects(spawnPos, areaDamage, damageRadius, buffId, buffDurationSec, 0, 0);
                                    if (instantDestroy)
                                    {
                                        Main.projectile[projIndex].active = false;
                                        NetMessage.SendData(28, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
                                    }
                                    else
                                    {
                                        if (splitLifetime > 0)
                                        {
                                            Main.projectile[projIndex].timeLeft = splitLifetime * 60 / 1000;
                                            if (Main.projectile[projIndex].timeLeft < 1) Main.projectile[projIndex].timeLeft = 1;
                                            Main.projectile[projIndex].netUpdate = true;
                                        }
                                        NetMessage.SendData((int)PacketTypes.ProjectileNew, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
                                        // 记录为下一层父本（位置和速度）
                                        nextPositions.Add(spawnPos);
                                        nextVelocities.Add(velocity);
                                    }
                                }
                            }
                        }
                        else if (splitMode == 2) // 直线阵列
                        {
                            int arrayCnt = (arrayCount > 0) ? arrayCount : splitCount - 1;
                            if (arrayCnt <= 0) continue;

                            Vector2 dir = new Vector2(arrayDirX, arrayDirY);
                            if (dir.Length() < 0.001f) dir = Vector2.UnitX;
                            dir.Normalize();
                            Vector2 perp = new Vector2(-dir.Y, dir.X);

                            for (int s = 0; s < arrayCnt; s++)
                            {
                                float offsetAmt = (s - (arrayCnt - 1) / 2f);
                                Vector2 offset = dir * offsetAmt * arraySpacingX + perp * offsetAmt * arraySpacingY;
                                Vector2 spawnPos = pos + offset;
                                Vector2 velocity = baseSplitVel;

                                int projIndex = Projectile.NewProjectile(
                                    new EntitySource_WorldEvent(),
                                    spawnPos.X, spawnPos.Y,
                                    velocity.X, velocity.Y,
                                    projectileId,
                                    damage,
                                    0f,
                                    owner
                                );

                                if (projIndex >= 0 && projIndex < Main.maxProjectiles)
                                {
                                    totalSuccess++;
                                    ApplyAreaEffects(spawnPos, areaDamage, damageRadius, buffId, buffDurationSec, 0, 0);
                                    if (instantDestroy)
                                    {
                                        Main.projectile[projIndex].active = false;
                                        NetMessage.SendData(28, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
                                    }
                                    else
                                    {
                                        if (splitLifetime > 0)
                                        {
                                            Main.projectile[projIndex].timeLeft = splitLifetime * 60 / 1000;
                                            if (Main.projectile[projIndex].timeLeft < 1) Main.projectile[projIndex].timeLeft = 1;
                                            Main.projectile[projIndex].netUpdate = true;
                                        }
                                        NetMessage.SendData((int)PacketTypes.ProjectileNew, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
                                        nextPositions.Add(spawnPos);
                                        nextVelocities.Add(velocity);
                                    }
                                }
                            }
                        }
                        else // 默认模式（随机偏差/角度散射/均匀间隔）
                        {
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

                                int projIndex = Projectile.NewProjectile(
                                    new EntitySource_WorldEvent(),
                                    pos.X, pos.Y,
                                    vel.X, vel.Y,
                                    projectileId,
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
                                        if (splitLifetime > 0)
                                        {
                                            Main.projectile[projIndex].timeLeft = splitLifetime * 60 / 1000;
                                            if (Main.projectile[projIndex].timeLeft < 1) Main.projectile[projIndex].timeLeft = 1;
                                            Main.projectile[projIndex].netUpdate = true;
                                        }
                                        NetMessage.SendData((int)PacketTypes.ProjectileNew, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
                                        nextPositions.Add(pos);
                                        nextVelocities.Add(vel);
                                    }
                                }
                            }
                        }
                    }
                }
                finally { tcsLayer.SetResult(true); }
            });
            await tcsLayer.Task;

            // 更新下一层父本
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
                if (splitMode == 1) splitInfo += "(环形)";
                else if (splitMode == 2) splitInfo += "(阵列)";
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
                string lifetimeInfo = "";
                if (originalLifetime > 0) lifetimeInfo += $"原始弹幕 {originalLifetime}ms ";
                if (childLifetime > 0) lifetimeInfo += $"子弹幕 {childLifetime}ms ";
                if (splitLifetime > 0) lifetimeInfo += $"分裂弹 {splitLifetime}ms";
                if (!string.IsNullOrEmpty(lifetimeInfo)) lifetimeInfo = $"，{lifetimeInfo}";
                executor.SendSuccessMessage($"成功生成 {totalSuccess} 个弹幕 [c/55FF55:{projectileId}]，速度({velX},{velY})，范围 {range}，偏移 ({offsetX}, {offsetY}){areaInfo}{buffInfo}{spawnInfo}{splitInfo}{originalInfo}{destroyInfo}{intervalInfo}{childInfo}{healInfo}{lifetimeInfo}");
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