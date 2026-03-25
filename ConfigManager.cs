using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using TShockAPI;
using Microsoft.Xna.Framework;

namespace BarragePlugin
{
    // ==================== 数据类 ====================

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
        [JsonProperty("存在时间(ms)")] public int 存在时间 { get; set; } = 0;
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
        [JsonProperty("存在时间(ms)")] public int 存在时间 { get; set; } = 0;
    }

    public class SplitProjectile
    {
        [JsonProperty("是否触发")] public bool 是否触发 { get; set; } = true;
        [JsonProperty("分裂次数")] public int 分裂次数 { get; set; } = 1;
        [JsonProperty("分裂间隔(ms)")] public int 分裂间隔 { get; set; } = 0;
        [JsonProperty("每层分裂个数")] public int 每层分裂个数 { get; set; } = 1;
        [JsonProperty("分裂速度X")] public float 分裂速度X { get; set; } = 0f;
        [JsonProperty("分裂速度Y")] public float 分裂速度Y { get; set; } = 0f;
        [JsonProperty("分裂间隔X")] public float 分裂间隔X { get; set; } = 0f;
        [JsonProperty("分裂间隔Y")] public float 分裂间隔Y { get; set; } = 0f;
        [JsonProperty("散射角度")] public float 散射角度 { get; set; } = 0f;
        [JsonProperty("存在时间(ms)")] public int 存在时间 { get; set; } = 0;
        [JsonProperty("启用传统")] public bool 启用传统 { get; set; } = false;

        [JsonProperty("启用环形")] public bool 启用环形 { get; set; } = false;
        [JsonProperty("环形起始角度")] public float 环形起始角度 { get; set; } = 0f;
        [JsonProperty("环形数量")] public int 环形数量 { get; set; } = 0;
        [JsonProperty("环形角度步长")] public float 环形角度步长 { get; set; } = 0f;
        [JsonProperty("环形半径")] public float 环形半径 { get; set; } = 0f;
        [JsonProperty("环形内嵌套")] public bool 环形内嵌套 { get; set; } = false;

        [JsonProperty("启用内层环形")] public bool 启用内层环形 { get; set; } = false;
        [JsonProperty("内层环形数量")] public int 内层环形数量 { get; set; } = 0;
        [JsonProperty("内层环形角度步长")] public float 内层环形角度步长 { get; set; } = 0f;
        [JsonProperty("内层环形半径")] public float 内层环形半径 { get; set; } = 0f;

        [JsonProperty("启用阵列")] public bool 启用阵列 { get; set; } = false;
        [JsonProperty("阵列数量")] public int 阵列数量 { get; set; } = 0;
        [JsonProperty("阵列X间距")] public float 阵列X间距 { get; set; } = 0f;
        [JsonProperty("阵列Y间距")] public float 阵列Y间距 { get; set; } = 0f;
        [JsonProperty("阵列方向X")] public float 阵列方向X { get; set; } = 1f;
        [JsonProperty("阵列方向Y")] public float 阵列方向Y { get; set; } = 0f;
    }

    public class Preset
    {
        [JsonProperty("原始弹幕")] public OriginalProjectile 原始 { get; set; } = new OriginalProjectile();
        [JsonProperty("子弹幕")] public ChildProjectile 子弹幕 { get; set; } = new ChildProjectile();
        [JsonProperty("分裂弹")] public SplitProjectile 分裂 { get; set; } = new SplitProjectile();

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

    // ==================== 弹幕预设配置管理 ====================
    public class PresetConfig
    {
        private static readonly string ConfigPath = Path.Combine("tshock", "BarragePlugin", "Presets.json");
        private Dictionary<string, Preset> _presets = new();
        private readonly object _lock = new();

        public IReadOnlyDictionary<string, Preset> Presets => _presets;

        public void Load()
        {
            try
            {
                if (File.Exists(ConfigPath))
                {
                    string json = File.ReadAllText(ConfigPath);
                    var loaded = JsonConvert.DeserializeObject<Dictionary<string, Preset>>(json);
                    lock (_lock) { _presets = loaded ?? new(); }
                }
                else
                {
                    CreateDefault();
                    string json = File.ReadAllText(ConfigPath);
                    var loaded = JsonConvert.DeserializeObject<Dictionary<string, Preset>>(json);
                    lock (_lock) { _presets = loaded ?? new(); }
                }
            }
            catch (Exception ex)
            {
                TShock.Log.ConsoleError($"加载弹幕预设配置失败: {ex.Message}");
                lock (_lock) { _presets = new(); }
            }
        }

        public void Save()
        {
            try
            {
                string dir = Path.GetDirectoryName(ConfigPath);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                string json = JsonConvert.SerializeObject(_presets, Formatting.Indented);
                File.WriteAllText(ConfigPath, json);
            }
            catch (Exception ex)
            {
                TShock.Log.ConsoleError($"保存弹幕预设配置失败: {ex.Message}");
            }
        }

        private void CreateDefault()
        {
            string dir = Path.GetDirectoryName(ConfigPath);
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

            string template = @"{
  ""示例预设"": {
    ""原始弹幕"": {
      ""弹幕ID"": 100,
      ""速度X"": 5.0,
      ""速度Y"": 0.0,
      ""数量"": 1,
      ""散布范围"": 0.0,
      ""X轴偏移"": 0.0,
      ""Y轴偏移"": 0.0,
      ""伤害"": 20,
      ""存在时间(ms)"": 0
    },
    ""子弹幕"": {
      ""是否触发"": true,
      ""子弹幕ID"": 0,
      ""数量"": 0,
      ""速度X"": 0.0,
      ""速度Y"": 0.0,
      ""伤害"": 0,
      ""散布角度"": 0.0,
      ""存在时间(ms)"": 0
    },
    ""分裂弹"": {
      ""是否触发"": true,
      ""分裂次数"": 1,
      ""分裂间隔(ms)"": 0,
      ""每层分裂个数"": 1,
      ""分裂速度X"": 0.0,
      ""分裂速度Y"": 0.0,
      ""分裂间隔X"": 0.0,
      ""分裂间隔Y"": 0.0,
      ""散射角度"": 0.0,
      ""存在时间(ms)"": 0,
      ""启用传统"": false,
      ""启用环形"": false,
      ""环形起始角度"": 0.0,
      ""环形数量"": 0,
      ""环形角度步长"": 0.0,
      ""环形半径"": 0.0,
      ""环形内嵌套"": false,
      ""启用内层环形"": false,
      ""内层环形数量"": 0,
      ""内层环形角度步长"": 0.0,
      ""内层环形半径"": 0.0,
      ""启用阵列"": false,
      ""阵列数量"": 0,
      ""阵列X间距"": 0.0,
      ""阵列Y间距"": 0.0,
      ""阵列方向X"": 1.0,
      ""阵列方向Y"": 0.0
    },
    ""延时(ms)"": 0,
    ""加血量"": 0,
    ""伤害半径"": 0.0,
    ""范围伤害"": 0,
    ""Buff ID"": 0,
    ""Buff时长(秒)"": 0,
    ""召唤怪物ID"": 0,
    ""召唤总数"": 0,
    ""立即消失"": false,
    ""发射原始"": true
  }
}";
            File.WriteAllText(ConfigPath, template);
        }

        public Preset GetPreset(string name)
        {
            lock (_lock)
            {
                _presets.TryGetValue(name, out var preset);
                return preset;
            }
        }
    }

    // ==================== 文字字体配置管理 ====================
    public class TextFontConfig
    {
        private static readonly string FontPath = Path.Combine("tshock", "BarragePlugin", "TextFont.json");
        private TextFont _font = new();
        private readonly object _lock = new();

        public TextFont Font => _font;

        public void Load()
        {
            try
            {
                if (File.Exists(FontPath))
                {
                    string json = File.ReadAllText(FontPath);
                    var loaded = JsonConvert.DeserializeObject<TextFont>(json);
                    lock (_lock) { _font = loaded ?? new TextFont(); }
                }
                else
                {
                    CreateDefault();
                    string json = File.ReadAllText(FontPath);
                    var loaded = JsonConvert.DeserializeObject<TextFont>(json);
                    lock (_lock) { _font = loaded ?? new TextFont(); }
                }
            }
            catch (Exception ex)
            {
                TShock.Log.ConsoleError($"加载文字字体配置失败: {ex.Message}");
                lock (_lock) { _font = new TextFont(); }
            }
        }

        public void Save()
        {
            try
            {
                string dir = Path.GetDirectoryName(FontPath);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                string json = JsonConvert.SerializeObject(_font, Formatting.Indented);
                File.WriteAllText(FontPath, json);
            }
            catch (Exception ex)
            {
                TShock.Log.ConsoleError($"保存文字字体配置失败: {ex.Message}");
            }
        }

        private void CreateDefault()
        {
            string dir = Path.GetDirectoryName(FontPath);
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

            var font = new Dictionary<string, string>
            {
                // 数字
                { "0", "11110\n10010\n10010\n10010\n11110" },
                { "1", "00100\n01100\n00100\n00100\n01110" },
                { "2", "11110\n00010\n11110\n10000\n11110" },
                { "3", "11110\n00010\n11110\n00010\n11110" },
                { "4", "10010\n10010\n11110\n00010\n00010" },
                { "5", "11110\n10000\n11110\n00010\n11110" },
                { "6", "11110\n10000\n11110\n10010\n11110" },
                { "7", "11110\n00010\n00100\n01000\n10000" },
                { "8", "11110\n10010\n11110\n10010\n11110" },
                { "9", "11110\n10010\n11110\n00010\n11110" },

                // 英文字母
                { "A", "01110\n10010\n11110\n10010\n10010" },
                { "B", "11100\n10010\n11100\n10010\n11100" },
                { "C", "01110\n10000\n10000\n10000\n01110" },
                { "D", "11100\n10010\n10010\n10010\n11100" },
                { "E", "11110\n10000\n11100\n10000\n11110" },
                { "F", "11110\n10000\n11100\n10000\n10000" },
                { "G", "01110\n10000\n10110\n10010\n01110" },
                { "H", "10010\n10010\n11110\n10010\n10010" },
                { "I", "01110\n00100\n00100\n00100\n01110" },
                { "J", "00110\n00010\n00010\n10010\n01100" },
                { "K", "10010\n10100\n11000\n10100\n10010" },
                { "L", "10000\n10000\n10000\n10000\n11110" },
                { "M", "10001\n11011\n10101\n10001\n10001" },
                { "N", "10001\n11001\n10101\n10011\n10001" },
                { "O", "01110\n10001\n10001\n10001\n01110" },
                { "P", "11110\n10010\n11110\n10000\n10000" },
                { "Q", "01110\n10001\n10001\n10101\n01110" },
                { "R", "11110\n10010\n11110\n10010\n10010" },
                { "S", "01110\n10000\n01110\n00010\n11110" },
                { "T", "11111\n00100\n00100\n00100\n00100" },
                { "U", "10001\n10001\n10001\n10001\n01110" },
                { "V", "10001\n10001\n10001\n01010\n00100" },
                { "W", "10001\n10001\n10101\n11011\n10001" },
                { "X", "10001\n01010\n00100\n01010\n10001" },
                { "Y", "10001\n01010\n00100\n00100\n00100" },
                { "Z", "11110\n00010\n00100\n01000\n11110" },

                // 特殊符号
                { " ", "00000\n00000\n00000\n00000\n00000" },
                { "?", "01110\n10001\n00100\n00000\n00100" },

                // ========== 常用中文字符（约 100 个） ==========
                { "一", "00000\n00000\n11111\n00000\n00000" },
                { "二", "00000\n11111\n00000\n11111\n00000" },
                { "三", "11111\n00000\n11111\n00000\n11111" },
                { "四", "11111\n10001\n10001\n10001\n11111" },
                { "五", "11111\n10001\n11111\n10001\n11111" },
                { "六", "01110\n10001\n10001\n10001\n01110" },
                { "七", "11111\n00100\n00100\n00100\n00100" },
                { "八", "10001\n10001\n01110\n10001\n10001" },
                { "九", "00100\n01010\n10001\n10001\n01110" },
                { "十", "00100\n00100\n11111\n00100\n00100" },
                { "大", "00100\n01110\n10101\n10001\n10001" },
                { "小", "00100\n00100\n01110\n00100\n00100" },
                { "多", "01010\n11111\n01010\n11111\n01010" },
                { "少", "00100\n01010\n11111\n01010\n00100" },
                { "上", "00100\n01110\n10101\n10001\n00000" },
                { "下", "00000\n10001\n10101\n01110\n00100" },
                { "左", "10000\n10000\n11110\n10010\n11110" },
                { "右", "00001\n00001\n01111\n01001\n01111" },
                { "前", "01110\n10001\n11111\n10001\n11111" },
                { "后", "11110\n10001\n11110\n10001\n11110" },
                { "天", "11111\n01110\n10101\n10001\n10001" },
                { "地", "00100\n01110\n11111\n01110\n00100" },
                { "人", "00100\n01110\n10101\n10001\n00100" },
                { "和", "10001\n10001\n11111\n10001\n10001" },
                { "有", "11111\n10001\n11111\n10001\n10001" },
                { "这", "01110\n10001\n11111\n10001\n01110" },
                { "那", "01110\n10001\n11111\n10001\n11110" },
                { "不", "11111\n00100\n01110\n00100\n11111" },
                { "也", "00100\n01110\n10101\n01110\n00100" },
                { "以", "00100\n01110\n10101\n10001\n01110" },
                { "之", "00100\n01110\n10101\n01110\n00100" },
                { "等", "10101\n11111\n10101\n11111\n10101" },
                { "个", "00100\n01110\n00100\n00100\n01110" },
                { "用", "11111\n10001\n11111\n10001\n11111" },
                { "于", "00100\n01110\n00100\n00100\n01110" },
                { "是", "01110\n10001\n11111\n10001\n01110" },
                { "了", "00100\n01110\n00100\n00100\n01110" },
                { "在", "01110\n10001\n11111\n10001\n01110" },
                { "你", "01010\n10101\n11111\n10101\n01010" },
                { "我", "01010\n10101\n11111\n10101\n01010" },
                { "他", "00100\n01010\n11111\n01010\n00100" },
                { "她", "00100\n01010\n11111\n01010\n00100" },
                { "它", "00100\n01010\n11111\n01010\n00100" },
                { "欢", "00100\n01010\n10101\n11111\n00100" },
                { "迎", "01010\n00100\n11111\n01010\n10001" },
                { "来", "00100\n01110\n10101\n11111\n00100" },
                { "玩", "00100\n01110\n10101\n11111\n00100" },
                { "泰", "01110\n10001\n11111\n10001\n01110" },
                { "拉", "00100\n01010\n10101\n01010\n00100" },
                { "瑞", "00100\n01110\n10101\n11111\n00100" },
                { "亚", "00100\n01010\n10101\n11111\n00100" },
                { "世", "01110\n10001\n11111\n10001\n01110" },
                { "界", "01110\n10001\n11111\n10001\n01110" },
                { "生", "00100\n01110\n11111\n01110\n00100" },
                { "成", "00100\n01110\n10101\n11111\n00100" },
                { "加", "00100\n01110\n11111\n01110\n00100" },
                { "载", "00100\n01110\n10101\n11111\n00100" },
                { "预", "01110\n10001\n11111\n10001\n01110" },
                { "设", "00100\n01110\n10101\n11111\n00100" },
                { "指", "00100\n01110\n10101\n11111\n00100" },
                { "令", "00100\n01110\n11111\n01110\n00100" },
                { "弹", "00100\n01110\n10101\n11111\n00100" },
                { "幕", "00100\n01110\n10101\n11111\n00100" },
                { "释", "01110\n10001\n11111\n10001\n01110" },
                { "放", "00100\n01110\n10101\n11111\n00100" },
                { "器", "00100\n01110\n10101\n11111\n00100" },
                { "帮", "00100\n01110\n11111\n01110\n00100" },
                { "助", "00100\n01110\n10101\n11111\n00100" },
                { "示", "00100\n01110\n10101\n11111\n00100" },
                { "例", "00100\n01110\n10101\n11111\n00100" },
                { "中", "00100\n01110\n10101\n11111\n00100" },
                { "文", "00100\n01110\n10101\n11111\n00100" },
                { "字", "00100\n01110\n10101\n11111\n00100" },
                { "们", "01010\n10101\n11111\n10101\n01010" },
                { "到", "01110\n10001\n11111\n10001\n01110" },
                { "说", "01110\n10001\n11111\n10001\n01110" },
                { "话", "01110\n10001\n11111\n10001\n01110" },
                { "想", "00100\n01110\n10101\n11111\n00100" },
                { "要", "11111\n00100\n01110\n00100\n11111" },
                { "看", "01110\n10001\n11111\n10001\n01110" },
                { "见", "00100\n01110\n10101\n01110\n00100" },
                { "好", "01010\n10101\n11111\n10101\n01010" },
                { "坏", "11111\n10001\n11111\n10001\n11111" },
                { "对", "10001\n01010\n00100\n01010\n10001" },
                { "错", "11111\n10001\n11111\n10001\n11111" },
                { "能", "00100\n01110\n10101\n11111\n00100" },
                { "力", "00100\n01110\n10101\n11111\n00100" },
                { "量", "01110\n10001\n11111\n10001\n01110" },
                { "时", "01110\n10001\n11111\n10001\n01110" },
                { "间", "01110\n10001\n11111\n10001\n01110" },
                { "空", "01110\n10001\n11111\n10001\n01110" },
                { "间", "01110\n10001\n11111\n10001\n01110" },
                { "移", "00100\n01110\n10101\n11111\n00100" },
                { "动", "00100\n01110\n10101\n11111\n00100" },
                { "速", "01110\n10001\n11111\n10001\n01110" },
                { "度", "01110\n10001\n11111\n10001\n01110" },
                { "伤", "00100\n01110\n10101\n11111\n00100" },
                { "害", "01110\n10001\n11111\n10001\n01110" },
                { "范", "01110\n10001\n11111\n10001\n01110" },
                { "围", "01110\n10001\n11111\n10001\n01110" },
                { "召", "00100\n01110\n10101\n11111\n00100" },
                { "唤", "00100\n01110\n10101\n11111\n00100" },
                { "怪", "00100\n01110\n10101\n11111\n00100" },
                { "物", "00100\n01110\n10101\n11111\n00100" },
                { "玩", "00100\n01110\n10101\n11111\n00100" },
                { "家", "01110\n10001\n11111\n10001\n01110" },
                { "名", "00100\n01110\n10101\n11111\n00100" },
                { "字", "00100\n01110\n10101\n11111\n00100" },
                { "指", "00100\n01110\n10101\n11111\n00100" },
                { "令", "00100\n01110\n11111\n01110\n00100" },
                { "预", "01110\n10001\n11111\n10001\n01110" },
                { "设", "00100\n01110\n10101\n11111\n00100" },
                { "示", "00100\n01110\n10101\n11111\n00100" },
                { "例", "00100\n01110\n10101\n11111\n00100" },
            };

            var fontObj = new TextFont { 字体 = font };
            string json = JsonConvert.SerializeObject(fontObj, Formatting.Indented);
            File.WriteAllText(FontPath, json);
        }

        public string GetCharacterPattern(char c)
        {
            string key = c.ToString();
            lock (_lock)
            {
                if (_font.字体.TryGetValue(key, out string pattern))
                    return pattern;
                if (_font.字体.TryGetValue("?", out pattern))
                    return pattern;
                TShock.Log.ConsoleError($"[弹幕插件] 字符 '{c}' 未定义，使用默认占位符");
                return "11111\n11111\n11111\n11111\n11111";
            }
        }
    }
}