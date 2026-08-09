using Terraria.ID;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Microsoft.Xna.Framework;
using Terraria;
using TerrariaApi.Server;
using TShockAPI;
using TShockAPI.Hooks;

namespace BarragePlugin
{
    [ApiVersion(2, 1)]
    public class Barrage : TerrariaPlugin
    {
        public override string Name => "弹幕释放器";
        public override string Author => "淦";
        public override string Description => "配置文件驱动的弹幕系统。支持命中触发、武器弹幕作原始。";
        public override Version Version => new(2026, 8, 9, 2);

        private ConfigManager _cfg = new();
        private BarrageGenerator _gen = null!;
        private ProjectileTracker _tracker = new();

        // ★ 武器冷却：(玩家, 物品) 组合键，500ms
        private readonly ConcurrentDictionary<(int player, int item), DateTime> _weaponCd = new();
        private static readonly TimeSpan WeaponCdTime = TimeSpan.FromMilliseconds(500);

        // 召唤物
        private readonly ConcurrentDictionary<int, SummonCooldownTracker> _summonCd = new();
        private readonly ConcurrentDictionary<int, int> _seqIdx = new();
        private readonly Dictionary<int, List<Projectile>> _minions = new();
        private List<TSPlayer> _players = new();

        private int _projCounter;
        private DateTime _counterReset = DateTime.UtcNow;
        private const int MaxProjPerSec = 100;

        private FileSystemWatcher? _watcher;
        private System.Timers.Timer? _reloadTimer;
        private volatile bool _reloading;
        private readonly object _reloadLock = new();

        public Barrage(Main game) : base(game) { }

        public override void Initialize()
        {
            _cfg.LoadAll();
            _gen = new BarrageGenerator(_tracker);
            StartWatcher();

            Commands.ChatCommands.Add(new Command("barrage.use", ReloadCmd, "reload") { HelpText = "重载所有配置文件" });
            Commands.ChatCommands.Add(new Command("barrage.use", TrackCmd, "btrack") { HelpText = "/btrack [玩家|top|reset]" });
            Commands.ChatCommands.Add(new Command("barrage.use", HelpCmd, "bhelp") { HelpText = "帮助" });

            GetDataHandlers.NewProjectile += OnWeaponFire;
            ServerApi.Hooks.GameUpdate.Register(this, OnUpdate);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                StopWatcher();
                GetDataHandlers.NewProjectile -= OnWeaponFire;
                ServerApi.Hooks.GameUpdate.Deregister(this, OnUpdate);
            }
            base.Dispose(disposing);
        }

        #region 热重载（★ 改进：防抖 + 重试 + 详细日志）
private void StartWatcher()
{
    try
    {
        string dir = Path.Combine("tshock", "BarragePlugin");
        Directory.CreateDirectory(dir);

        _watcher = new FileSystemWatcher(dir, "*.json")
        {
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size,
            EnableRaisingEvents = true
        };
        _watcher.Changed += OnFileChange;
        _watcher.Created += OnFileChange;
        _watcher.Renamed += OnFileChange; // ★ 某些编辑器用重命名实现原子写入
        _watcher.Error += (_, e) =>
        {
            TShock.Log.ConsoleWarn($"[弹幕] 文件监控错误: {e.GetException().Message}");
        };

        _reloadTimer = new System.Timers.Timer(500) { AutoReset = false };
        _reloadTimer.Elapsed += (_, _) =>
        {
            if (_reloading) return;
            lock (_reloadLock)
            {
                if (_reloading) return;
                _reloading = true;
                Main.QueueMainThreadAction(() =>
                {
                    try
                    {
                        if (_watcher != null) _watcher.EnableRaisingEvents = false;

                        // ★ 短暂延迟确保文件写入完毕
                        Thread.Sleep(50);

                        _cfg.LoadAll();
                        _gen = new BarrageGenerator(_tracker);
                        TShock.Log.ConsoleInfo("[弹幕] ✅ 配置已自动重载");
                    }
                    catch (Exception ex)
                    {
                        TShock.Log.ConsoleError($"[弹幕] ❌ 热重载失败: {ex.Message}");
                    }
                    finally
                    {
                        if (_watcher != null) _watcher.EnableRaisingEvents = true;
                        _reloading = false;
                    }
                });
            }
        };
        TShock.Log.ConsoleInfo("[弹幕] 热重载已启动，监控配置文件变更...");
    }
    catch (Exception ex) { TShock.Log.ConsoleWarn($"[弹幕] 热重载不可用: {ex.Message}"); }
}

private void OnFileChange(object s, FileSystemEventArgs e)
{
    // ★ 防抖：每次文件变更重置定时器，500ms 内无新变更才触发重载
    if (!_reloading)
    {
        _reloadTimer?.Stop();
        _reloadTimer?.Start();
    }
}
#endregion
        private void StopWatcher() { _reloadTimer?.Dispose(); _watcher?.Dispose(); }

