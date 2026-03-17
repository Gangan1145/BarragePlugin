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
    public int SpawnNpcCount { get; set; } = 0;   // 总召唤数量
}

[ApiVersion(2, 1)]
public class Barrage : TerrariaPlugin
{
    public override string Name => "弹幕释放器";
    public override string Author => "淦";
    public override string Description => "指令：/bp（玩家中心）/bn（NPC中心），支持速度XY、数量、范围、XY偏移、伤害、范围伤害、延时、Buff、召唤怪物（总数控制）；预设重载";
    public override Version Version => new(2026, 3, 17, 3);   // 修复召唤数量逻辑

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
            HelpText = "用法：/bp <弹幕ID> [速度X] [速度Y] [数量] [范围] [X偏移] [Y偏移] [伤害] [范围伤害] [伤害半径] [玩家名] [延时(ms)] [Buff ID] [Buff时长(秒)] [召唤怪物ID] [召唤总数]\n" +
                       "或 /bp preset <预设名> [玩家名]"
        });

        // 注册NPC中心指令
        Commands.ChatCommands.Add(new Command("barrage.use", BarrageNpcCommand, "bn", "barragenpc")
        {
            HelpText = "用法：/bn <弹幕ID> [速度X] [速度Y] [数量] [范围] [X偏移] [Y偏移] [伤害] [范围伤害] [伤害半径] <NPC ID> [延时(ms)] [Buff ID] [Buff时长(秒)] [召唤怪物ID] [召唤总数]\n" +
                       "或 /bn preset <预设名> <NPC ID>"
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
            args.Player.SendErrorMessage("用法：/bp <弹幕ID> [速度X] [速度Y] [数量] [范围] [X偏移] [Y偏移] [伤害] [范围伤害] [伤害半径] [玩家名] [延时(ms)] [Buff ID] [Buff时长(秒)] [召唤怪物ID] [召唤总数] 或 /bp preset <预设名> [玩家名]");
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
                preset.SpawnNpcCount);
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

        // 解析 Buff ID 和持续时间（可选）
        int buffId = 0;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int buffIdVal) && buffIdVal > 0)
        {
            buffId = buffIdVal;
            paramIndex++;
        }

        int buffDuration = 0;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int buffDurationVal) && buffDurationVal > 0)
        {
            buffDuration = buffDurationVal;
            paramIndex++;
        }

        // 解析召唤怪物参数（可选）
        int spawnNpcId = 0;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int spawnNpcIdVal) && spawnNpcIdVal > 0)
        {
            spawnNpcId = spawnNpcIdVal;
            paramIndex++;
        }

        int spawnNpcCount = 0;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int spawnNpcCountVal) && spawnNpcCountVal > 0)
        {
            spawnNpcCount = spawnNpcCountVal;
            paramIndex++;
        }

        ScheduleBarrage(args.Player, centerPos, ownerId, projectileId, velX, velY, count, range, offsetX, offsetY, damage, areaDamage, damageRadius, delay, buffId, buffDuration, spawnNpcId, spawnNpcCount);
    }

    // ==================== NPC中心指令 ====================
    private void BarrageNpcCommand(CommandArgs args)
    {
        if (args.Parameters.Count < 2)
        {
            args.Player.SendErrorMessage("用法：/bn <弹幕ID> [速度X] [速度Y] [数量] [范围] [X偏移] [Y偏移] [伤害] [范围伤害] [伤害半径] <NPC ID> [延时(ms)] [Buff ID] [Buff时长(秒)] [召唤怪物ID] [召唤总数] 或 /bn preset <预设名> <NPC ID>");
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
                preset.SpawnNpcCount);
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

        // 解析 Buff ID 和持续时间（可选）
        int buffId = 0;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int buffIdVal) && buffIdVal > 0)
        {
            buffId = buffIdVal;
            paramIndex++;
        }

        int buffDuration = 0;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int buffDurationVal) && buffDurationVal > 0)
        {
            buffDuration = buffDurationVal;
            paramIndex++;
        }

        // 解析召唤怪物参数（可选）
        int spawnNpcId = 0;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int spawnNpcIdVal) && spawnNpcIdVal > 0)
        {
            spawnNpcId = spawnNpcIdVal;
            paramIndex++;
        }

        int spawnNpcCount = 0;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int spawnNpcCountVal) && spawnNpcCountVal > 0)
        {
            spawnNpcCount = spawnNpcCountVal;
            paramIndex++;
        }

        ScheduleBarrage(args.Player, center, args.Player.Index, projectileId, velX, velY, count, range, offsetX, offsetY, damage, areaDamage, damageRadius, delay, buffId, buffDuration, spawnNpcId, spawnNpcCount);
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
        int spawnNpcId, int spawnNpcCount)
    {
        if (delayMs <= 0)
        {
            PerformSpawn(executor, center, owner, projectileId, velX, velY, count, range, offsetX, offsetY, damage, areaDamage, damageRadius, buffId, buffDurationSec, spawnNpcId, spawnNpcCount);
        }
        else
        {
            Task.Delay(delayMs).ContinueWith(_ =>
            {
                Main.QueueMainThreadAction(() =>
                {
                    PerformSpawn(executor, center, owner, projectileId, velX, velY, count, range, offsetX, offsetY, damage, areaDamage, damageRadius, buffId, buffDurationSec, spawnNpcId, spawnNpcCount);
                });
            });
        }
    }

    // ==================== 核心弹幕生成 ====================
    private void PerformSpawn(TSPlayer executor, Vector2 center, int owner,
        int projectileId, float velX, float velY, int count, float range,
        float offsetX, float offsetY, int damage, int areaDamage, float damageRadius,
        int buffId, int buffDurationSec,
        int spawnNpcId, int spawnNpcCount)
    {
        int successCount = 0;
        List<int> createdProjectiles = new List<int>();
        Random rand = Random.Shared;
        Vector2 fixedOffset = new Vector2(offsetX, offsetY);

        // 计算每个弹幕位置应召唤的怪物数量（均匀分配）
        int totalSpawn = spawnNpcCount;
        int baseSpawn = totalSpawn / count;
        int remainderSpawn = totalSpawn % count;

        for (int i = 0; i < count; i++)
        {
            float posAngle = (float)(rand.NextDouble() * Math.PI * 2);
            float distance = (float)(rand.NextDouble() * range);
            float randomOffsetX = (float)(Math.Cos(posAngle) * distance);
            float randomOffsetY = (float)(Math.Sin(posAngle) * distance);
            Vector2 randomOffset = new Vector2(randomOffsetX, randomOffsetY);
            Vector2 spawnPos = center + fixedOffset + randomOffset;
            Vector2 velocity = new Vector2(velX, velY);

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
                createdProjectiles.Add(projIndex);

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

                // 范围 Buff (复用 damageRadius)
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

                // 召唤怪物（总数为 spawnNpcCount，均匀分配）
                if (spawnNpcId > 0 && totalSpawn > 0)
                {
                    int spawnCountThisPosition = baseSpawn + (i < remainderSpawn ? 1 : 0);
                    for (int s = 0; s < spawnCountThisPosition; s++)
                    {
                        int npcIndex = NPC.NewNPC(
                            new EntitySource_WorldEvent(),
                            (int)spawnPos.X, (int)spawnPos.Y,
                            spawnNpcId
                        );
                        // NPC.NewNPC 自动同步
                    }
                }
            }
        }

        foreach (int projIndex in createdProjectiles)
        {
            NetMessage.SendData((int)PacketTypes.ProjectileNew, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
        }

        if (executor?.Active == true)
        {
            string areaInfo = (areaDamage > 0 && damageRadius > 0) ? $"，范围伤害 {areaDamage} 半径 {damageRadius}" : "，无范围伤害";
            string buffInfo = (buffId > 0 && buffDurationSec > 0 && damageRadius > 0) ? $"，Buff ID {buffId} 持续 {buffDurationSec}秒 半径 {damageRadius}" : "，无Buff";
            string spawnInfo = (spawnNpcId > 0 && totalSpawn > 0) ? $"，召唤怪物 ID {spawnNpcId} 总数 {totalSpawn}" : "，无召唤";
            executor.SendSuccessMessage($"成功生成 {successCount}/{count} 个弹幕 [c/55FF55:{projectileId}]，速度({velX},{velY})，范围 {range}，偏移 ({offsetX}, {offsetY}){areaInfo}{buffInfo}{spawnInfo}");
        }
    }
}