using System.Collections.Generic;
using Newtonsoft.Json;

namespace BarragePlugin
{
    // ── 弹幕预设 ──
    public class OriginalProjectile
    {
        [JsonProperty("弹幕ID")] public int 弹幕ID { get; set; } = 1;
        [JsonProperty("速度X")] public float 速度X { get; set; }
        [JsonProperty("速度Y")] public float 速度Y { get; set; }
        [JsonProperty("数量")] public int 数量 { get; set; } = 1;
        [JsonProperty("散布范围")] public float 散布范围 { get; set; }
        [JsonProperty("X轴偏移")] public float X轴偏移 { get; set; }
        [JsonProperty("Y轴偏移")] public float Y轴偏移 { get; set; }
        [JsonProperty("伤害")] public int 伤害 { get; set; }
        [JsonProperty("持续时间(帧)")] public int 持续时间帧 { get; set; }
    }

    public class ChildProjectile
    {
        [JsonProperty("是否触发")] public bool 是否触发 { get; set; } = true;
        [JsonProperty("子弹幕ID")] public int 子弹幕ID { get; set; }
        [JsonProperty("数量")] public int 数量 { get; set; }
        [JsonProperty("速度X")] public float 速度X { get; set; }
        [JsonProperty("速度Y")] public float 速度Y { get; set; }
        [JsonProperty("伤害")] public int 伤害 { get; set; }
        [JsonProperty("散布角度")] public float 散布角度 { get; set; }
        [JsonProperty("持续时间(帧)")] public int 持续时间帧 { get; set; }
    }

    public class SplitProjectile
    {
        [JsonProperty("是否触发")] public bool 是否触发 { get; set; } = true;
        [JsonProperty("分裂次数")] public int 分裂次数 { get; set; } = 1;
        [JsonProperty("分裂间隔(ms)")] public int 分裂间隔 { get; set; }
        [JsonProperty("分裂速度X")] public float 分裂速度X { get; set; }
        [JsonProperty("分裂速度Y")] public float 分裂速度Y { get; set; }
        [JsonProperty("启用差度位")] public bool 启用差度位 { get; set; }
        [JsonProperty("差度位始角")] public float 差度位始角 { get; set; }
        [JsonProperty("差度位射数")] public int 差度位射数 { get; set; }
        [JsonProperty("差度位射角")] public float 差度位射角 { get; set; }
        [JsonProperty("差度位半径")] public float 差度位半径 { get; set; }
        [JsonProperty("启用差度")] public bool 启用差度 { get; set; }
        [JsonProperty("差度射数")] public int 差度射数 { get; set; }
        [JsonProperty("差度射角")] public float 差度射角 { get; set; }
        [JsonProperty("启用差位")] public bool 启用差位 { get; set; }
        [JsonProperty("差位射数")] public int 差位射数 { get; set; }
        [JsonProperty("差位偏移X")] public float 差位偏移X { get; set; }
        [JsonProperty("差位偏移Y")] public float 差位偏移Y { get; set; }
    }

    public class Preset
    {
        [JsonProperty("原始弹幕")] public OriginalProjectile 原始 { get; set; } = new();
        [JsonProperty("子弹幕")] public ChildProjectile 子弹幕 { get; set; } = new();
        [JsonProperty("分裂弹")] public SplitProjectile 分裂 { get; set; } = new();
        [JsonProperty("延时(ms)")] public int 延时 { get; set; }
        [JsonProperty("加血量")] public int 加血量 { get; set; }
        [JsonProperty("伤害半径")] public float 伤害半径 { get; set; }
        [JsonProperty("范围伤害")] public int 范围伤害 { get; set; }
        [JsonProperty("Buff ID")] public int BuffID { get; set; }
        [JsonProperty("Buff时长(秒)")] public int Buff时长 { get; set; }
        [JsonProperty("召唤怪物ID")] public int 召唤怪物ID { get; set; }
        [JsonProperty("召唤总数")] public int 召唤总数 { get; set; }
        [JsonProperty("立即消失")] public bool 立即消失 { get; set; }
        [JsonProperty("发射原始")] public bool 发射原始 { get; set; } = true;
        /// <summary>发射时自动瞄准最近敌人（带预判）</summary>
        [JsonProperty("自动瞄准")] public bool 自动瞄准 { get; set; }
    }

    // ── 武器效果 ──
    public class WeaponEffect
    {
        [JsonProperty("物品ID")] public int 物品ID { get; set; }
        [JsonProperty("预设名")] public string 预设名 { get; set; } = "";
        [JsonProperty("触发概率")] public double 触发概率 { get; set; } = 1.0;
        [JsonProperty("偏移X")] public float 偏移X { get; set; }
        [JsonProperty("偏移Y")] public float 偏移Y { get; set; }
        [JsonProperty("自动瞄准")] public bool 自动瞄准 { get; set; }

        // ★ 新增 ★
        /// <summary>仅在附近有敌怪时才发射弹幕（默认 false，无差别发射）</summary>
        [JsonProperty("需要敌怪")] public bool 需要敌怪 { get; set; } = false;
        /// <summary>索敌范围（像素），用于判断"附近是否有敌怪"</summary>
        [JsonProperty("索敌范围")] public float 索敌范围 { get; set; } = 600f;
    }

    // ── 召唤物 ──
    public enum FireMode
    {
        [JsonProperty("规律")] Sequential,
        [JsonProperty("随机")] Random
    }

    public class ProjectileEntry
    {
        [JsonProperty("弹幕ID")] public int 弹幕ID { get; set; } = 1;
        [JsonProperty("伤害")] public int 伤害 { get; set; } = 20;
        [JsonProperty("速度")] public float 速度 { get; set; } = 8f;
        [JsonProperty("概率权重")] public double 概率权重 { get; set; } = 1.0;
        [JsonProperty("持续时间(帧)")] public int 持续时间帧 { get; set; }
    }

    public class SummonEntry
    {
        [JsonProperty("召唤物ID")] public int 召唤物ID { get; set; }
        [JsonProperty("发射间隔毫秒")] public int 发射间隔毫秒 { get; set; } = 1000;
        [JsonProperty("发射模式")] public FireMode 发射模式 { get; set; } = FireMode.Sequential;
        [JsonProperty("弹幕列表")] public List<ProjectileEntry> 弹幕列表 { get; set; } = new();
        /// <summary>发射时自动瞄准最近敌人</summary>
        [JsonProperty("自动瞄准")] public bool 自动瞄准 { get; set; }
    }

    public class SummonSettings
    {
        [JsonProperty("启用")] public bool 启用 { get; set; } = true;
        [JsonProperty("召唤物配置")] public List<SummonEntry> 召唤物配置 { get; set; } = new();
    }

    // ── 统计 ──
    public class SummonCooldownTracker
    {
        public Dictionary<int, DateTime> 上次发射时间 { get; } = new();
        
        /// <summary>
        /// 移除所有匹配条件的冷却条目
        /// </summary>
        public void RemoveAll(Predicate<int> match)
        {
            var keysToRemove = new List<int>();
            foreach (var key in 上次发射时间.Keys)
            {
                if (match(key))
                    keysToRemove.Add(key);
            }
            foreach (var key in keysToRemove)
                上次发射时间.Remove(key);
        }
    }
}