        #region 命令
        private void HelpCmd(CommandArgs a) => a.Player.SendInfoMessage(
            "[弹幕插件] 配置文件驱动。/reload 重载 /btrack 统计 /bhelp 帮助");
        private void ReloadCmd(CommandArgs a)
        {
            try { _cfg.LoadAll(); _gen = new BarrageGenerator(_tracker); a.Player.SendSuccessMessage("已重载。"); }
            catch (Exception ex) { a.Player.SendErrorMessage($"失败: {ex.Message}"); }
        }
        private void TrackCmd(CommandArgs a)
        {
            if (a.Parameters.Count == 0) { ShowStats(a.Player, a.Player); return; }
            switch (a.Parameters[0].ToLower())
            {
                case "top":
                    var top = _tracker.GetTop(5);
                    a.Player.SendInfoMessage(top.Count == 0 ? "暂无数据" : "Top 5:");
                    int r = 1;
                    foreach (var kv in top)
                        a.Player.SendInfoMessage($"  {r++}. {TShock.Players.FirstOrDefault(p => p?.Index == kv.Key)?.Name ?? $"离线({kv.Key})"} → {kv.Value.TotalCount}发");
                    break;
                case "reset": _tracker.Reset(a.Player.Index); a.Player.SendSuccessMessage("已重置"); break;
                default:
                    if (!a.Player.HasPermission("barrage.track.others")) { a.Player.SendErrorMessage("无权"); return; }
                    var pl = TSPlayer.FindByNameOrID(a.Parameters[0]);
                    if (pl.Count != 1) { a.Player.SendErrorMessage("未找到"); return; }
                    ShowStats(a.Player, pl[0]); break;
            }
        }
        private void ShowStats(TSPlayer viewer, TSPlayer target)
        {
            var s = _tracker.Get(target.Index);
            viewer.SendInfoMessage(s.TotalCount == 0
                ? $"{target.Name} 暂无统计"
                : $"[{target.Name}] 总数:{s.TotalCount} 伤害:{s.TotalDamage}");
        }
        #endregion

        #region 武器效果（★ 多层过滤：钩爪 + 召唤物 + 杂项弹幕）
private void OnWeaponFire(object? s, GetDataHandlers.NewProjectileEventArgs e)
{
    if (e.Player == null || !e.Player.Active) return;

    // ★ 第一层：跳过插件自己生成的弹幕，防止递归触发
    if (e.Index >= 0 && _gen.IsPluginProjectile(e.Index)) return;

    int item = e.Player.TPlayer.HeldItem?.type ?? 0;
    if (item <= 0) return;
    var fx = _cfg.Weapons.Get(item);
    if (fx == null) return;

    var pre = _cfg.Presets.Get(fx.预设名);
    if (pre == null) return;

    // ★★★ 第二层：排除钩爪弹幕 ★★★
    // 使用 grapCount 判断玩家是否正在使用钩爪（不依赖弹幕 aiStyle 初始化时机）
    if (e.Player.TPlayer.grapCount > 0)
        return;

    // 兜底：若弹幕已初始化，再检查一次 aiStyle
    if (e.Index >= 0 && e.Index < Main.maxProjectiles)
    {
        var proj = Main.projectile[e.Index];
        // aiStyle == 7 是钩爪；ProjAIStyleID.Hook 在泰拉瑞亚中就是 7
        if (proj.active && proj.aiStyle == 7)
            return;
    }

    // ★★★ 第三层：排除非手持物品发射的弹幕（召唤物AI攻击弹幕等）★★★
    int heldItemShoot = e.Player.TPlayer.HeldItem?.shoot ?? 0;
    if (heldItemShoot > 0 && e.Type != heldItemShoot)
        return;

    // ★★★ 第四层：若武器本身不发射弹幕（shoot == 0），
    // 则任何非插件生成的 NewProjectile 事件都不是手持物品引起的，
    // 直接跳过，防止召唤物/环境弹幕误触发。
    if (heldItemShoot == 0)
        return;

    var now = DateTime.UtcNow;
    var key = (e.Player.Index, item);

    // ═══════════════════════════════════════
    // 分支一：武器弹幕作原始模式
    // ═══════════════════════════════════════
    if (fx.武器弹幕作原始)
    {
        _gen.TrackWeaponProjectile(e.Index, e.Player.Index, pre, fx.自动瞄准);

        if (!_weaponCd.TryGetValue(key, out var last) || (now - last) >= WeaponCdTime)
        {
            _weaponCd[key] = now;
            var projPos = e.Index >= 0 && e.Index < Main.maxProjectiles
                ? Main.projectile[e.Index].Center
                : e.Player.TPlayer.Center;
            _gen.TriggerSplit(projPos, e.Player.Index, pre, fx.自动瞄准, e.Player);
        }
        return;
    }

    // ═══════════════════════════════════════
    // 分支二：传统模式（插件生成合成弹幕）
    // ═══════════════════════════════════════
    if (_weaponCd.TryGetValue(key, out var last2) && (now - last2) < WeaponCdTime) return;
    if (Random.Shared.NextDouble() > fx.触发概率) return;

    Vector2 c = e.Player.TPlayer.Center + new Vector2(fx.偏移X, fx.偏移Y);
    if (fx.需要敌怪 && BarrageGenerator.FindBestTarget(c) == -1) return;

    _weaponCd[key] = now;
    _gen.FirePreset(c, e.Player.Index, pre, fx.自动瞄准, e.Player);
}
#endregion

