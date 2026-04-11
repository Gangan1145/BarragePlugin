using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using TShockAPI;

namespace BarragePlugin
{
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
                Save();
                TShock.Log.ConsoleInfo($"[弹幕插件] 已加载 {_presets.Count} 个预设");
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
    ""原始弹幕"": { ""弹幕ID"": 100, ""速度X"": 5.0, ""速度Y"": 0.0, ""数量"": 1, ""散布范围"": 0.0, ""X轴偏移"": 0.0, ""Y轴偏移"": 0.0, ""伤害"": 20 },
    ""子弹幕"": { ""是否触发"": true, ""子弹幕ID"": 0, ""数量"": 0, ""速度X"": 0.0, ""速度Y"": 0.0, ""伤害"": 0, ""散布角度"": 0.0 },
    ""分裂弹"": { ""是否触发"": true, ""分裂次数"": 1, ""分裂间隔(ms)"": 0, ""每层分裂个数"": 1, ""分裂速度X"": 0.0, ""分裂速度Y"": 0.0, ""启用差度位"": false, ""差度位始角"": 0.0, ""差度位射数"": 0, ""差度位射角"": 0.0, ""差度位半径"": 0.0, ""启用差度"": false, ""差度射数"": 0, ""差度射角"": 0.0, ""启用差位"": false, ""差位射数"": 0, ""差位偏移X"": 0.0, ""差位偏移Y"": 0.0 },
    ""延时(ms)"": 0, ""加血量"": 0, ""伤害半径"": 0.0, ""范围伤害"": 0, ""Buff ID"": 0, ""Buff时长(秒)"": 0, ""召唤怪物ID"": 0, ""召唤总数"": 0, ""立即消失"": false, ""发射原始"": true
  }
}";
            File.WriteAllText(ConfigPath, template);
        }

        public Preset GetPreset(string name)
        {
            lock (_lock) { _presets.TryGetValue(name, out var preset); return preset; }
        }
    }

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
                    lock (_lock) { _font = loaded ?? new(); }
                }
                else
                {
                    CreateDefault();
                    string json = File.ReadAllText(FontPath);
                    var loaded = JsonConvert.DeserializeObject<TextFont>(json);
                    lock (_lock) { _font = loaded ?? new(); }
                }
                Save();
                TShock.Log.ConsoleInfo("[弹幕插件] 已加载字体配置");
            }
            catch (Exception ex)
            {
                TShock.Log.ConsoleError($"加载文字字体配置失败: {ex.Message}");
                lock (_lock) { _font = new(); }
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
                { " ", "00000\n00000\n00000\n00000\n00000" },
                { "?", "01110\n10001\n00100\n00000\n00100" }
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
                if (_font.字体.TryGetValue(key, out string pattern)) return pattern;
                if (_font.字体.TryGetValue("?", out pattern)) return pattern;
                TShock.Log.ConsoleError($"[弹幕插件] 字符 '{c}' 未定义");
                return "11111\n11111\n11111\n11111\n11111";
            }
        }
    }

    public class WeaponEffectConfig
    {
        private static readonly string ConfigPath = Path.Combine("tshock", "BarragePlugin", "WeaponEffects.json");
        private List<WeaponEffect> _effects = new();
        private readonly object _lock = new();
        public IReadOnlyList<WeaponEffect> Effects => _effects;

        public void Load()
        {
            try
            {
                if (File.Exists(ConfigPath))
                {
                    string json = File.ReadAllText(ConfigPath);
                    var loaded = JsonConvert.DeserializeObject<List<WeaponEffect>>(json);
                    lock (_lock) { _effects = loaded ?? new(); }
                }
                else
                {
                    CreateDefault();
                    string json = File.ReadAllText(ConfigPath);
                    var loaded = JsonConvert.DeserializeObject<List<WeaponEffect>>(json);
                    lock (_lock) { _effects = loaded ?? new(); }
                }
                TShock.Log.ConsoleInfo($"[弹幕插件] 已加载 {_effects.Count} 条武器效果");
            }
            catch (Exception ex)
            {
                TShock.Log.ConsoleError($"加载武器效果配置失败: {ex.Message}");
                lock (_lock) { _effects = new(); }
            }
        }

        private void CreateDefault()
        {
            string dir = Path.GetDirectoryName(ConfigPath);
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            var defaultEffects = new List<WeaponEffect>
            {
                new WeaponEffect { 物品ID = 1, 预设名 = "示例预设", 触发概率 = 0.5, 生成位置 = "玩家", 偏移X = 0, 偏移Y = 0 }
            };
            string json = JsonConvert.SerializeObject(defaultEffects, Formatting.Indented);
            File.WriteAllText(ConfigPath, json);
        }

        public WeaponEffect GetEffect(int itemId)
        {
            lock (_lock) { return _effects.Find(e => e.物品ID == itemId); }
        }
    }

    // 召唤物弹幕配置
    // 召唤物弹幕发射模式
