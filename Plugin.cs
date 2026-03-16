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

namespace BarragePlugin;

[ApiVersion(2, 1)]
public class Barrage : TerrariaPlugin
{
    public override string Name => "弹幕释放器";
    public override string Author => "淦";
    public override string Description => "指令：/bp（玩家中心）/bn（NPC中心），支持速度XY、数量、范围、XY偏移、伤害、范围伤害、延时、AI参数";
    public override Version Version => new(2026, 3, 16, 2);   // 新增 AI 参数

    public Barrage(Main game) : base(game)
    {
    }

    public override void Initialize()
    {
        // 注册玩家中心指令
        Commands.ChatCommands.Add(new Command("barrage.use", BarragePlayerCommand, "bp", "barrageplayer")
        {
            HelpText = "用法：/bp <弹幕ID> [速度X] [速度Y] [数量] [范围] [X偏移] [Y偏移] [伤害] [范围伤害] [伤害半径] [玩家名] [延时(ms)] [ai0] [ai1] [ai2] [ai3]\n" +
                       "玩家名默认为自己；延时默认0；ai0-3默认0。"
        });

        // 注册NPC中心指令
        Commands.ChatCommands.Add(new Command("barrage.use", BarrageNpcCommand, "bn", "barragenpc")
        {
            HelpText = "用法：/bn <弹幕ID> [速度X] [速度Y] [数量] [范围] [X偏移] [Y偏移] [伤害] [范围伤害] [伤害半径] <NPC ID> [延时(ms)] [ai0] [ai1] [ai2] [ai3]\n" +
                       "NPC ID 必须是纯数字；延时默认0；ai0-3默认0。"
        });
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Commands.ChatCommands.RemoveAll(c => c.CommandDelegate == BarragePlayerCommand);
            Commands.ChatCommands.RemoveAll(c => c.CommandDelegate == BarrageNpcCommand);
        }
        base.Dispose(disposing);
    }

    // ==================== 玩家中心指令 ====================
    private void BarragePlayerCommand(CommandArgs args)
    {
        if (args.Parameters.Count < 1)
        {
            args.Player.SendErrorMessage("用法：/bp <弹幕ID> [速度X] [速度Y] [数量] [范围] [X偏移] [Y偏移] [伤害] [范围伤害] [伤害半径] [玩家名] [延时(ms)] [ai0] [ai1] [ai2] [ai3]");
            return;
        }

        // 解析通用参数（到伤害半径为止）
        if (!ParseCommonParams(args, out int projectileId, out float velX, out float velY, out int count, out float range,
            out float offsetX, out float offsetY, out int damage, out int areaDamage, out float damageRadius, out int paramIndex))
            return;

        // 解析玩家目标
        string targetArg = "";
        if (paramIndex < args.Parameters.Count)
        {
            targetArg = args.Parameters[paramIndex];
            paramIndex++;
        }

        // 确定中心点和所有者
        Vector2 center;
        int owner = args.Player.Index;

        if (string.IsNullOrEmpty(targetArg) ||
            targetArg.Equals("self", StringComparison.OrdinalIgnoreCase) ||
            targetArg.Equals("me", StringComparison.OrdinalIgnoreCase))
        {
            center = args.Player.TPlayer.Center;
        }
        else
        {
            if (!args.Player.HasPermission("barrage.others"))
            {
                args.Player.SendErrorMessage("您没有权限以其他玩家为中心释放弹幕。");
                return;
            }

            var players = TSPlayer.FindByNameOrID(targetArg);
            if (players.Count == 0)
            {
                args.Player.SendErrorMessage($"未找到玩家 '{targetArg}'。");
                return;
            }
            if (players.Count > 1)
            {
                args.Player.SendErrorMessage($"找到多个匹配的玩家：{string.Join(", ", players.Select(p => p.Name))}");
                return;
            }
            var targetPlayer = players[0];
            if (!targetPlayer.Active)
            {
                args.Player.SendErrorMessage($"玩家 '{targetPlayer.Name}' 不在线。");
                return;
            }
            center = targetPlayer.TPlayer.Center;
            owner = targetPlayer.Index;
        }

        // 解析延时（毫秒，可选）
        int delay = 0;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int delayVal) && delayVal >= 0)
        {
            delay = delayVal;
            paramIndex++;
        }

        // 解析 AI 参数（四个浮点数，可选，默认0）
        float ai0 = 0f, ai1 = 0f, ai2 = 0f, ai3 = 0f;
        if (paramIndex < args.Parameters.Count && float.TryParse(args.Parameters[paramIndex], out float ai0Val))
        {
            ai0 = ai0Val;
            paramIndex++;
        }
        if (paramIndex < args.Parameters.Count && float.TryParse(args.Parameters[paramIndex], out float ai1Val))
        {
            ai1 = ai1Val;
            paramIndex++;
        }
        if (paramIndex < args.Parameters.Count && float.TryParse(args.Parameters[paramIndex], out float ai2Val))
        {
            ai2 = ai2Val;
            paramIndex++;
        }
        if (paramIndex < args.Parameters.Count && float.TryParse(args.Parameters[paramIndex], out float ai3Val))
        {
            ai3 = ai3Val;
            paramIndex++;
        }

        // 执行弹幕生成（可能延时）
        ScheduleBarrage(args.Player, center, owner, projectileId, velX, velY, count, range, offsetX, offsetY, damage, areaDamage, damageRadius, delay, ai0, ai1, ai2, ai3);
    }

    // ==================== NPC中心指令 ====================
    private void BarrageNpcCommand(CommandArgs args)
    {
        if (args.Parameters.Count < 2) // 至少需要弹幕ID和NPC ID
        {
            args.Player.SendErrorMessage("用法：/bn <弹幕ID> [速度X] [速度Y] [数量] [范围] [X偏移] [Y偏移] [伤害] [范围伤害] [伤害半径] <NPC ID> [延时(ms)] [ai0] [ai1] [ai2] [ai3]");
            return;
        }

        // 解析通用参数（到伤害半径为止）
        if (!ParseCommonParams(args, out int projectileId, out float velX, out float velY, out int count, out float range,
            out float offsetX, out float offsetY, out int damage, out int areaDamage, out float damageRadius, out int paramIndex))
            return;

        // 解析NPC ID（必须存在且为纯数字）
        if (paramIndex >= args.Parameters.Count)
        {
            args.Player.SendErrorMessage("必须指定NPC ID。");
            return;
        }

        string npcArg = args.Parameters[paramIndex];
        if (!int.TryParse(npcArg, out int npcId) || npcId < 0 || npcId >= Main.maxNPCs || !Main.npc[npcId].active)
        {
            args.Player.SendErrorMessage($"无效的NPC ID：{npcArg}，必须是一个有效的、存在的NPC数字ID。");
            return;
        }

        Vector2 center = Main.npc[npcId].Center;
        paramIndex++;

        // 解析延时（毫秒，可选）
        int delay = 0;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int delayVal) && delayVal >= 0)
        {
            delay = delayVal;
            paramIndex++;
        }

        // 解析 AI 参数（四个浮点数，可选，默认0）
        float ai0 = 0f, ai1 = 0f, ai2 = 0f, ai3 = 0f;
        if (paramIndex < args.Parameters.Count && float.TryParse(args.Parameters[paramIndex], out float ai0Val))
        {
            ai0 = ai0Val;
            paramIndex++;
        }
        if (paramIndex < args.Parameters.Count && float.TryParse(args.Parameters[paramIndex], out float ai1Val))
        {
            ai1 = ai1Val;
            paramIndex++;
        }
        if (paramIndex < args.Parameters.Count && float.TryParse(args.Parameters[paramIndex], out float ai2Val))
        {
            ai2 = ai2Val;
            paramIndex++;
        }
        if (paramIndex < args.Parameters.Count && float.TryParse(args.Parameters[paramIndex], out float ai3Val))
        {
            ai3 = ai3Val;
            paramIndex++;
        }

        // 执行弹幕生成（可能延时，所有者是指令执行者）
        ScheduleBarrage(args.Player, center, args.Player.Index, projectileId, velX, velY, count, range, offsetX, offsetY, damage, areaDamage, damageRadius, delay, ai0, ai1, ai2, ai3);
    }

    // ==================== 通用参数解析 ====================
    private bool ParseCommonParams(CommandArgs args, out int projectileId, out float velX, out float velY, out int count, out float range,
        out float offsetX, out float offsetY, out int damage, out int areaDamage, out float damageRadius, out int paramIndex)
    {
        projectileId = 0; velX = 0f; velY = 0f; count = 1; range = 0f;
        offsetX = 0f; offsetY = 0f; damage = 0; areaDamage = 0; damageRadius = 0f;
        paramIndex = 1;

        // 弹幕ID
        if (!int.TryParse(args.Parameters[0], out projectileId) || projectileId < 1 || projectileId >= Terraria.ID.ProjectileID.Count)
        {
            args.Player.SendErrorMessage("弹幕ID无效，必须是一个有效的数字！");
            return false;
        }

        // 速度X
        if (args.Parameters.Count > paramIndex && float.TryParse(args.Parameters[paramIndex], out float velXVal))
        {
            velX = velXVal;
            paramIndex++;
        }

        // 速度Y
        if (args.Parameters.Count > paramIndex && float.TryParse(args.Parameters[paramIndex], out float velYVal))
        {
            velY = velYVal;
            paramIndex++;
        }

        // 数量
        if (args.Parameters.Count > paramIndex && int.TryParse(args.Parameters[paramIndex], out int countVal) && countVal > 0)
        {
            count = countVal;
            paramIndex++;
        }

        // 范围
        if (args.Parameters.Count > paramIndex && float.TryParse(args.Parameters[paramIndex], out float rangeVal))
        {
            range = rangeVal;
            paramIndex++;
        }

        // X偏移
        if (args.Parameters.Count > paramIndex && float.TryParse(args.Parameters[paramIndex], out float offsetXVal))
        {
            offsetX = offsetXVal;
            paramIndex++;
        }

        // Y偏移
        if (args.Parameters.Count > paramIndex && float.TryParse(args.Parameters[paramIndex], out float offsetYVal))
        {
            offsetY = offsetYVal;
            paramIndex++;
        }

        // 伤害
        if (args.Parameters.Count > paramIndex && int.TryParse(args.Parameters[paramIndex], out int damageVal) && damageVal >= 0)
        {
            damage = damageVal;
            paramIndex++;
        }

        // 范围伤害
        if (args.Parameters.Count > paramIndex && int.TryParse(args.Parameters[paramIndex], out int areaDamageVal) && areaDamageVal >= 0)
        {
            areaDamage = areaDamageVal;
            paramIndex++;
        }

        // 伤害半径
        if (args.Parameters.Count > paramIndex && float.TryParse(args.Parameters[paramIndex], out float damageRadiusVal))
        {
            damageRadius = damageRadiusVal;
            paramIndex++;
        }

        return true;
    }

    // ==================== 调度弹幕生成（支持延时）====================
    private void ScheduleBarrage(TSPlayer executor, Vector2 center, int owner,
        int projectileId, float velX, float velY, int count, float range,
        float offsetX, float offsetY, int damage, int areaDamage, float damageRadius,
        int delayMs, float ai0, float ai1, float ai2, float ai3)
    {
        if (delayMs <= 0)
        {
            // 立即执行
            PerformSpawn(executor, center, owner, projectileId, velX, velY, count, range, offsetX, offsetY, damage, areaDamage, damageRadius, ai0, ai1, ai2, ai3);
        }
        else
        {
            // 异步延时后通过主线程执行
            Task.Delay(delayMs).ContinueWith(_ =>
            {
                Main.QueueMainThreadAction(() =>
                {
                    PerformSpawn(executor, center, owner, projectileId, velX, velY, count, range, offsetX, offsetY, damage, areaDamage, damageRadius, ai0, ai1, ai2, ai3);
                });
            });
        }
    }

    // ==================== 核心弹幕生成与范围伤害 ====================
    private void PerformSpawn(TSPlayer executor, Vector2 center, int owner,
        int projectileId, float velX, float velY, int count, float range,
        float offsetX, float offsetY, int damage, int areaDamage, float damageRadius,
        float ai0, float ai1, float ai2, float ai3)
    {
        int successCount = 0;
        List<int> createdProjectiles = new List<int>();
        Random rand = Random.Shared;
        Vector2 fixedOffset = new Vector2(offsetX, offsetY);

        for (int i = 0; i < count; i++)
        {
            // 随机位置偏移
            float posAngle = (float)(rand.NextDouble() * Math.PI * 2);
            float distance = (float)(rand.NextDouble() * range);
            float randomOffsetX = (float)(Math.Cos(posAngle) * distance);
            float randomOffsetY = (float)(Math.Sin(posAngle) * distance);
            Vector2 randomOffset = new Vector2(randomOffsetX, randomOffsetY);

            Vector2 spawnPos = center + fixedOffset + randomOffset;

            // 速度向量 = (velX, velY)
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
                // 设置 AI 参数
                Projectile proj = Main.projectile[projIndex];
                proj.ai[0] = ai0;
                proj.ai[1] = ai1;
                proj.ai[2] = ai2;
                proj.ai[3] = ai3;

                successCount++;
                createdProjectiles.Add(projIndex);

                // 范围伤害
                if (areaDamage > 0 && damageRadius > 0)
                {
                    // 对玩家
                    foreach (TSPlayer player in TShock.Players)
                    {
                        if (player?.Active == true)
                        {
                            float dist = Vector2.Distance(player.TPlayer.Center, spawnPos);
                            if (dist <= damageRadius)
                                player.DamagePlayer(areaDamage);
                        }
                    }

                    // 对敌对NPC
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
            }
        }

        // 同步弹幕（发送更新包，包含 AI 信息）
        foreach (int projIndex in createdProjectiles)
        {
            NetMessage.SendData((int)PacketTypes.ProjectileNew, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
        }

        // 发送结果（如果执行者还在线）
        if (executor?.Active == true)
        {
            string areaInfo = (areaDamage > 0 && damageRadius > 0) ? $"，范围伤害 {areaDamage} 半径 {damageRadius}" : "，无范围伤害";
            executor.SendSuccessMessage($"成功生成 {successCount}/{count} 个弹幕 [c/55FF55:{projectileId}]，速度({velX},{velY})，范围 {range}，偏移 ({offsetX}, {offsetY})，AI({ai0},{ai1},{ai2},{ai3}){areaInfo}");
        }
    }
}