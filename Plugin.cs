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
    public override string Description => "通过指令以玩家或怪物为中心释放弹幕，支持速度、数量、范围、友善/敌对、伤害";
    public override Version Version => new(2026, 3, 15, 2);   // 新增伤害功能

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
            args.Player.SendErrorMessage("用法：/barrage <弹幕ID> [速度] [数量] [范围] [目标] [友善?] [伤害]");
            args.Player.SendInfoMessage("目标：玩家名、npc:<ID> 或 怪物ID");
            args.Player.SendInfoMessage("友善?：friendly/f/true/1（友善，默认） 或 hostile/h/false/0（敌对）");
            args.Player.SendInfoMessage("伤害：整数，默认0");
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

        // 5. 目标（可选，可能消耗也可能不消耗参数）
        string targetArg = "";
        if (paramIndex < args.Parameters.Count)
        {
            targetArg = args.Parameters[paramIndex];
            paramIndex++; // 消耗目标参数
        }

        // 6. 友善标志（可选，如果还有剩余参数）
        bool isFriendly = true; // 默认友善
        if (paramIndex < args.Parameters.Count)
        {
            string friendlyArg = args.Parameters[paramIndex].ToLowerInvariant();
            if (friendlyArg == "hostile" || friendlyArg == "h" || friendlyArg == "false" || friendlyArg == "0")
                isFriendly = false;
            else
                isFriendly = true; // friendly/f/true/1 或其他都视为友善
            paramIndex++;
        }

        // 7. 伤害（可选，最后一个参数）
        int damage = 0;
        if (paramIndex < args.Parameters.Count && int.TryParse(args.Parameters[paramIndex], out int damageVal) && damageVal >= 0)
        {
            damage = damageVal;
            paramIndex++;
        }

        // ------------------ 确定中心点 ------------------
        Vector2 center;
        int owner = args.Player.Index;

        if (string.IsNullOrEmpty(targetArg))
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

        for (int i = 0; i < count; i++)
        {
            // 随机位置偏移
            float angle = (float)(rand.NextDouble() * Math.PI * 2);
            float offsetX = (float)(Math.Cos(angle) * range);
            float offsetY = (float)(Math.Sin(angle) * range);
            Vector2 spawnPos = center + new Vector2(offsetX, offsetY);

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
                // 设置友善/敌对属性（覆盖默认值）
                Projectile proj = Main.projectile[projIndex];
                proj.friendly = isFriendly;
                proj.hostile = !isFriendly;

                successCount++;
                createdProjectiles.Add(projIndex);
            }
        }

        // 强制同步弹幕数据给所有客户端
        foreach (int projIndex in createdProjectiles)
        {
            NetMessage.SendData((int)PacketTypes.ProjectileNew, -1, -1, null, projIndex, 0f, 0f, 0f, 0, 0, 0);
        }

        // 发送结果
        string friendlyText = isFriendly ? "友善" : "敌对";
        args.Player.SendSuccessMessage($"成功生成 {successCount}/{count} 个{friendlyText}弹幕 [c/55FF55:{projectileId}]，伤害 {damage}，速度 {speed}，范围 {range}。");
    }
}