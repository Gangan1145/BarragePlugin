using System.Collections.Generic;
using Newtonsoft.Json;
using Microsoft.Xna.Framework;

namespace BarragePlugin
{
    public class OriginalProjectile
    {
        [JsonProperty("弹幕ID")] public int 弹幕ID { get; set; } = 1;
        [JsonProperty("速度X")] public float 速度X { get; set; } = 0f;
        [JsonProperty("速度Y")] public float 速度Y { get; set; } = 0f;
        [JsonProperty("数量")] public int 数量 { get; set; } = 1;
        [JsonProperty("散布范围")] public float 散布范围 { get; set; } = 0f;
        [JsonProperty("X轴偏移")] public float X轴偏移 { get; set; } = 0f;
        [JsonProperty("Y轴偏移")] public float Y轴偏移 { get; set; } = 0f;
        [JsonProperty("伤害")] public int 伤害 { get; set; } = 0;
    }

    public class ChildProjectile
    {
        [JsonProperty("是否触发")] public bool 是否触发 { get; set; } = true;
        [JsonProperty("子弹幕ID")] public int 子弹幕ID { get; set; } = 0;
        [JsonProperty("数量")] public int 数量 { get; set; } = 0;
        [JsonProperty("速度X")] public float 速度X { get; set; } = 0f;
        [JsonProperty("速度Y")] public float 速度Y { get; set; } = 0f;
        [JsonProperty("伤害")] public int 伤害 { get; set; } = 0;
        [JsonProperty("散布角度")] public float 散布角度 { get; set; } = 0f;
    }

    public class SplitProjectile
    {
        [JsonProperty("是否触发")] public bool 是否触发 { get; set; } = true;
        [JsonProperty("分裂次数")] public int 分裂次数 { get; set; } = 1;
        [JsonProperty("分裂间隔(ms)")] public int 分裂间隔 { get; set; } = 0;
        [JsonProperty("每层分裂个数")] public int 每层分裂个数 { get; set; } = 1;
        [JsonProperty("分裂速度X")] public float 分裂速度X { get; set; } = 0f;
        [JsonProperty("分裂速度Y")] public float 分裂速度Y { get; set; } = 0f;
        [JsonProperty("启用差度位")] public bool 启用差度位 { get; set; } = false;
        [JsonProperty("差度位始角")] public float 差度位始角 { get; set; } = 0f;
        [JsonProperty("差度位射数")] public int 差度位射数 { get; set; } = 0;
        [JsonProperty("差度位射角")] public float 差度位射角 { get; set; } = 0f;
        [JsonProperty("差度位半径")] public float 差度位半径 { get; set; } = 0f;
        [JsonProperty("启用差度")] public bool 启用差度 { get; set; } = false;
        [JsonProperty("差度射数")] public int 差度射数 { get; set; } = 0;
        [JsonProperty("差度射角")] public float 差度射角 { get; set; } = 0f;
        [JsonProperty("启用差位")] public bool 启用差位 { get; set; } = false;
        [JsonProperty("差位射数")] public int 差位射数 { get; set; } = 0;
        [JsonProperty("差位偏移X")] public float 差位偏移X { get; set; } = 0f;
        [JsonProperty("差位偏移Y")] public float 差位偏移Y { get; set; } = 0f;
    }

    public class Preset
    {
        [JsonProperty("原始弹幕")] public OriginalProjectile 原始 { get; set; } = new();
        [JsonProperty("子弹幕")] public ChildProjectile 子弹幕 { get; set; } = new();
        [JsonProperty("分裂弹")] public SplitProjectile 分裂 { get; set; } = new();
        [JsonProperty("延时(ms)")] public int 延时 { get; set; } = 0;
        [JsonProperty("加血量")] public int 加血量 { get; set; } = 0;
        [JsonProperty("伤害半径")] public float 伤害半径 { get; set; } = 0f;
        [JsonProperty("范围伤害")] public int 范围伤害 { get; set; } = 0;
        [JsonProperty("Buff ID")] public int BuffID { get; set; } = 0;
        [JsonProperty("Buff时长(秒)")] public int Buff时长 { get; set; } = 0;
        [JsonProperty("召唤怪物ID")] public int 召唤怪物ID { get; set; } = 0;
        [JsonProperty("召唤总数")] public int 召唤总数 { get; set; } = 0;
        [JsonProperty("立即消失")] public bool 立即消失 { get; set; } = false;
        [JsonProperty("发射原始")] public bool 发射原始 { get; set; } = true;
    }

    public class TextFont
    {
        [JsonProperty("默认弹幕ID")] public int 默认弹幕ID { get; set; } = 1;
        [JsonProperty("默认缩放")] public float 默认缩放 { get; set; } = 1f;
        [JsonProperty("默认字符间距")] public int 默认字符间距 { get; set; } = 8;
        [JsonProperty("字体")] public Dictionary<string, string> 字体 { get; set; } = new();
    }

    public class WeaponEffect
    {
        [JsonProperty("物品ID")] public int 物品ID { get; set; }
        [JsonProperty("预设名")] public string 预设名 { get; set; }
        [JsonProperty("触发概率")] public double 触发概率 { get; set; } = 1.0;
        [JsonProperty("生成位置")] public string 生成位置 { get; set; } = "玩家";
        [JsonProperty("偏移X")] public float 偏移X { get; set; } = 0f;
        [JsonProperty("偏移Y")] public float 偏移Y { get; set; } = 0f;
    }

    public class TextParams
    {
        public string Text { get; set; }
        public int ProjectileId { get; set; }
        public float Scale { get; set; }
        public int CharSpacing { get; set; }
        public Vector2 Position { get; set; }
        public int Owner { get; set; }
        public int Damage { get; set; } = 0;
    }

    // 召唤物冷却追踪器
    public class SummonCooldownTracker
    {
        public Dictionary<int, DateTime> 上次发射时间 { get; } = new();
    }
}