public enum FireMode
{
    [JsonProperty("规律")] Sequential,  // 按顺序轮流发射
    [JsonProperty("随机")] Random      // 按概率权重随机发射
}

// 单个弹幕配置项
public class ProjectileEntry
{
    [JsonProperty("弹幕ID")] public int 弹幕ID { get; set; } = 1;
    [JsonProperty("伤害")] public int 伤害 { get; set; } = 20;
    [JsonProperty("速度")] public float 速度 { get; set; } = 8f;
    [JsonProperty("概率权重")] public double 概率权重 { get; set; } = 1.0; // 用于随机模式
}

// 每种召唤物的配置
public class SummonEntry
{
    [JsonProperty("召唤物ID")] public int 召唤物ID { get; set; }
    [JsonProperty("发射间隔毫秒")] public int 发射间隔毫秒 { get; set; } = 1000;
    [JsonProperty("发射模式")] public FireMode 发射模式 { get; set; } = FireMode.Sequential;
    [JsonProperty("弹幕列表")] public List<ProjectileEntry> 弹幕列表 { get; set; } = new();
}

public class SummonSettings
{
    [JsonProperty("启用")] public bool 启用 { get; set; } = true;
    [JsonProperty("检测间隔毫秒")] public int 检测间隔毫秒 { get; set; } = 100;
    [JsonProperty("召唤物配置")] public List<SummonEntry> 召唤物配置 { get; set; } = new();
}

public class SummonConfig
{
    private static readonly string ConfigPath = Path.Combine("tshock", "BarragePlugin", "SummonConfig.json");
    private SummonSettings _settings = new();
    private readonly object _lock = new();
    public SummonSettings Settings => _settings;

    public void Load()
    {
        try
        {
            if (File.Exists(ConfigPath))
            {
                string json = File.ReadAllText(ConfigPath);
                var loaded = JsonConvert.DeserializeObject<SummonSettings>(json);
                lock (_lock) { _settings = loaded ?? new(); }
            }
            else
            {
                CreateDefault();
                string json = File.ReadAllText(ConfigPath);
                var loaded = JsonConvert.DeserializeObject<SummonSettings>(json);
                lock (_lock) { _settings = loaded ?? new(); }
            }
            Save();
            TShock.Log.ConsoleInfo($"[弹幕插件] 已加载召唤物配置，配置条目: {_settings.召唤物配置.Count} 种");
        }
        catch (Exception ex)
        {
            TShock.Log.ConsoleError($"加载召唤物配置失败: {ex.Message}");
            lock (_lock) { _settings = new(); }
        }
    }

    public void Save()
    {
        try
        {
            string dir = Path.GetDirectoryName(ConfigPath);
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            string json = JsonConvert.SerializeObject(_settings, Formatting.Indented);
            File.WriteAllText(ConfigPath, json);
        }
        catch (Exception ex)
        {
            TShock.Log.ConsoleError($"保存召唤物配置失败: {ex.Message}");
        }
    }

    private void CreateDefault()
    {
        string dir = Path.GetDirectoryName(ConfigPath);
        if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
        var defaultSettings = new SummonSettings
        {
            启用 = true,
            检测间隔毫秒 = 100,
            召唤物配置 = new List<SummonEntry>
            {
                new SummonEntry
                {
                    召唤物ID = 628,
                    发射间隔毫秒 = 500,
                    发射模式 = FireMode.Sequential,
                    弹幕列表 = new List<ProjectileEntry>
                    {
                        new ProjectileEntry { 弹幕ID = 297, 伤害 = 40, 速度 = 10f, 概率权重 = 1.0 },
                        new ProjectileEntry { 弹幕ID = 1, 伤害 = 20, 速度 = 12f, 概率权重 = 1.0 }
                    }
                },
                new SummonEntry
                {
                    召唤物ID = 625,
                    发射间隔毫秒 = 300,
                    发射模式 = FireMode.Random,
                    弹幕列表 = new List<ProjectileEntry>
                    {
                        new ProjectileEntry { 弹幕ID = 3, 伤害 = 30, 速度 = 12f, 概率权重 = 0.7 },
                        new ProjectileEntry { 弹幕ID = 19, 伤害 = 25, 速度 = 9f, 概率权重 = 0.3 }
                    }
                }
            }
        };
        string json = JsonConvert.SerializeObject(defaultSettings, Formatting.Indented);
        File.WriteAllText(ConfigPath, json);
    }

    public SummonSettings GetSettings() { lock (_lock) return _settings; }

    public SummonEntry GetEntryForProjectile(int projectileType)
    {
        lock (_lock)
        {
            return _settings.召唤物配置?.FirstOrDefault(e => e.召唤物ID == projectileType);
        }
    }
}
}