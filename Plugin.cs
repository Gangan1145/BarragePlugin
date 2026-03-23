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

// 原始弹幕配置节
public class OriginalProjectile
{
    [JsonProperty("弹幕ID")] public int 弹幕ID { get; set; } = 1;
    [JsonProperty("速度X")] public float 速度X { get; set; } = 0f;
    [JsonProperty("速度Y")] public float 速度Y { get; set; } = 0f;
    [JsonProperty("数量")] public int 数量 { get; set; } = 1;
    [JsonProperty("散布范围")] public float 散布范围 { get; set; } = 0f;
    [JsonProperty("X轴偏移")] public float X轴偏移 { get; set; } = 0f;
    [JsonProperty("Y轴偏移")] public float Y轴偏移 { get; set; } = 0f;
    [JsonProperty("伤害")] public int 伤害 { get; set; } = 0;
    [JsonProperty("存在时间(ms)")] public int 存在时间 { get; set; } = 0;
}

// 子弹幕配置节
public class ChildProjectile
{
    [JsonProperty("子弹幕ID")] public int 子弹幕ID { get; set; } = 0;
    [JsonProperty("数量")] public int 数量 { get; set; } = 0;
    [JsonProperty("速度X")] public float 速度X { get; set; } = 0f;
    [JsonProperty("速度Y")] public float 速度Y { get; set; } = 0f;
    [JsonProperty("伤害")] public int 伤害 { get; set; } = 0;
    [JsonProperty("散布角度")] public float 散布角度 { get; set; } = 0f;
    [JsonProperty("存在时间(ms)")] public int 存在时间 { get; set; } = 0;
}

// 分裂弹配置节（包含传统模式、环形、阵列以及分裂级数和间隔）
public class SplitProjectile
{
    [JsonProperty("分裂级数")] public int 分裂级数 { get; set; } = 1;
    [JsonProperty("分裂间隔(ms)")] public int 分裂间隔 { get; set; } = 0;
    [JsonProperty("每层分裂个数")] public int 每层分裂个数 { get; set; } = 1;
    [JsonProperty("分裂速度X")] public float 分裂速度X { get; set; } = 0f;
    [JsonProperty("分裂速度Y")] public float 分裂速度Y { get; set; } = 0f;
    [JsonProperty("分裂间隔X")] public float 分裂间隔X { get; set; } = 0f;
    [JsonProperty("分裂间隔Y")] public float 分裂间隔Y { get; set; } = 0f;
    [JsonProperty("散射角度")] public float 散射角度 { get; set; } = 0f;
    [JsonProperty("存在时间(ms)")] public int 存在时间 { get; set; } = 0;

    // 环形散射参数
    [JsonProperty("启用环形")] public bool 启用环形 { get; set; } = false;
    [JsonProperty("环形起始角度")] public float 环形起始角度 { get; set; } = 0f;
    [JsonProperty("环形数量")] public int 环形数量 { get; set; } = 0;
    [JsonProperty("环形角度步长")] public float 环形角度步长 { get; set; } = 0f;
    [JsonProperty("环形半径")] public float 环形半径 { get; set; } = 0f;
    [JsonProperty("环形内嵌套")] public bool 环形内嵌套 { get; set; } = false;

    // 内层环形参数
    [JsonProperty("启用内层环形")] public bool 启用内层环形 { get; set; } = false;
    [JsonProperty("内层环形数量")] public int 内层环形数量 { get; set; } = 0;
    [JsonProperty("内层环形角度步长")] public float 内层环形角度步长 { get; set; } = 0f;
    [JsonProperty("内层环形半径")] public float 内层环形半径 { get; set; } = 0f;

    // 直线阵列参数
    [JsonProperty("启用阵列")] public bool 启用阵列 { get; set; } = false;
    [JsonProperty("阵列数量")] public int 阵列数量 { get; set; } = 0;
    [JsonProperty("阵列X间距")] public float 阵列X间距 { get; set; } = 0f;
    [JsonProperty("阵列Y间距")] public float 阵列Y间距 { get; set; } = 0f;
    [JsonProperty("阵列方向X")] public float 阵列方向X { get; set; } = 1f;
    [JsonProperty("阵列方向Y")] public float 阵列方向Y { get; set; } = 0f;
}

