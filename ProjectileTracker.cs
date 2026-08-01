using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;

namespace BarragePlugin
{
    public class ProjectileTracker
    {
        private readonly ConcurrentDictionary<int, PlayerProjectileStats> _stats = new();

        public void Record(int owner, int type, int damage)
        {
            if (owner < 0 || owner >= 255) return;
            _stats.GetOrAdd(owner, _ => new PlayerProjectileStats()).Record(type, damage);
        }

        public PlayerProjectileStats Get(int owner) =>
            _stats.TryGetValue(owner, out var s) ? s : new PlayerProjectileStats();

        public List<KeyValuePair<int, PlayerProjectileStats>> GetTop(int n = 5) =>
            _stats.OrderByDescending(kv => kv.Value.TotalCount).Take(n).ToList();

        public void Reset(int owner) => _stats.TryRemove(owner, out _);
    }

    public class PlayerProjectileStats
    {
        public int TotalCount { get; private set; }
        public int TotalDamage { get; private set; }
        public Dictionary<int, int> ByType { get; } = new();
        public DateTime FirstTracked { get; private set; } = DateTime.UtcNow;
        public DateTime LastTracked { get; private set; } = DateTime.UtcNow;
        private readonly object _lock = new();

        public void Record(int type, int damage)
        {
            lock (_lock)
            {
                TotalCount++; TotalDamage += damage;
                ByType.TryGetValue(type, out int c); ByType[type] = c + 1;
                LastTracked = DateTime.UtcNow;
                if (TotalCount == 1) FirstTracked = LastTracked;
            }
        }
    }
}