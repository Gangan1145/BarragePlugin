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
    public bool ShootOriginal { get; set; } = true;
    public bool InstantDestroy { get; set; } = false;
    public int SplitLevels { get; set; } = 1;
    public int SplitInterval { get; set; } = 0;
    // 传统分裂参数
    public int SplitCount { get; set; } = 1;
    public float SplitVelX { get; set; } = 0f;
    public float SplitVelY { get; set; } = 0f;
    public float SplitSpreadX { get; set; } = 0f;
    public float SplitSpreadY { get; set; } = 0f;
    public float ScatterAngle { get; set; } = 0f;
    // 子弹幕独立属性
    public int ChildProjectileId { get; set; } = 0;
    public int ChildCount { get; set; } = 0;
    public float ChildVelX { get; set; } = 0f;
    public float ChildVelY { get; set; } = 0f;
    public int ChildDamage { get; set; } = 0;
    public float ChildScatterAngle { get; set; } = 0f;
    public int HealAmount { get; set; } = 0;
    public int OriginalLifetime { get; set; } = 0;
    public int ChildLifetime { get; set; } = 0;
    public int SplitLifetime { get; set; } = 0;

    // ==================== 差度位参数（环形散射）====================
    public bool UseRing { get; set; } = false;
    public float RingStartAngle { get; set; } = 0f;
    public int RingCount { get; set; } = 0;
    public float RingAngleStep { get; set; } = 0f;
    public float RingRadius { get; set; } = 0f;
    public bool RingInner { get; set; } = false;

    // ==================== 差度射参数（环形内再散射）====================
    public bool UseInnerRing { get; set; } = false;
    public int InnerRingCount { get; set; } = 0;
    public float InnerRingAngleStep { get; set; } = 0f;
    public float InnerRingRadius { get; set; } = 0f;

    // ==================== 差位参数（直线阵列）====================
    public bool UseArray { get; set; } = false;
    public int ArrayCount { get; set; } = 0;
    public float ArraySpacingX { get; set; } = 0f;
    public float ArraySpacingY { get; set; } = 0f;
    public float ArrayDirX { get; set; } = 1f;
    public float ArrayDirY { get; set; } = 0f;
}

