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
        public override string Description => "配置文件驱动的弹幕系统。武器触发、召唤物自动攻击、分裂弹幕、自动瞄准。";
        public override Version Version => new(2026, 8, 1, 1);

        private ConfigManager _cfg = new();
        private BarrageGenerator _gen = null!;
        private ProjectileTracker _tracker = new();

        // 武器冷却
        private readonly ConcurrentDictionary<int, DateTime> _weaponCd = new();
        private static readonly TimeSpan WeaponCdTime = TimeSpan.FromMilliseconds(200);

        // 召唤物
        private readonly ConcurrentDictionary<int, SummonCooldownTracker> _summonCd = new();
        private readonly ConcurrentDictionary<int, int> _seqIdx = new(); // 顺序索引
        private readonly Dictionary<int, List<Projectile>> _minions = new(); // 缓存，仅主线程访问
        private List<TSPlayer> _players = new();

        // 速率限制
        private int _projCounter;
        private DateTime _counterReset = DateTime.UtcNow;
        private const int MaxProjPerSec = 100;

        // 热重载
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

        #region 热重载（修正逻辑，添加锁避免重入）
        private void StartWatcher()
        {
            try
            {
                string dir = Path.Combine("tshock", "BarragePlugin");
                Directory.CreateDirectory(dir);
                _watcher = new FileSystemWatcher(dir, "*.json") { NotifyFilter = NotifyFilters.LastWrite, EnableRaisingEvents = true };
                _watcher.Changed += OnFileChange;
                _watcher.Created += OnFileChange;
                _reloadTimer = new System.Timers.Timer(500) { AutoReset = false };
                _reloadTimer.Elapsed += (_, _) =>
                {
                    if (_reloading) return;
                    lock (_reloadLock) // 防止并发重载
                    {
                        if (_reloading) return;
                        _reloading = true;
                        Main.QueueMainThreadAction(() =>
                        {
                            try
                            {
                                if (_watcher != null) _watcher.EnableRaisingEvents = false;
                                _cfg.LoadAll();
                                _gen = new BarrageGenerator(_tracker);
                                TShock.Log.ConsoleInfo("[弹幕] 配置已自动重载");
                            }
                            catch (Exception ex) { TShock.Log.ConsoleError($"[弹幕] 重载失败: {ex.Message}"); }
                            finally
                            {
                                if (_watcher != null) _watcher.EnableRaisingEvents = true;
                                _reloading = false;
                            }
                        });
                    }
                };
            }
            catch (Exception ex) { TShock.Log.ConsoleWarn($"[弹幕] 热重载不可用: {ex.Message}"); }
        }

        private void OnFileChange(object s, FileSystemEventArgs e)
        {
            if (!_reloading) { _reloadTimer?.Stop(); _reloadTimer?.Start(); }
        }

        private void StopWatcher()
        {
            _reloadTimer?.Dispose();
            _watcher?.Dispose();
        }
        #endregion

        #region 命令
        private void HelpCmd(CommandArgs a) => a.Player.SendInfoMessage(
            "[弹幕插件] 本插件由配置文件驱动，无需手动指令。\n"
            + "/reload — 重载配置（修改 JSON 后自动热重载）\n"
            + "/btrack — 弹幕统计\n"
            + "/bhelp — 本帮助");

        private void ReloadCmd(CommandArgs a)
        {
            try
            {
                _cfg.LoadAll();
                _gen = new BarrageGenerator(_tracker);
                a.Player.SendSuccessMessage("已重载。");
            }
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
                case "reset":
                    _tracker.Reset(a.Player.Index); a.Player.SendSuccessMessage("已重置"); break;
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

        #region 武器效果（添加需要敌怪判断，已使用更好的目标查找）
        private void OnWeaponFire(object? s, GetDataHandlers.NewProjectileEventArgs e)
        {
            if (e.Player == null || !e.Player.Active) return;
            int item = e.Player.TPlayer.HeldItem?.type ?? 0;
            if (item <= 0) return;
            var fx = _cfg.Weapons.Get(item);
            if (fx == null) return;

            // 武器冷却
            var now = DateTime.UtcNow;
            if (_weaponCd.TryGetValue(e.Player.Index, out var last) && (now - last) < WeaponCdTime) return;

            if (Random.Shared.NextDouble() > fx.触发概率) return;
            var pre = _cfg.Presets.Get(fx.预设名);
            if (pre == null) return;

            Vector2 c = e.Player.TPlayer.Center + new Vector2(fx.偏移X, fx.偏移Y);

            // 需要敌怪检查：使用 FindBestTarget（忽略玩家参数）
            if (fx.需要敌怪 && BarrageGenerator.FindBestTarget(c) == -1)
                return;

            _weaponCd[e.Player.Index] = now;
            _gen.FirePreset(c, e.Player.Index, pre, fx.自动瞄准, e.Player);
        }
        #endregion

        #region 召唤物（修复缓存泄漏，清理无效条目）
        private void OnUpdate(EventArgs _)
        {
            var s = _cfg.Summons.Settings;
            if (!s.启用) return;

            // 速率重置
            if ((DateTime.UtcNow - _counterReset).TotalSeconds >= 1)
            {
                _projCounter = 0;
                _counterReset = DateTime.UtcNow;
            }

            // 每 10 帧更新玩家列表和缓存
            if (Main.GameUpdateCount % 10 == 0)
            {
                _players = TShock.Players.Where(p => p?.Active == true).ToList();
                RebuildCacheAndCleanup();
            }

            int handled = 0;
            foreach (var pl in _players)
            {
                if (!_minions.TryGetValue(pl.Index, out var list)) continue;
                foreach (var proj in list)
                {
                    if (_projCounter >= MaxProjPerSec) return;
                    if (!proj.active) continue;
                    var entry = _cfg.Summons.GetEntry(proj.type);
                    if (entry == null) continue;
                    FireMinion(pl.Index, proj, entry);
                    if (++handled >= 20) return;
                }
            }
        }

        /// <summary>
        /// 重建召唤物缓存，并清理过期的冷却/顺序条目
        /// </summary>
        private void RebuildCacheAndCleanup()
        {
            var activeIds = new HashSet<int>();
            _minions.Clear();
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                var p = Main.projectile[i];
                if (!p.active || (!p.minion && !p.sentry)) continue;
                if (p.owner < 0 || p.owner >= Main.maxPlayers) continue;
                if (!_minions.ContainsKey(p.owner))
                    _minions[p.owner] = new List<Projectile>();
                _minions[p.owner].Add(p);
                activeIds.Add(p.whoAmI);
            }

            // 清理冷却字典中已不存在的召唤物条目
            foreach (var kv in _summonCd)
            {
                if (!_minions.ContainsKey(kv.Key)) continue;
                // ✅ 调用 SummonCooldownTracker 上的 RemoveAll，而非 Dictionary 的
                kv.Value.RemoveAll(id => !activeIds.Contains(id));
            }

            // 清理顺序索引中已不存在的召唤物条目
            foreach (var kv in _seqIdx)
            {
                if (!activeIds.Contains(kv.Key))
                    _seqIdx.TryRemove(kv.Key, out _);
            }
        }

        private void FireMinion(int owner, Projectile proj, SummonEntry entry)
        {
            if (entry.弹幕列表.Count == 0) return;
            var cd = _summonCd.GetOrAdd(owner, _ => new SummonCooldownTracker());

            if (cd.上次发射时间.TryGetValue(proj.whoAmI, out var last) &&
                (DateTime.UtcNow - last).TotalMilliseconds < entry.发射间隔毫秒)
                return;

            // 寻找目标（使用改进版，排除不可攻击目标）
            int tgt = FindBestTargetForMinion(proj);
            if (tgt < 0) return;
            var npc = Main.npc[tgt];

            // 选择弹幕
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
                sel = entry.弹幕列表.First(x =>
                {
                    acc += x.概率权重;
                    return roll <= acc;
                });
            }

            _gen.FireSummonProjectile(proj.Center, npc, owner,
                sel.弹幕ID, sel.伤害, sel.速度, sel.持续时间帧, entry.自动瞄准);

            cd.上次发射时间[proj.whoAmI] = DateTime.UtcNow;
            Interlocked.Increment(ref _projCounter);
        }

        /// <summary>
        /// 为召唤物寻找最佳目标，排除友善/无敌/不可伤害单位
        /// </summary>
        private static int FindBestTargetForMinion(Projectile proj)
        {
            // 优先使用AI内目标
            for (int i = 0; i < proj.ai.Length; i += 2)
            {
                if (i + 1 < proj.ai.Length && proj.ai[i] >= 0 && proj.ai[i] < Main.maxNPCs)
                {
                    var n = Main.npc[(int)proj.ai[i]];
                    if (n.active && !n.friendly && !n.immortal && !n.dontTakeDamage && n.life > 0)
                        return (int)proj.ai[i];
                }
            }
            // 其次附近搜索
            int nearest = -1;
            float bestDist = 800f;
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                var n = Main.npc[i];
                if (!n.active || n.friendly || n.immortal || n.dontTakeDamage || n.life <= 0) continue;
                float d = Vector2.Distance(proj.Center, n.Center);
                if (d < bestDist) { bestDist = d; nearest = i; }
            }
            return nearest;
        }
        #endregion
    }
}