// 主预设类
public class Preset
{
    [JsonProperty("原始弹幕")] public OriginalProjectile 原始 { get; set; } = new OriginalProjectile();
    [JsonProperty("子弹幕")] public ChildProjectile 子弹幕 { get; set; } = new ChildProjectile();
    [JsonProperty("分裂弹")] public SplitProjectile 分裂 { get; set; } = new SplitProjectile();

    // 全局参数
    [JsonProperty("延时(ms)")] public int 延时 { get; set; } = 0;
    [JsonProperty("加血量")] public int 加血量 { get; set; } = 0;
    [JsonProperty("伤害半径")] public float 伤害半径 { get; set; } = 0f;
    [JsonProperty("范围伤害")] public int 范围伤害 { get; set; } = 0;
    [JsonProperty("Buff ID")] public int BuffID { get; set; } = 0;
    [JsonProperty("Buff时长(秒)")] public int Buff时长 { get; set; } = 0;
    [JsonProperty("召唤怪物ID")] public int 召唤怪物ID { get; set; } = 0;
    [JsonProperty("召唤总数")] public int 召唤总数 { get; set; } = 0;
    [JsonProperty("立即消失")] public bool 立即消失 { get; set; } = false;
    [JsonProperty("发射原始")] public bool 发射原始 { get; set; } = true;
}