[ApiVersion(2, 1)]
public class Barrage : TerrariaPlugin
{
    public override string Name => "弹幕释放器";
    public override string Author => "淦";
    public override string Description => "指令：/bp（玩家中心）/bn（NPC中心），支持速度XY、数量、范围、XY偏移、伤害、范围伤害、延时、Buff、召唤怪物、子弹幕（独立属性）、治疗、独立存在时间；预设支持传统/环形/阵列分裂";
    public override Version Version => new(2026, 3, 23, 0);   // 新增预设列表功能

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
                       "或 /bp preset <预设名> [玩家名]\n" +
                       "或 /bp preset list"
        });

        // 注册NPC中心指令
        Commands.ChatCommands.Add(new Command("barrage.use", BarrageNpcCommand, "bn", "barragenpc")
        {
            HelpText = "用法：/bn <弹幕ID> [速度X] [速度Y] [数量] [范围] [X偏移] [Y偏移] [伤害] [范围伤害] [伤害半径] <NPC ID> [延时(ms)] [Buff ID] [Buff时长(秒)] [召唤怪物ID] [召唤总数] [每层分裂个数] [分裂速度X] [分裂速度Y] [分裂间隔X] [分裂间隔Y] [散射角度] [发射原始(1/0)] [立即消失(1/0)] [分裂级数] [分裂间隔(ms)] [子弹幕ID] [子弹幕数量] [子弹幕速度X] [子弹幕速度Y] [子弹幕伤害] [子弹幕散布角度] [加血量] [原始存在时间(ms)] [子弹幕存在时间(ms)] [分裂弹存在时间(ms)]\n" +
                       "或 /bn preset <预设名> <NPC ID>\n" +
                       "或 /bn preset list"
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
            args.Player.SendErrorMessage("用法：/bp <弹幕ID> [速度X] [速度Y] [数量] [范围] [X偏移] [Y偏移] [伤害] [范围伤害] [伤害半径] [玩家名] [延时(ms)] [Buff ID] [Buff时长(秒)] [召唤怪物ID] [召唤总数] [每层分裂个数] [分裂速度X] [分裂速度Y] [分裂间隔X] [分裂间隔Y] [散射角度] [发射原始(1/0)] [立即消失(1/0)] [分裂级数] [分裂间隔(ms)] [子弹幕ID] [子弹幕数量] [子弹幕速度X] [子弹幕速度Y] [子弹幕伤害] [子弹幕散布角度] [加血量] [原始存在时间(ms)] [子弹幕存在时间(ms)] [分裂弹存在时间(ms)] 或 /bp preset <预设名> [玩家名] 或 /bp preset list");
            return;
        }

        // 处理预设子命令
        if (args.Parameters[0].Equals("preset", StringComparison.OrdinalIgnoreCase))
        {
            if (args.Parameters.Count < 2)
            {
                args.Player.SendErrorMessage("用法：/bp preset <预设名> [玩家名] 或 /bp preset list");
                return;
            }

            // 处理列表命令
            if (args.Parameters[1].Equals("list", StringComparison.OrdinalIgnoreCase))
            {
                ShowPresetList(args.Player);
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

            ScheduleBarrageWithPreset(args.Player, center, owner, preset);
            return;
        }

        // 普通参数解析（构建临时 Preset）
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

        Preset simplePreset = new Preset
        {
            ProjectileId = projectileId,
            VelocityX = velX,
            VelocityY = velY,
            Count = count,
            Range = range,
            OffsetX = offsetX,
            OffsetY = offsetY,
            Damage = damage,
            AreaDamage = areaDamage,
            DamageRadius = damageRadius,
            Delay = delay,
            BuffId = buffId,
            BuffDuration = buffDuration,
            SpawnNpcId = spawnNpcId,
            SpawnNpcCount = spawnNpcCount,
            ShootOriginal = shootOriginal,
            InstantDestroy = instantDestroy,
            SplitLevels = splitLevels,
            SplitInterval = splitInterval,
            SplitCount = splitCount,
            SplitVelX = splitVelX,
            SplitVelY = splitVelY,
            SplitSpreadX = splitSpreadX,
            SplitSpreadY = splitSpreadY,
            ScatterAngle = scatterAngle,
            ChildProjectileId = childId,
            ChildCount = childCount,
            ChildVelX = childVelX,
            ChildVelY = childVelY,
            ChildDamage = childDamage,
            ChildScatterAngle = childScatterAngle,
            HealAmount = healAmount,
            OriginalLifetime = originalLifetime,
            ChildLifetime = childLifetime,
            SplitLifetime = splitLifetime,
            UseRing = false,
            UseArray = false,
        };
        ScheduleBarrageWithPreset(args.Player, centerPos, ownerId, simplePreset);
    }

    // ==================== NPC中心指令 ====================
    private void BarrageNpcCommand(CommandArgs args)
    {
        if (args.Parameters.Count < 2)
        {
            args.Player.SendErrorMessage("用法：/bn <弹幕ID> [速度X] [速度Y] [数量] [范围] [X偏移] [Y偏移] [伤害] [范围伤害] [伤害半径] <NPC ID> [延时(ms)] [Buff ID] [Buff时长(秒)] [召唤怪物ID] [召唤总数] [每层分裂个数] [分裂速度X] [分裂速度Y] [分裂间隔X] [分裂间隔Y] [散射角度] [发射原始(1/0)] [立即消失(1/0)] [分裂级数] [分裂间隔(ms)] [子弹幕ID] [子弹幕数量] [子弹幕速度X] [子弹幕速度Y] [子弹幕伤害] [子弹幕散布角度] [加血量] [原始存在时间(ms)] [子弹幕存在时间(ms)] [分裂弹存在时间(ms)] 或 /bn preset <预设名> <NPC ID> 或 /bn preset list");
            return;
        }

        // 处理预设子命令
        if (args.Parameters[0].Equals("preset", StringComparison.OrdinalIgnoreCase))
        {
            if (args.Parameters.Count < 2)
            {
                args.Player.SendErrorMessage("用法：/bn preset <预设名> <NPC ID> 或 /bn preset list");
                return;
            }

            // 处理列表命令
            if (args.Parameters[1].Equals("list", StringComparison.OrdinalIgnoreCase))
            {
                ShowPresetList(args.Player);
                return;
            }

            string presetName = args.Parameters[1];
            if (!Presets.TryGetValue(presetName, out Preset preset))
            {
                args.Player.SendErrorMessage($"未找到预设 '{presetName}'。");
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

            ScheduleBarrageWithPreset(args.Player, presetCenter, args.Player.Index, preset);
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

        Preset simplePreset = new Preset
        {
            ProjectileId = projectileId,
            VelocityX = velX,
            VelocityY = velY,
            Count = count,
            Range = range,
            OffsetX = offsetX,
            OffsetY = offsetY,
            Damage = damage,
            AreaDamage = areaDamage,
            DamageRadius = damageRadius,
            Delay = delay,
            BuffId = buffId,
            BuffDuration = buffDuration,
            SpawnNpcId = spawnNpcId,
            SpawnNpcCount = spawnNpcCount,
            ShootOriginal = shootOriginal,
            InstantDestroy = instantDestroy,
            SplitLevels = splitLevels,
            SplitInterval = splitInterval,
            SplitCount = splitCount,
            SplitVelX = splitVelX,
            SplitVelY = splitVelY,
            SplitSpreadX = splitSpreadX,
            SplitSpreadY = splitSpreadY,
            ScatterAngle = scatterAngle,
            ChildProjectileId = childId,
            ChildCount = childCount,
            ChildVelX = childVelX,
            ChildVelY = childVelY,
            ChildDamage = childDamage,
            ChildScatterAngle = childScatterAngle,
            HealAmount = healAmount,
            OriginalLifetime = originalLifetime,
            ChildLifetime = childLifetime,
            SplitLifetime = splitLifetime,
            UseRing = false,
            UseArray = false,
        };
        ScheduleBarrageWithPreset(args.Player, center, args.Player.Index, simplePreset);
    }

    // ==================== 辅助方法 ====================
    private void ShowPresetList(TSPlayer player)
    {
        if (Presets.Count == 0)
        {
            player.SendInfoMessage("[弹幕插件] 当前没有可用的预设。");
            return;
        }

        var presetNames = Presets.Keys.ToList();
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

    // ==================== 核心调度方法（使用预设） ====================
    private void ScheduleBarrageWithPreset(TSPlayer executor, Vector2 center, int owner, Preset preset)
    {
        if (preset.Delay <= 0)
        {
            Task.Run(async () => await PerformSplitRecursive(executor, center, owner, preset, 0));
        }
        else
        {
            Task.Delay(preset.Delay).ContinueWith(_ =>
            {
                Task.Run(async () => await PerformSplitRecursive(executor, center, owner, preset, 0));
            });
        }
    }

    // 递归分裂核心（支持传统模式、环形、阵列）
    private async Task PerformSplitRecursive(TSPlayer executor, Vector2 center, int owner, Preset preset, int level)
    {
        if (level >= preset.SplitLevels) return;

        Random rand = Random.Shared;
        Vector2 fixedOffset = new Vector2(preset.OffsetX, preset.OffsetY);
        Vector2 baseVel = new Vector2(preset.VelocityX, preset.VelocityY);

        // 生成基础位置（如果有多个原始弹幕，使用 Range 随机偏移）
        List<Vector2> spawnPositions = new List<Vector2>();
        for (int i = 0; i < preset.Count; i++)
        {
            float posAngle = (float)(rand.NextDouble() * Math.PI * 2);
            float distance = (float)(rand.NextDouble() * preset.Range);
            float randomOffsetX = (float)(Math.Cos(posAngle) * distance);
            float randomOffsetY = (float)(Math.Sin(posAngle) * distance);
            Vector2 randomOffset = new Vector2(randomOffsetX, randomOffsetY);
            Vector2 spawnPos = center + fixedOffset + randomOffset;
            spawnPositions.Add(spawnPos);
        }

        // 治疗（仅在原始弹幕生成时执行一次）
        if (level == 0 && preset.HealAmount > 0 && preset.DamageRadius > 0)
        {
            Vector2 healCenter = Vector2.Zero;
            foreach (var pos in spawnPositions) healCenter += pos;
            healCenter /= spawnPositions.Count;
            var tcsHeal = new TaskCompletionSource<bool>();
            Main.QueueMainThreadAction(() =>
            {
                foreach (TSPlayer player in TShock.Players)
                {
                    if (player?.Active == true && Vector2.Distance(player.TPlayer.Center, healCenter) <= preset.DamageRadius)
                    {
                        player.Heal(preset.HealAmount);
                    }
                }
                tcsHeal.SetResult(true);
            });
            await tcsHeal.Task;
        }

        // 生成原始弹幕（第一级）
        if (level == 0 && preset.ShootOriginal)
        {
            var tcsOriginal = new TaskCompletionSource<bool>();
            Main.QueueMainThreadAction(() =>
            {
                for (int i = 0; i < preset.Count; i++)
                {
                    int spawnForThis = preset.SpawnNpcCount / preset.Count;
                    if (i < preset.SpawnNpcCount % preset.Count) spawnForThis++;

                    int projIndex = Projectile.NewProjectile(
                        new EntitySource_WorldEvent(),
                        spawnPositions[i].X, spawnPositions[i].Y,
                        baseVel.X, baseVel.Y,
                        preset.ProjectileId,
                        preset.Damage,
                        0f,
                        owner
                    );
                    if (projIndex >= 0 && projIndex < Main.maxProjectiles)
                    {
                        ApplyAreaEffects(spawnPositions[i], preset.AreaDamage, preset.DamageRadius, preset.BuffId, preset.BuffDuration, preset.SpawnNpcId, spawnForThis);
                        if (preset.InstantDestroy)
                        {
                            Main.projectile[projIndex].active = false;
                            NetMessage.SendData(28, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
                        }
                        else
                        {
                            if (preset.OriginalLifetime > 0)
                            {
                                Main.projectile[projIndex].timeLeft = preset.OriginalLifetime * 60 / 1000;
                                if (Main.projectile[projIndex].timeLeft < 1) Main.projectile[projIndex].timeLeft = 1;
                                Main.projectile[projIndex].netUpdate = true;
                            }
                            NetMessage.SendData((int)PacketTypes.ProjectileNew, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
                        }
                    }
                }
                tcsOriginal.SetResult(true);
            });
            await tcsOriginal.Task;
        }

        // 生成子弹幕（由原始弹幕发射）
        if (level == 0 && preset.ChildCount > 0)
        {
            var tcsChild = new TaskCompletionSource<bool>();
            Main.QueueMainThreadAction(() =>
            {
                for (int i = 0; i < preset.Count; i++)
                {
                    Vector2 pos = spawnPositions[i];
                    Vector2 childBaseVel = (preset.ChildVelX != 0f || preset.ChildVelY != 0f) ?
                        new Vector2(preset.ChildVelX, preset.ChildVelY) : baseVel;
                    int childDamageVal = (preset.ChildDamage > 0) ? preset.ChildDamage : preset.Damage;

                    for (int c = 0; c < preset.ChildCount; c++)
                    {
                        Vector2 vel;
                        if (preset.ChildScatterAngle > 0f)
                        {
                            float baseAngle = (float)Math.Atan2(childBaseVel.Y, childBaseVel.X);
                            float baseSpeed = childBaseVel.Length();
                            if (baseSpeed < 0.001f) baseSpeed = 1f;
                            float halfAngle = preset.ChildScatterAngle * 0.5f * (float)Math.PI / 180f;
                            float t = (preset.ChildCount > 1) ? (float)c / (preset.ChildCount - 1) : 0.5f;
                            float offsetAngle = -halfAngle + 2 * halfAngle * t;
                            float newAngle = baseAngle + offsetAngle;
                            vel = new Vector2((float)Math.Cos(newAngle) * baseSpeed, (float)Math.Sin(newAngle) * baseSpeed);
                        }
                        else
                        {
                            vel = childBaseVel;
                        }

                        int actualChildId = (preset.ChildProjectileId > 0) ? preset.ChildProjectileId : preset.ProjectileId;
                        int projIndex = Projectile.NewProjectile(
                            new EntitySource_WorldEvent(),
                            pos.X, pos.Y,
                            vel.X, vel.Y,
                            actualChildId,
                            childDamageVal,
                            0f,
                            owner
                        );
                        if (projIndex >= 0 && projIndex < Main.maxProjectiles)
                        {
                            ApplyAreaEffects(pos, preset.AreaDamage, preset.DamageRadius, preset.BuffId, preset.BuffDuration, 0, 0);
                            if (preset.InstantDestroy)
                            {
                                Main.projectile[projIndex].active = false;
                                NetMessage.SendData(28, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
                            }
                            else
                            {
                                if (preset.ChildLifetime > 0)
                                {
                                    Main.projectile[projIndex].timeLeft = preset.ChildLifetime * 60 / 1000;
                                    if (Main.projectile[projIndex].timeLeft < 1) Main.projectile[projIndex].timeLeft = 1;
                                    Main.projectile[projIndex].netUpdate = true;
                                }
                                NetMessage.SendData((int)PacketTypes.ProjectileNew, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
                            }
                        }
                    }
                }
                tcsChild.SetResult(true);
            });
            await tcsChild.Task;
        }

        // 分裂弹（传统模式 或 环形/阵列）
        if (level < preset.SplitLevels - 1) // 如果不是最后一层，则生成下一级分裂弹
        {
            // 确定当前层父本的位置列表（如果是第一层且没有发射原始弹幕，父本是虚拟的 spawnPositions）
            // 但分裂弹应从原始弹幕或上一级分裂弹的位置生成，这里简单使用 spawnPositions 作为父本
            List<Vector2> parentPositions = spawnPositions;

            List<Vector2> newPositions = new List<Vector2>();
            List<Vector2> newVelocities = new List<Vector2>();

            // 决定使用哪种分裂模式
            if (preset.UseRing || preset.UseArray)
            {
                // 环形散射（差度位）
                if (preset.UseRing)
                {
                    int ringCount = (preset.RingCount > 0) ? preset.RingCount : (preset.SplitCount - 1);
                    if (ringCount <= 0) ringCount = 1;
                    float angleStep = preset.RingAngleStep;
                    if (angleStep == 0) angleStep = 360f / ringCount;

                    Vector2 baseSplitVel = (preset.SplitVelX != 0f || preset.SplitVelY != 0f) ?
                        new Vector2(preset.SplitVelX, preset.SplitVelY) : baseVel;

                    for (int p = 0; p < parentPositions.Count; p++)
                    {
                        Vector2 pos = parentPositions[p];
                        for (int s = 0; s < ringCount; s++)
                        {
                            float angle = preset.RingStartAngle + s * angleStep;
                            float rad = angle * MathHelper.Pi / 180f;
                            Vector2 offset = new Vector2((float)Math.Cos(rad), (float)Math.Sin(rad)) * preset.RingRadius;
                            Vector2 spawnPos = pos + offset;
                            Vector2 velocity = baseSplitVel;

                            int projIndex = Projectile.NewProjectile(
                                new EntitySource_WorldEvent(),
                                spawnPos.X, spawnPos.Y,
                                velocity.X, velocity.Y,
                                preset.ProjectileId,
                                preset.Damage,
                                0f,
                                owner
                            );
                            if (projIndex >= 0 && projIndex < Main.maxProjectiles)
                            {
                                ApplyAreaEffects(spawnPos, preset.AreaDamage, preset.DamageRadius, preset.BuffId, preset.BuffDuration, 0, 0);
                                if (preset.InstantDestroy)
                                {
                                    Main.projectile[projIndex].active = false;
                                    NetMessage.SendData(28, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
                                }
                                else
                                {
                                    if (preset.SplitLifetime > 0)
                                    {
                                        Main.projectile[projIndex].timeLeft = preset.SplitLifetime * 60 / 1000;
                                        if (Main.projectile[projIndex].timeLeft < 1) Main.projectile[projIndex].timeLeft = 1;
                                        Main.projectile[projIndex].netUpdate = true;
                                    }
                                    NetMessage.SendData((int)PacketTypes.ProjectileNew, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
                                    newPositions.Add(spawnPos);
                                    newVelocities.Add(velocity);
                                }
                            }
                        }
                    }
                }

                // 直线阵列（差位）
                if (preset.UseArray)
                {
                    int arrayCnt = (preset.ArrayCount > 0) ? preset.ArrayCount : (preset.SplitCount - 1);
                    if (arrayCnt <= 0) arrayCnt = 1;
                    Vector2 dir = new Vector2(preset.ArrayDirX, preset.ArrayDirY);
                    if (dir.Length() < 0.001f) dir = Vector2.UnitX;
                    dir.Normalize();
                    Vector2 perp = new Vector2(-dir.Y, dir.X);

                    Vector2 baseSplitVel = (preset.SplitVelX != 0f || preset.SplitVelY != 0f) ?
                        new Vector2(preset.SplitVelX, preset.SplitVelY) : baseVel;

                    for (int p = 0; p < parentPositions.Count; p++)
                    {
                        Vector2 pos = parentPositions[p];
                        for (int s = 0; s < arrayCnt; s++)
                        {
                            float offsetAmt = (s - (arrayCnt - 1) / 2f);
                            Vector2 offset = dir * offsetAmt * preset.ArraySpacingX + perp * offsetAmt * preset.ArraySpacingY;
                            Vector2 spawnPos = pos + offset;
                            Vector2 velocity = baseSplitVel;

                            int projIndex = Projectile.NewProjectile(
                                new EntitySource_WorldEvent(),
                                spawnPos.X, spawnPos.Y,
                                velocity.X, velocity.Y,
                                preset.ProjectileId,
                                preset.Damage,
                                0f,
                                owner
                            );
                            if (projIndex >= 0 && projIndex < Main.maxProjectiles)
                            {
                                ApplyAreaEffects(spawnPos, preset.AreaDamage, preset.DamageRadius, preset.BuffId, preset.BuffDuration, 0, 0);
                                if (preset.InstantDestroy)
                                {
                                    Main.projectile[projIndex].active = false;
                                    NetMessage.SendData(28, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
                                }
                                else
                                {
                                    if (preset.SplitLifetime > 0)
                                    {
                                        Main.projectile[projIndex].timeLeft = preset.SplitLifetime * 60 / 1000;
                                        if (Main.projectile[projIndex].timeLeft < 1) Main.projectile[projIndex].timeLeft = 1;
                                        Main.projectile[projIndex].netUpdate = true;
                                    }
                                    NetMessage.SendData((int)PacketTypes.ProjectileNew, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
                                    newPositions.Add(spawnPos);
                                    newVelocities.Add(velocity);
                                }
                            }
                        }
                    }
                }
            }
            else
            {
                // 传统分裂模式（散射角度或均匀间隔）
                Vector2 baseSplitVel = (preset.SplitVelX != 0f || preset.SplitVelY != 0f) ?
                    new Vector2(preset.SplitVelX, preset.SplitVelY) : baseVel;

                for (int p = 0; p < parentPositions.Count; p++)
                {
                    Vector2 pos = parentPositions[p];
                    for (int s = 0; s < preset.SplitCount - 1; s++)
                    {
                        Vector2 vel;
                        if (preset.ScatterAngle > 0f)
                        {
                            float baseAngle = (float)Math.Atan2(baseSplitVel.Y, baseSplitVel.X);
                            float baseSpeed = baseSplitVel.Length();
                            if (baseSpeed < 0.001f) baseSpeed = 1f;
                            float halfAngle = preset.ScatterAngle * 0.5f * (float)Math.PI / 180f;
                            float t = (preset.SplitCount - 1 > 1) ? (float)s / (preset.SplitCount - 2) : 0.5f;
                            float offsetAngle = -halfAngle + 2 * halfAngle * t;
                            float newAngle = baseAngle + offsetAngle;
                            vel = new Vector2((float)Math.Cos(newAngle) * baseSpeed, (float)Math.Sin(newAngle) * baseSpeed);
                        }
                        else if (preset.SplitSpreadX != 0f || preset.SplitSpreadY != 0f)
                        {
                            float k = s - (preset.SplitCount - 2) / 2f;
                            vel = new Vector2(baseSplitVel.X + k * preset.SplitSpreadX, baseSplitVel.Y + k * preset.SplitSpreadY);
                        }
                        else
                        {
                            vel = baseSplitVel;
                        }

                        int projIndex = Projectile.NewProjectile(
                            new EntitySource_WorldEvent(),
                            pos.X, pos.Y,
                            vel.X, vel.Y,
                            preset.ProjectileId,
                            preset.Damage,
                            0f,
                            owner
                        );
                        if (projIndex >= 0 && projIndex < Main.maxProjectiles)
                        {
                            ApplyAreaEffects(pos, preset.AreaDamage, preset.DamageRadius, preset.BuffId, preset.BuffDuration, 0, 0);
                            if (preset.InstantDestroy)
                            {
                                Main.projectile[projIndex].active = false;
                                NetMessage.SendData(28, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
                            }
                            else
                            {
                                if (preset.SplitLifetime > 0)
                                {
                                    Main.projectile[projIndex].timeLeft = preset.SplitLifetime * 60 / 1000;
                                    if (Main.projectile[projIndex].timeLeft < 1) Main.projectile[projIndex].timeLeft = 1;
                                    Main.projectile[projIndex].netUpdate = true;
                                }
                                NetMessage.SendData((int)PacketTypes.ProjectileNew, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
                                newPositions.Add(pos);
                                newVelocities.Add(vel);
                            }
                        }
                    }
                }
            }

            // 如果还有下一级分裂，递归调用（传入新生成的弹幕位置作为父本）
            if (preset.SplitLevels > 1 && newPositions.Count > 0)
            {
                foreach (var pos in newPositions)
                {
                    await PerformSplitRecursive(executor, pos, owner, preset, level + 1);
                }
            }
        }

        // 发送成功消息（仅最后一级）
        if (level == preset.SplitLevels - 1)
        {
            if (executor?.Active == true)
            {
                executor.SendSuccessMessage($"弹幕生成完成（预设 {preset.GetType().Name}）");
            }
        }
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