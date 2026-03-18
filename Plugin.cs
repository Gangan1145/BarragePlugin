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
    public int SplitCount { get; set; } = 1;          // 分裂个数
    public float SplitVelX { get; set; } = 0f;         // 分裂速度X（作为基准速度）
    public float SplitVelY { get; set; } = 0f;         // 分裂速度Y
    public float SplitSpreadX { get; set; } = 0f;      // X轴速度间隔（均匀间隔模式）
    public float SplitSpreadY { get; set; } = 0f;      // Y轴速度间隔
    public float ScatterAngle { get; set; } = 0f;      // 散射角度（度），若>0则使用角度散射（基于基准速度）
    public bool ShootOriginal { get; set; } = true;    // 是否发射原始弹幕
    public bool InstantDestroy { get; set; } = false;  // 是否立即消失
}

[ApiVersion(2, 1)]
public class Barrage : TerrariaPlugin
{
    public override string Name => "弹幕释放器";
    public override string Author => "淦";
    public override string Description => "指令：/bp（玩家中心）/bn（NPC中心），支持速度XY、数量、范围、XY偏移、伤害、范围伤害、延时、Buff、召唤怪物、弹幕分裂、原始弹幕开关、立即消失；预设重载";
    public override Version Version => new(2026, 3, 18, 3);   // 新增弹幕立即消失功能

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
            HelpText = "用法：/bp <弹幕ID> [速度X] [速度Y] [数量] [范围] [X偏移] [Y偏移] [伤害] [范围伤害] [伤害半径] [玩家名] [延时(ms)] [Buff ID] [Buff时长(秒)] [召唤怪物ID] [召唤总数] [分裂个数] [分裂速度X] [分裂速度Y] [分裂间隔X] [分裂间隔Y] [散射角度] [发射原始(1/0)] [立即消失(1/0)]\n" +
                       "注意：所有可选参数必须按顺序填写，不需要的请用0占位。立即消失：1=弹幕生成后立刻消失（不影响范围效果），0=正常存在。"
        });

        // 注册NPC中心指令
        Commands.ChatCommands.Add(new Command("barrage.use", BarrageNpcCommand, "bn", "barragenpc")
        {
            HelpText = "用法：/bn <弹幕ID> [速度X] [速度Y] [数量] [范围] [X偏移] [Y偏移] [伤害] [范围伤害] [伤害半径] <NPC ID> [延时(ms)] [Buff ID] [Buff时长(秒)] [召唤怪物ID] [召唤总数] [分裂个数] [分裂速度X] [分裂速度Y] [分裂间隔X] [分裂间隔Y] [散射角度] [发射原始(1/0)] [立即消失(1/0)]\n" +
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
            args.Player.SendErrorMessage("用法：/bp <弹幕ID> [速度X] [速度Y] [数量] [范围] [X偏移] [Y偏移] [伤害] [范围伤害] [伤害半径] [玩家名] [延时(ms)] [Buff ID] [Buff时长(秒)] [召唤怪物ID] [召唤总数] [分裂个数] [分裂速度X] [分裂速度Y] [分裂间隔X] [分裂间隔Y] [散射角度] [发射原始(1/0)] [立即消失(1/0)] 或 /bp preset <预设名> [玩家名]");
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
                preset.InstantDestroy);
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

        ScheduleBarrage(args.Player, centerPos, ownerId, projectileId, velX, velY, count, range, offsetX, offsetY, damage, areaDamage, damageRadius, delay, buffId, buffDuration, spawnNpcId, spawnNpcCount, splitCount, splitVelX, splitVelY, splitSpreadX, splitSpreadY, scatterAngle, shootOriginal, instantDestroy);
    }

    // ==================== NPC中心指令 ====================
    private void BarrageNpcCommand(CommandArgs args)
    {
        if (args.Parameters.Count < 2)
        {
            args.Player.SendErrorMessage("用法：/bn <弹幕ID> [速度X] [速度Y] [数量] [范围] [X偏移] [Y偏移] [伤害] [范围伤害] [伤害半径] <NPC ID> [延时(ms)] [Buff ID] [Buff时长(秒)] [召唤怪物ID] [召唤总数] [分裂个数] [分裂速度X] [分裂速度Y] [分裂间隔X] [分裂间隔Y] [散射角度] [发射原始(1/0)] [立即消失(1/0)] 或 /bn preset <预设名> <NPC ID>");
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
                preset.InstantDestroy);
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

        ScheduleBarrage(args.Player, center, args.Player.Index, projectileId, velX, velY, count, range, offsetX, offsetY, damage, areaDamage, damageRadius, delay, buffId, buffDuration, spawnNpcId, spawnNpcCount, splitCount, splitVelX, splitVelY, splitSpreadX, splitSpreadY, scatterAngle, shootOriginal, instantDestroy);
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

    // ==================== 调度弹幕生成（处理延时）====================
    private void ScheduleBarrage(TSPlayer executor, Vector2 center, int owner,
        int projectileId, float velX, float velY, int count, float range,
        float offsetX, float offsetY, int damage, int areaDamage, float damageRadius,
        int delayMs, int buffId, int buffDurationSec,
        int spawnNpcId, int spawnNpcCount,
        int splitCount, float splitVelX, float splitVelY, float splitSpreadX, float splitSpreadY, float scatterAngle,
        bool shootOriginal, bool instantDestroy)
    {
        if (delayMs <= 0)
        {
            PerformSpawn(executor, center, owner, projectileId, velX, velY, count, range, offsetX, offsetY, damage, areaDamage, damageRadius, buffId, buffDurationSec, spawnNpcId, spawnNpcCount, splitCount, splitVelX, splitVelY, splitSpreadX, splitSpreadY, scatterAngle, shootOriginal, instantDestroy);
        }
        else
        {
            Task.Delay(delayMs).ContinueWith(_ =>
            {
                Main.QueueMainThreadAction(() =>
                {
                    PerformSpawn(executor, center, owner, projectileId, velX, velY, count, range, offsetX, offsetY, damage, areaDamage, damageRadius, buffId, buffDurationSec, spawnNpcId, spawnNpcCount, splitCount, splitVelX, splitVelY, splitSpreadX, splitSpreadY, scatterAngle, shootOriginal, instantDestroy);
                });
            });
        }
    }

    // ==================== 核心弹幕生成（支持分裂、原始弹幕开关、立即消失）====================
    private void PerformSpawn(TSPlayer executor, Vector2 center, int owner,
        int projectileId, float velX, float velY, int count, float range,
        float offsetX, float offsetY, int damage, int areaDamage, float damageRadius,
        int buffId, int buffDurationSec,
        int spawnNpcId, int spawnNpcCount,
        int splitCount, float splitVelX, float splitVelY, float splitSpreadX, float splitSpreadY, float scatterAngle,
        bool shootOriginal, bool instantDestroy)
    {
        int successCount = 0;
        List<int> createdProjectiles = new List<int>();
        Random rand = Random.Shared;
        Vector2 fixedOffset = new Vector2(offsetX, offsetY);

        // 计算总弹幕数：如果发射原始，则总数为 count + (splitCount-1)；否则仅为 splitCount-1
        int totalProjectiles = (shootOriginal ? count : 0) + (splitCount - 1);
        // 计算每个弹幕应召唤的怪物数量（均匀分配）
        int totalSpawn = spawnNpcCount;
        int baseSpawn = totalProjectiles > 0 ? totalSpawn / totalProjectiles : 0;
        int remainderSpawn = totalProjectiles > 0 ? totalSpawn % totalProjectiles : 0;

        int projIdx = 0; // 当前弹幕序号，用于分配召唤怪物

        // 如果需要发射原始弹幕，先生成基础弹幕（速度固定）
        if (shootOriginal)
        {
            for (int i = 0; i < count; i++)
            {
                float posAngle = (float)(rand.NextDouble() * Math.PI * 2);
                float distance = (float)(rand.NextDouble() * range);
                float randomOffsetX = (float)(Math.Cos(posAngle) * distance);
                float randomOffsetY = (float)(Math.Sin(posAngle) * distance);
                Vector2 randomOffset = new Vector2(randomOffsetX, randomOffsetY);
                Vector2 spawnPos = center + fixedOffset + randomOffset;
                Vector2 velocity = new Vector2(velX, velY);

                // 计算此弹幕应召唤的怪物数
                int spawnForThis = baseSpawn + (projIdx < remainderSpawn ? 1 : 0);
                projIdx++;

                SpawnOneProjectile(executor, spawnPos, velocity, owner, projectileId, damage, areaDamage, damageRadius, buffId, buffDurationSec, spawnNpcId, spawnForThis, ref successCount, createdProjectiles, instantDestroy);
            }
        }

        // 确定分裂弹基准速度：如果指定了分裂速度，则用分裂速度；否则用基础速度
        Vector2 baseSplitVel;
        if (splitVelX != 0f || splitVelY != 0f)
            baseSplitVel = new Vector2(splitVelX, splitVelY);
        else
            baseSplitVel = new Vector2(velX, velY);

        int M = splitCount - 1; // 分裂弹数量
        for (int i = 0; i < M; i++)
        {
            // 重新生成随机位置（与基础弹幕独立）
            float posAngle = (float)(rand.NextDouble() * Math.PI * 2);
            float distance = (float)(rand.NextDouble() * range);
            float randomOffsetX = (float)(Math.Cos(posAngle) * distance);
            float randomOffsetY = (float)(Math.Sin(posAngle) * distance);
            Vector2 randomOffset = new Vector2(randomOffsetX, randomOffsetY);
            Vector2 spawnPos = center + fixedOffset + randomOffset;

            Vector2 velocity;
            if (scatterAngle > 0f)
            {
                // 角度散射：基于基准速度的方向和大小，在总角度范围内均匀分布
                float baseAngle = (float)Math.Atan2(baseSplitVel.Y, baseSplitVel.X);
                float baseSpeed = baseSplitVel.Length();
                if (baseSpeed < 0.001f) baseSpeed = 1f; // 防止零速度
                float halfAngle = scatterAngle * 0.5f * (float)Math.PI / 180f;
                float t = (M > 1) ? (float)i / (M - 1) : 0.5f;
                float offsetAngle = -halfAngle + 2 * halfAngle * t;
                float newAngle = baseAngle + offsetAngle;
                velocity = new Vector2((float)Math.Cos(newAngle) * baseSpeed, (float)Math.Sin(newAngle) * baseSpeed);
            }
            else if (splitSpreadX != 0f || splitSpreadY != 0f)
            {
                // 均匀间隔模式：速度 = baseSplitVel + (k * spreadX, k * spreadY)，其中k对称分布
                float k = i - (M - 1) / 2f;
                velocity = new Vector2(baseSplitVel.X + k * splitSpreadX, baseSplitVel.Y + k * splitSpreadY);
            }
            else
            {
                // 无散布，所有分裂弹速度等于基准速度
                velocity = baseSplitVel;
            }

            int spawnForThis = baseSpawn + (projIdx < remainderSpawn ? 1 : 0);
            projIdx++;

            SpawnOneProjectile(executor, spawnPos, velocity, owner, projectileId, damage, areaDamage, damageRadius, buffId, buffDurationSec, spawnNpcId, spawnForThis, ref successCount, createdProjectiles, instantDestroy);
        }

        // 同步所有正常弹幕（立即消失的弹幕已不在此列表）
        foreach (int projIndex in createdProjectiles)
        {
            NetMessage.SendData((int)PacketTypes.ProjectileNew, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
        }

        if (executor?.Active == true)
        {
            string areaInfo = (areaDamage > 0 && damageRadius > 0) ? $"，范围伤害 {areaDamage} 半径 {damageRadius}" : "，无范围伤害";
            string buffInfo = (buffId > 0 && buffDurationSec > 0 && damageRadius > 0) ? $"，Buff ID {buffId} 持续 {buffDurationSec}秒 半径 {damageRadius}" : "，无Buff";
            string spawnInfo = (spawnNpcId > 0 && totalSpawn > 0) ? $"，召唤怪物 ID {spawnNpcId} 总数 {totalSpawn}" : "，无召唤";
            string splitInfo = (splitCount > 1) ? $"，分裂 {splitCount} 个" : "";
            if (splitCount > 1)
            {
                if (scatterAngle > 0f)
                    splitInfo += $"(角度散射 {scatterAngle}°)";
                else if (splitSpreadX != 0f || splitSpreadY != 0f)
                    splitInfo += $"(均匀间隔 X={splitSpreadX},Y={splitSpreadY})";
                else
                    splitInfo += $"(基准速度 {baseSplitVel.X},{baseSplitVel.Y})";
            }
            string originalInfo = shootOriginal ? "" : "，[无原始弹幕]";
            string destroyInfo = instantDestroy ? "，[立即消失]" : "";
            executor.SendSuccessMessage($"成功生成 {successCount}/{totalProjectiles} 个弹幕 [c/55FF55:{projectileId}]，速度({velX},{velY})，范围 {range}，偏移 ({offsetX}, {offsetY}){areaInfo}{buffInfo}{spawnInfo}{splitInfo}{originalInfo}{destroyInfo}");
        }
    }

    // 单个弹幕生成及效果处理，支持立即消失
    private void SpawnOneProjectile(TSPlayer executor, Vector2 spawnPos, Vector2 velocity, int owner,
        int projectileId, int damage, int areaDamage, float damageRadius,
        int buffId, int buffDurationSec, int spawnNpcId, int spawnCount,
        ref int successCount, List<int> createdProjectiles, bool instantDestroy)
    {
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
            successCount++;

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

            if (instantDestroy)
            {
                // 立即消失：销毁弹幕，不加入列表
                Main.projectile[projIndex].active = false;
                NetMessage.SendData(28, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
            }
            else
            {
                // 正常弹幕，加入列表以便后续同步
                createdProjectiles.Add(projIndex);
            }
        }
    }
}