        #region 召唤物
        private void OnUpdate(EventArgs _)
        {
            var s = _cfg.Summons.Settings;

            // ★ 每帧检查命中触发
            _gen.UpdateTrackedProjectiles();

            if (!s.启用) return;
            if ((DateTime.UtcNow - _counterReset).TotalSeconds >= 1) { _projCounter = 0; _counterReset = DateTime.UtcNow; }
            if (Main.GameUpdateCount % 10 == 0) { _players = TShock.Players.Where(p => p?.Active == true).ToList(); RebuildCacheAndCleanup(); }

            int n = 0;
            foreach (var pl in _players)
            {
                if (!_minions.TryGetValue(pl.Index, out var list)) continue;
                foreach (var proj in list)
                {
                    if (_projCounter >= MaxProjPerSec) return;
                    if (!proj.active) continue;
                    var e = _cfg.Summons.GetEntry(proj.type);
                    if (e == null) continue;
                    FireMinion(pl.Index, proj, e);
                    if (++n >= 20) return;
                }
            }
        }

        private void RebuildCacheAndCleanup()
        {
            var activeIds = new HashSet<int>();
            _minions.Clear();
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                var p = Main.projectile[i];
                if (!p.active || (!p.minion && !p.sentry)) continue;
                if (p.owner < 0 || p.owner >= Main.maxPlayers) continue;
                if (!_minions.ContainsKey(p.owner)) _minions[p.owner] = new List<Projectile>();
                _minions[p.owner].Add(p);
                activeIds.Add(p.whoAmI);
            }
            foreach (var kv in _summonCd)
            {
                if (!_minions.ContainsKey(kv.Key)) continue;
                kv.Value.RemoveAll(id => !activeIds.Contains(id));
            }
            foreach (var kv in _seqIdx)
            {
                if (!activeIds.Contains(kv.Key)) _seqIdx.TryRemove(kv.Key, out _);
            }
        }

        private void FireMinion(int owner, Projectile proj, SummonEntry entry)
        {
            if (entry.弹幕列表.Count == 0) return;
            var cd = _summonCd.GetOrAdd(owner, _ => new SummonCooldownTracker());
            if (cd.上次发射时间.TryGetValue(proj.whoAmI, out var last) &&
                (DateTime.UtcNow - last).TotalMilliseconds < entry.发射间隔毫秒) return;

            int tgt = FindBestTargetForMinion(proj);
            if (tgt < 0) return;
            var npc = Main.npc[tgt];

            ProjectileEntry sel;
            if (entry.发射模式 == FireMode.Sequential)
            {
                int si = _seqIdx.GetOrAdd(proj.whoAmI, 0) % entry.弹幕列表.Count;
                sel = entry.弹幕列表[si];
                _seqIdx[proj.whoAmI] = (si + 1) % entry.弹幕列表.Count;
            }
            else
            {
                double totalWeight = entry.弹幕列表.Sum(x => x.概率权重);
                double roll = Random.Shared.NextDouble() * totalWeight;
                double acc = 0;
                sel = entry.弹幕列表.First(x => { acc += x.概率权重; return roll <= acc; });
            }

            _gen.FireSummonProjectile(proj.Center, npc, owner,
                sel.弹幕ID, sel.伤害, sel.速度, sel.持续时间帧, entry.自动瞄准);
            cd.上次发射时间[proj.whoAmI] = DateTime.UtcNow;
            Interlocked.Increment(ref _projCounter);
        }

        /// <summary>
        /// ★ 为召唤物寻找最佳目标（包括假人）
        /// </summary>
        private static int FindBestTargetForMinion(Projectile proj)
        {
            // 优先使用 AI 内目标
            for (int i = 0; i < proj.ai.Length; i += 2)
            {
                if (i + 1 < proj.ai.Length && proj.ai[i] >= 0 && proj.ai[i] < Main.maxNPCs)
                {
                    var n = Main.npc[(int)proj.ai[i]];
                    if (n.active && !n.immortal && !n.dontTakeDamage && n.life > 0)
                    {
                        // ★ 假人是友好的但可攻击
                        if (!n.friendly || n.type == NPCID.TargetDummy)
                            return (int)proj.ai[i];
                    }
                }
            }
            // 其次附近搜索
            int nearest = -1;
            float bestDist = 800f;
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                var n = Main.npc[i];
                if (!n.active || n.immortal || n.dontTakeDamage || n.life <= 0) continue;
                // ★ 假人判断
                if (n.friendly && n.type != NPCID.TargetDummy) continue;

                float d = Vector2.Distance(proj.Center, n.Center);
                if (d < bestDist) { bestDist = d; nearest = i; }
            }
            return nearest;
        }
        #endregion
    }
}