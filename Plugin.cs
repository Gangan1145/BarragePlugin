using System.Reflection;
using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using TerrariaApi.Server;
using TShockAPI;
using Microsoft.Xna.Framework;
using Terraria.DataStructures;
using System.Linq;

namespace BarragePlugin;

[ApiVersion(2, 1)]
public class Barrage : TerrariaPlugin
{
    public override string Name => "弹幕释放器";
    public override string Author => "淦";
    public override string Description => "通过指令以玩家或怪物为中心释放弹幕，支持速度、数量、范围、XY偏移、伤害";
    public override Version Version => new(2026, 3, 15, 4);   // 新增 XY 偏移功能

    public Barrage(Main game) : base(game)
    {
    }

    public override void Initialize()
    {
        Commands.ChatCommands.Add(new Command("barrage.use", BarrageCommand, "barrage", "弹幕"));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Commands.ChatCommands.RemoveAll(c => c.CommandDelegate == BarrageCommand);
        }
        base.Dispose(disposing);
    }

    private void BarrageCommand(CommandArgs args)
    {
        if (args.Parameters.Count < 1)
        {
            args.Player.SendErrorMessage("用法：/barrage <弹幕ID> [速度] [数量] [范围] [目标] [X偏移] [Y偏移] [伤害]");
            args.Player.SendInfoMessage("目标：玩家名、self/me（自己）、npc:<ID> 或 怪物ID");
            args.Player.SendInfoMessage("X/Y偏移：浮点数，相对于目标中心的偏移量（默认0）");
            args.Player.SendInfoMessage("伤害：整数，默认0（若指定伤害必须同时指定目标及偏移占位）");
            return;
        }

        // ------------------ 参数解析 ------------------
        // 1. 弹幕ID
        if (!int.TryParse(args.Parameters[0], out int projectileId) || projectileId < 1 || projectileId >= Terraria.ID.ProjectileID.Count)
        {
            args.Player.SendErrorMessage("弹幕ID无效，必须是一个有效的数字！");
            return;
        }

        int paramIndex = 1;

        // 2. 速度（可选）
        float speed = 0f;
        if (args.Parameters.Count > paramIndex && float.TryParse(args.Parameters[paramIndex], out float speedVal))
        {
            speed = speedVal;
            paramIndex++;
        }

        // 3. 数量（可选）
        int count = 1;
        if (args.Parameters.Count > paramIndex && int.TryParse(args.Parameters[paramIndex], out int countVal) && countVal > 0)
        {
            count = countVal;
            paramIndex++;
        }

        // 4. 范围（可选）
        float range = 0f;
        if (args.Parameters.Count > paramIndex && float.TryParse(args.Parameters[paramIndex], out float rangeVal))
        {
            range = rangeVal;
            paramIndex++;
        }

        // 5. 目标（可选，但如果要指定偏移或伤害则必须提供，可用 "self" 表示自己）
        string targetArg = "";
        if (paramIndex < args.Parameters.Count)
        {
            targetArg = args.Parameters[paramIndex];
            paramIndex++; // 消耗目标参数
        }

        // 6. X偏移（可选）
        float offsetX = 0f;
        if (paramIndex < args.Parameters.Count && float.TryParse(args.Parameters[paramIndex], out float offsetXVal))
        {
            offsetX = offsetXVal;
            paramIndex++;
        }

        // 7. Y偏移（可选）
        float offsetY = 0f;
        if (paramIndex < args.Parameters.Count && float.TryParse(args.Parameters[paramIndex], out float offsetYVal))
        {
            offsetY = offsetYVal;
            paramIndex++;
        }

        // 8. 伤害（可选）
        int damage = 0;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int damageVal) && damageVal >= 0)
        {
            damage = damageVal;
            paramIndex++;
        }

        // ------------------ 确定中心点 ------------------
        Vector2 center;
        int owner = args.Player.Index;

        if (string.IsNullOrEmpty(targetArg) || 
            targetArg.Equals("self", StringComparison.OrdinalIgnoreCase) || 
            targetArg.Equals("me", StringComparison.OrdinalIgnoreCase))
        {
            // 以自己为中心
            center = args.Player.TPlayer.Center;
        }
        else if (targetArg.StartsWith("npc:", StringComparison.OrdinalIgnoreCase))
        {
            // 以指定ID的NPC为中心
            string npcIdStr = targetArg.Substring(4);
            if (!int.TryParse(npcIdStr, out int npcId) || npcId < 0 || npcId >= Main.maxNPCs || !Main.npc[npcId].active)
            {
                args.Player.SendErrorMessage($"NPC ID {npcIdStr} 无效或不存在。");
                return;
            }
            center = Main.npc[npcId].Center;
        }
        else if (int.TryParse(targetArg, out int npcId2) && npcId2 >= 0 && npcId2 < Main.maxNPCs && Main.npc[npcId2].active)
        {
            // 直接输入数字作为NPC ID
            center = Main.npc[npcId2].Center;
        }
        else
        {
            // 按玩家名解析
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

        // ------------------ 生成弹幕 ------------------
        int successCount = 0;
        List<int> createdProjectiles = new List<int>();
        Random rand = Random.Shared;

        // 固定偏移向量
        Vector2 fixedOffset = new Vector2(offsetX, offsetY);

        for (int i = 0; i < count; i++)
        {
            // 随机位置偏移（范围半径内随机角度和距离）
            float angle = (float)(rand.NextDouble() * Math.PI * 2);
            float distance = (float)(rand.NextDouble() * range);
            float randomOffsetX = (float)(Math.Cos(angle) * distance);
            float randomOffsetY = (float)(Math.Sin(angle) * distance);
            Vector2 randomOffset = new Vector2(randomOffsetX, randomOffsetY);

            // 最终生成位置 = 中心 + 固定偏移 + 随机偏移
            Vector2 spawnPos = center + fixedOffset + randomOffset;

            // 随机速度方向
            float speedAngle = (float)(rand.NextDouble() * Math.PI * 2);
            Vector2 velocity = new Vector2((float)Math.Cos(speedAngle), (float)Math.Sin(speedAngle)) * speed;

            int projIndex = Projectile.NewProjectile(
                new EntitySource_WorldEvent(),
                spawnPos.X, spawnPos.Y,
                velocity.X, velocity.Y,
                projectileId,
                damage,   // 传入伤害值
                0f,       // 击退
                owner
            );

            if (projIndex >= 0 && projIndex < Main.maxProjectiles)
            {
                successCount++;
                createdProjectiles.Add(projIndex);
            }
        }

        // 发送弹幕创建包（默认属性）
        foreach (int projIndex in createdProjectiles)
        {
            NetMessage.SendData((int)PacketTypes.ProjectileNew, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
        }

        // 发送结果
        args.Player.SendSuccessMessage($"成功生成 {successCount}/{count} 个弹幕 [c/55FF55:{projectileId}]，伤害 {damage}，速度 {speed}，范围 {range}，偏移 ({offsetX}, {offsetY})");
    }
}