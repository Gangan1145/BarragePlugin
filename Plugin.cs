using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
        private readonly Dictionary<int, DateTime> _weaponCd = new();
        private static readonly TimeSpan WeaponCdTime = TimeSpan.FromMilliseconds(200);

        // 召唤物
        private readonly Dictionary<int, SummonCooldownTracker> _summonCd = new();
        private List<TSPlayer> _players = new();
        private Dictionary<int, List<Projectile>> _minions = new();
        private int _projCounter;
        private DateTime _counterReset = DateTime.UtcNow;
        private const int MaxProjPerSec = 100;
        private static int _diagCounter2; // 召唤物诊断计数器
        private readonly Dictionary<int, int> _seqIdx = new();

        // 热重载
        private FileSystemWatcher? _watcher;
        private System.Timers.Timer? _timer;
        private volatile bool _reloading;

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

        #region 热重载

        private void StartWatcher()
        {
            try
            {
                string d = Path.Combine("tshock", "BarragePlugin");
                Directory.CreateDirectory(d);
                _watcher = new FileSystemWatcher(d, "*.json") { NotifyFilter = NotifyFilters.LastWrite, EnableRaisingEvents = true };
                _watcher.Changed += OnFileChange; _watcher.Created += OnFileChange;
                _timer = new System.Timers.Timer(500) { AutoReset = false };
                _timer.Elapsed += (_, _) =>
                {
                    if (_reloading) return; _reloading = true;
                    Main.QueueMainThreadAction(() =>
                    {
                        try
                        {
                            if (_watcher != null) _watcher.EnableRaisingEvents = false;
                            _cfg.LoadAll(); _gen = new BarrageGenerator(_tracker);
                            TShock.Log.ConsoleInfo("[弹幕] 配置已自动重载");
                        }
                        catch (Exception ex) { TShock.Log.ConsoleError($"[弹幕] 重载失败: {ex.Message}"); }
                        finally { if (_watcher != null) _watcher.EnableRaisingEvents = true; _reloading = false; }
                    });
                };
            }
            catch (Exception ex) { TShock.Log.ConsoleWarn($"[弹幕] 热重载不可用: {ex.Message}"); }
        }

        private void OnFileChange(object s, FileSystemEventArgs e) { if (!_reloading) { _timer?.Stop(); _timer?.Start(); } }

        private void StopWatcher() { _timer?.Dispose(); _watcher?.Dispose(); }

        #endregion

        #region 命令

        private void HelpCmd(CommandArgs a) => a.Player.SendInfoMessage(
            "[弹幕插件] 本插件由配置文件驱动，无需手动指令。\n"
            + "/reload — 重载配置（修改 JSON 后自动热重载）\n"
            + "/btrack — 弹幕统计\n"
            + "/bhelp — 本帮助");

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

        #region 武器效果

        private void OnWeaponFire(object? s, GetDataHandlers.NewProjectileEventArgs e)
        {
            if (e.Player == null || !e.Player.Active) return;
            int item = e.Player.TPlayer.HeldItem?.type ?? 0;
            if (item <= 0) return;
            var fx = _cfg.Weapons.Get(item);
            if (fx == null) return;
            if (_weaponCd.TryGetValue(e.Player.Index, out var t) && DateTime.UtcNow - t < WeaponCdTime) return;
            if (Random.Shared.NextDouble() > fx.触发概率) return;
            var pre = _cfg.Presets.Get(fx.预设名);
            if (pre == null) return;

            Vector2 c = e.Player.TPlayer.Center + new Vector2(fx.偏移X, fx.偏移Y);

            // ★ 新增：需要敌怪开关 ★
            if (fx.需要敌怪 && BarrageGenerator.FindBestTarget(c, e.Player, fx.索敌范围) == -1)
            {
                // 附近没有敌怪，跳过发射
                return;
            }

            _weaponCd[e.Player.Index] = DateTime.UtcNow;
            _gen.FirePreset(c, e.Player.Index, pre, fx.自动瞄准, e.Player);
        }

        #endregion

        #region 召唤物

        private void OnUpdate(EventArgs _)
        {
            var s = _cfg.Summons.Settings;
            if (!s.启用) return;

            if ((DateTime.UtcNow - _counterReset).TotalSeconds >= 1) { _projCounter = 0; _counterReset = DateTime.UtcNow; }
            if (Main.GameUpdateCount % 10 == 0) { _players = TShock.Players.Where(p => p?.Active == true).ToList(); RebuildCache(); }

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

        private void RebuildCache()
        {
            var ids = new HashSet<int>();
            foreach (var l in _minions.Values) foreach (var p in l) if (p.active) ids.Add(p.whoAmI);
            foreach (var k in _seqIdx.Keys.ToList()) if (!ids.Contains(k)) _seqIdx.Remove(k);
            _minions.Clear();
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                var p = Main.projectile[i];
                if (!p.active || (!p.minion && !p.sentry)) continue;
                if (p.owner < 0 || p.owner >= Main.maxPlayers) continue;
                if (!_minions.ContainsKey(p.owner)) _minions[p.owner] = new();
                _minions[p.owner].Add(p);
            }
        }

        private void FireMinion(int owner, Projectile proj, SummonEntry entry)
        {
            if (entry.弹幕列表.Count == 0) return;
            if (!_summonCd.TryGetValue(owner, out var cd)) { cd = new(); _summonCd[owner] = cd; }
            if (cd.上次发射时间.TryGetValue(proj.whoAmI, out var t) &&
                (DateTime.UtcNow - t).TotalMilliseconds < entry.发射间隔毫秒) return;

            // 找目标
            int tgt = FindTarget(proj);
            if (tgt < 0)
            {
                // ★ 诊断：找不到目标
                if (++_diagCounter2 % 120 == 0)
                    TShock.Log.ConsoleWarn(
                        $"[召唤物] 召唤物#{proj.whoAmI}(type={proj.type}) "
                        + $"位置=({proj.Center.X:F0},{proj.Center.Y:F0}) 找不到目标！");
                return;
            }
            var npc = Main.npc[tgt];

            // ★ 诊断：找到目标
            if (++_diagCounter2 % 60 == 0)
                TShock.Log.ConsoleInfo(
                    $"[召唤物] 召唤物#{proj.whoAmI} → 目标=#{tgt}({npc.TypeName}) "
                    + $"距离={Vector2.Distance(proj.Center, npc.Center):F0} "
                    + $"自动瞄准={entry.自动瞄准}");

            // 选弹幕
            ProjectileEntry sel;
            if (entry.发射模式 == FireMode.Sequential)
            {
                if (!_seqIdx.TryGetValue(proj.whoAmI, out int si)) si = 0;
                sel = entry.弹幕列表[si];
                _seqIdx[proj.whoAmI] = (si + 1) % entry.弹幕列表.Count;
            }
            else
            {
                double tw = entry.弹幕列表.Sum(x => x.概率权重), roll = Random.Shared.NextDouble() * tw, acc = 0;
                sel = entry.弹幕列表.First(x => { acc += x.概率权重; return roll <= acc; });
            }

            _gen.FireSummonProjectile(proj.Center, npc, owner,
                sel.弹幕ID, sel.伤害, sel.速度, sel.持续时间帧, entry.自动瞄准);

            cd.上次发射时间[proj.whoAmI] = DateTime.UtcNow;
            _projCounter++;
        }

        private int FindTarget(Projectile proj)
        {
            for (int i = 0; i < proj.ai.Length; i += 2)
                if (i + 1 < proj.ai.Length && proj.ai[i] >= 0 && proj.ai[i] < Main.maxNPCs)
                {
                    var n = Main.npc[(int)proj.ai[i]];
                    if (n.active && !n.friendly && !n.immortal && !n.dontTakeDamage) return (int)proj.ai[i];
                }
            int near = -1; float nd = 800f;
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                var n = Main.npc[i];
                if (!n.active || n.friendly || n.immortal || n.dontTakeDamage) continue;
                float d = Vector2.Distance(proj.Center, n.Center);
                if (d < nd) { nd = d; near = i; }
            }
            return near;
        }

        #endregion
    }
}