[ApiVersion(2, 1)]
public class Barrage : TerrariaPlugin
{
    public override string Name => "弹幕释放器";
    public override string Author => "淦";
    public override string Description => "指令：/bp（玩家中心）/bn（NPC中心），支持速度XY、数量、范围、XY偏移、伤害、范围伤害、延时、Buff、召唤怪物、子弹幕（独立属性）、治疗、独立存在时间；预设支持传统/环形/阵列分裂";
    public override Version Version => new(2026, 3, 23, 5);   // 新增内嵌配置模板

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
                // 配置文件不存在，创建默认模板
                CreateDefaultConfig();
                // 重新读取刚创建的模板
                string json = File.ReadAllText(ConfigPath);
                Presets = JsonConvert.DeserializeObject<Dictionary<string, Preset>>(json) ?? new();
            }
        }
        catch (Exception ex)
        {
            TShock.Log.ConsoleError($"加载弹幕预设配置失败: {ex.Message}");
            Presets = new();
        }
    }

    private void CreateDefaultConfig()
    {
        string dir = Path.GetDirectoryName(ConfigPath);
        if (!Directory.Exists(dir))
            Directory.CreateDirectory(dir);

        string template = @"{
  // 这是一个示例预设，你可以复制并修改它来创建自己的弹幕效果
  ""示例预设"": {
    // ========== 原始弹幕配置 ==========
    ""原始弹幕"": {
      ""弹幕ID"": 100,               // 弹幕的ID（例如 100 = 火球）
      ""速度X"": 5.0,                // 弹幕X轴速度（像素/帧）
      ""速度Y"": 0.0,                // 弹幕Y轴速度
      ""数量"": 1,                   // 生成多少个原始弹幕
      ""散布范围"": 30.0,            // 弹幕生成位置的随机散布范围（像素），0=精确位置
      ""X轴偏移"": 0.0,              // 固定X轴偏移（像素）
      ""Y轴偏移"": 0.0,              // 固定Y轴偏移
      ""伤害"": 20,                  // 弹幕造成的伤害
      ""存在时间(ms)"": 0            // 弹幕存在时间（毫秒），0=永久（由弹幕自身决定）
    },
    // ========== 子弹幕配置（由原始弹幕发射） ==========
    ""子弹幕"": {
      ""子弹幕ID"": 0,               // 子弹幕的ID，0表示使用原始弹幕ID
      ""数量"": 0,                   // 每个原始弹幕发射的子弹幕数量
      ""速度X"": 0.0,                // 子弹幕X轴速度
      ""速度Y"": 0.0,                // 子弹幕Y轴速度
      ""伤害"": 0,                   // 子弹幕伤害，0表示继承原始伤害
      ""散布角度"": 0.0,             // 子弹幕散布角度（度），0=无散布
      ""存在时间(ms)"": 0            // 子弹幕存在时间
    },
    // ========== 分裂弹配置（多层分裂） ==========
    ""分裂弹"": {
      ""分裂级数"": 1,               // 分裂的次数（例如 2 表示分裂两次）
      ""分裂间隔(ms)"": 0,           // 每级分裂之间的等待时间（毫秒）
      ""每层分裂个数"": 1,           // 每层分裂额外生成的弹幕数量（总弹幕数 = 原数量 + (原数量 * (每层分裂个数-1) * 分裂级数)）
      ""分裂速度X"": 0.0,            // 分裂弹X轴速度（若为0则使用原始速度）
      ""分裂速度Y"": 0.0,            // 分裂弹Y轴速度
      ""分裂间隔X"": 0.0,            // 传统模式：速度等差间隔X（均匀分布）
      ""分裂间隔Y"": 0.0,            // 传统模式：速度等差间隔Y
      ""散射角度"": 0.0,             // 传统模式：散射角度（度），若>0则使用角度散射（优于间隔）
      ""存在时间(ms)"": 0,           // 分裂弹存在时间

      // ========== 环形散射（差度位） ==========
      ""启用环形"": false,           // 是否启用环形散射（取代传统模式）
      ""环形起始角度"": 0.0,         // 环形起始角度（度）
      ""环形数量"": 0,               // 环形弹幕数量（0则使用每层分裂个数-1）
      ""环形角度步长"": 0.0,         // 角度步长（度），0则自动计算 360/环形数量
      ""环形半径"": 0.0,             // 环形半径（像素）
      ""环形内嵌套"": false,         // 是否在环形内嵌套二级散射（暂未实现）

      // ========== 内层环形（差度射） ==========
      ""启用内层环形"": false,
      ""内层环形数量"": 0,
      ""内层环形角度步长"": 0.0,
      ""内层环形半径"": 0.0,

      // ========== 直线阵列（差位） ==========
      ""启用阵列"": false,           // 是否启用直线阵列
      ""阵列数量"": 0,               // 阵列弹幕数量（0则使用每层分裂个数-1）
      ""阵列X间距"": 0.0,            // X轴间距（像素）
      ""阵列Y间距"": 0.0,            // Y轴间距（像素）
      ""阵列方向X"": 1.0,            // 阵列方向向量X
      ""阵列方向Y"": 0.0             // 阵列方向向量Y
    },
    // ========== 全局参数 ==========
    ""延时(ms)"": 0,                 // 整体延时发射（毫秒）
    ""加血量"": 0,                   // 治疗范围内玩家的生命值（0=不治疗）
    ""伤害半径"": 0.0,               // 范围效果（伤害/Buff/治疗）的作用半径（像素）
    ""范围伤害"": 0,                 // 对范围内玩家和怪物造成的额外伤害
    ""Buff ID"": 0,                 // 施加的Buff ID
    ""Buff时长(秒)"": 0,            // Buff持续时间（秒）
    ""召唤怪物ID"": 0,              // 召唤怪物的ID（0=不召唤）
    ""召唤总数"": 0,                // 召唤怪物的总数（仅原始弹幕）
    ""立即消失"": false,            // 弹幕生成后立即消失（效果仍触发）
    ""发射原始"": true              // 是否发射原始弹幕（false则只发射子弹幕/分裂弹）
  }
}";
        File.WriteAllText(ConfigPath, template);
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

        // 构建临时预设
        Preset simplePreset = new Preset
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
                存在时间 = originalLifetime
            },
            子弹幕 = new ChildProjectile
            {
                子弹幕ID = childId,
                数量 = childCount,
                速度X = childVelX,
                速度Y = childVelY,
                伤害 = childDamage,
                散布角度 = childScatterAngle,
                存在时间 = childLifetime
            },
            分裂 = new SplitProjectile
            {
                分裂级数 = splitLevels,
                分裂间隔 = splitInterval,
                每层分裂个数 = splitCount,
                分裂速度X = splitVelX,
                分裂速度Y = splitVelY,
                分裂间隔X = splitSpreadX,
                分裂间隔Y = splitSpreadY,
                散射角度 = scatterAngle,
                存在时间 = splitLifetime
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

        Preset simplePreset = new Preset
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
                存在时间 = originalLifetime
            },
            子弹幕 = new ChildProjectile
            {
                子弹幕ID = childId,
                数量 = childCount,
                速度X = childVelX,
                速度Y = childVelY,
                伤害 = childDamage,
                散布角度 = childScatterAngle,
                存在时间 = childLifetime
            },
            分裂 = new SplitProjectile
            {
                分裂级数 = splitLevels,
                分裂间隔 = splitInterval,
                每层分裂个数 = splitCount,
                分裂速度X = splitVelX,
                分裂速度Y = splitVelY,
                分裂间隔X = splitSpreadX,
                分裂间隔Y = splitSpreadY,
                散射角度 = scatterAngle,
                存在时间 = splitLifetime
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

    // ==================== 核心调度方法 ====================
    private void ScheduleBarrageWithPreset(TSPlayer executor, Vector2 center, int owner, Preset preset)
    {
        Task.Run(async () =>
        {
            await PerformSplitRecursive(executor, center, owner, preset, 0);
            Main.QueueMainThreadAction(() =>
            {
                if (executor?.Active == true)
                {
                    executor.SendSuccessMessage($"弹幕生成完成（预设 {preset.GetType().Name}）");
                }
            });
        });
    }

    // 递归分裂核心
    private async Task<int> PerformSplitRecursive(TSPlayer executor, Vector2 center, int owner, Preset preset, int level)
    {
        if (level >= preset.分裂.分裂级数) return 0;

        Random rand = Random.Shared;
        Vector2 fixedOffset = new Vector2(preset.原始.X轴偏移, preset.原始.Y轴偏移);
        Vector2 baseVel = new Vector2(preset.原始.速度X, preset.原始.速度Y);

        // 生成基础位置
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
        }

        int totalSpawned = 0;

        // 治疗
        if (level == 0 && preset.加血量 > 0 && preset.伤害半径 > 0)
        {
            Vector2 healCenter = Vector2.Zero;
            foreach (var pos in spawnPositions) healCenter += pos;
            healCenter /= spawnPositions.Count;
            var tcsHeal = new TaskCompletionSource<bool>();
            Main.QueueMainThreadAction(() =>
            {
                foreach (TSPlayer player in TShock.Players)
                {
                    if (player?.Active == true && Vector2.Distance(player.TPlayer.Center, healCenter) <= preset.伤害半径)
                    {
                        player.Heal(preset.加血量);
                    }
                }
                tcsHeal.SetResult(true);
            });
            await tcsHeal.Task;
        }

        // 生成原始弹幕
        if (level == 0 && preset.发射原始)
        {
            var tcsOriginal = new TaskCompletionSource<bool>();
            Main.QueueMainThreadAction(() =>
            {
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
                        owner
                    );
                    if (projIndex >= 0 && projIndex < Main.maxProjectiles)
                    {
                        totalSpawned++;
                        ApplyAreaEffects(spawnPositions[i], preset.范围伤害, preset.伤害半径, preset.BuffID, preset.Buff时长, preset.召唤怪物ID, spawnForThis);
                        if (preset.立即消失)
                        {
                            Main.projectile[projIndex].active = false;
                            NetMessage.SendData(28, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
                        }
                        else
                        {
                            if (preset.原始.存在时间 > 0)
                            {
                                Main.projectile[projIndex].timeLeft = preset.原始.存在时间 * 60 / 1000;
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

        // 生成子弹幕
        if (level == 0 && preset.子弹幕.数量 > 0)
        {
            var tcsChild = new TaskCompletionSource<bool>();
            Main.QueueMainThreadAction(() =>
            {
                for (int i = 0; i < preset.原始.数量; i++)
                {
                    Vector2 pos = spawnPositions[i];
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
                            pos.X, pos.Y,
                            vel.X, vel.Y,
                            actualChildId,
                            childDamageVal,
                            0f,
                            owner
                        );
                        if (projIndex >= 0 && projIndex < Main.maxProjectiles)
                        {
                            totalSpawned++;
                            ApplyAreaEffects(pos, preset.范围伤害, preset.伤害半径, preset.BuffID, preset.Buff时长, 0, 0);
                            if (preset.立即消失)
                            {
                                Main.projectile[projIndex].active = false;
                                NetMessage.SendData(28, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
                            }
                            else
                            {
                                if (preset.子弹幕.存在时间 > 0)
                                {
                                    Main.projectile[projIndex].timeLeft = preset.子弹幕.存在时间 * 60 / 1000;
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

        // 分裂弹生成（仅在当前层不是最后一层时）
        if (level < preset.分裂.分裂级数 - 1)
        {
            List<Vector2> parentPositions = spawnPositions;
            List<Vector2> newPositions = new List<Vector2>();
            List<Vector2> newVelocities = new List<Vector2>();

            if (preset.分裂.启用环形 || preset.分裂.启用阵列)
            {
                // 环形散射
                if (preset.分裂.启用环形)
                {
                    int ringCount = (preset.分裂.环形数量 > 0) ? preset.分裂.环形数量 : (preset.分裂.每层分裂个数 - 1);
                    if (ringCount <= 0) ringCount = 1;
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
                                owner
                            );
                            if (projIndex >= 0 && projIndex < Main.maxProjectiles)
                            {
                                totalSpawned++;
                                ApplyAreaEffects(spawnPos, preset.范围伤害, preset.伤害半径, preset.BuffID, preset.Buff时长, 0, 0);
                                if (preset.立即消失)
                                {
                                    Main.projectile[projIndex].active = false;
                                    NetMessage.SendData(28, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
                                }
                                else
                                {
                                    if (preset.分裂.存在时间 > 0)
                                    {
                                        Main.projectile[projIndex].timeLeft = preset.分裂.存在时间 * 60 / 1000;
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

                // 直线阵列
                if (preset.分裂.启用阵列)
                {
                    int arrayCnt = (preset.分裂.阵列数量 > 0) ? preset.分裂.阵列数量 : (preset.分裂.每层分裂个数 - 1);
                    if (arrayCnt <= 0) arrayCnt = 1;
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
                                owner
                            );
                            if (projIndex >= 0 && projIndex < Main.maxProjectiles)
                            {
                                totalSpawned++;
                                ApplyAreaEffects(spawnPos, preset.范围伤害, preset.伤害半径, preset.BuffID, preset.Buff时长, 0, 0);
                                if (preset.立即消失)
                                {
                                    Main.projectile[projIndex].active = false;
                                    NetMessage.SendData(28, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
                                }
                                else
                                {
                                    if (preset.分裂.存在时间 > 0)
                                    {
                                        Main.projectile[projIndex].timeLeft = preset.分裂.存在时间 * 60 / 1000;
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
                // 传统分裂模式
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
                            owner
                        );
                        if (projIndex >= 0 && projIndex < Main.maxProjectiles)
                        {
                            totalSpawned++;
                            ApplyAreaEffects(pos, preset.范围伤害, preset.伤害半径, preset.BuffID, preset.Buff时长, 0, 0);
                            if (preset.立即消失)
                            {
                                Main.projectile[projIndex].active = false;
                                NetMessage.SendData(28, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
                            }
                            else
                            {
                                if (preset.分裂.存在时间 > 0)
                                {
                                    Main.projectile[projIndex].timeLeft = preset.分裂.存在时间 * 60 / 1000;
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

            // 递归下一级（等待分裂间隔）
            if (preset.分裂.分裂级数 > 1 && newPositions.Count > 0)
            {
                if (preset.分裂.分裂间隔 > 0)
                    await Task.Delay(preset.分裂.分裂间隔);
                foreach (var pos in newPositions)
                {
                    totalSpawned += await PerformSplitRecursive(executor, pos, owner, preset, level + 1);
                }
            }
        }

        return totalSpawned;
    }

    // 辅助方法：应用范围效果
    private void ApplyAreaEffects(Vector2 spawnPos, int areaDamage, float damageRadius, int buffId, int buffDurationSec, int spawnNpcId, int spawnCount)
    {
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