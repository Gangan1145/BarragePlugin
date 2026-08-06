using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using TShockAPI;

namespace BarragePlugin
{
    public class ConfigManager
    {
        public PresetConfig Presets { get; } = new();
        public WeaponEffectConfig Weapons { get; } = new();
        public SummonConfig Summons { get; } = new();

        public void LoadAll()
        {
            Presets.Load();
            Weapons.Load();
            Summons.Load();
        }
    }

    // ═══════════════════════════════════════════
    // 预设配置
    // ═══════════════════════════════════════════
    public class PresetConfig
    {
        private static readonly string Path_ = System.IO.Path.Combine("tshock", "BarragePlugin", "Presets.json");
        private Dictionary<string, Preset> _data = new();
        private readonly object _lock = new();
        public IReadOnlyDictionary<string, Preset> All => _data;

        public void Load()
        {
            try
            {
                if (File.Exists(Path_))
                {
                    // ★ 读取后等待一小段时间，确保文件写入完毕（防编辑器原子写入）
                    string raw = ReadFileWithRetry(Path_);
                    var parsed = JsonConvert.DeserializeObject<Dictionary<string, Preset>>(raw);
                    if (parsed != null)
                    {
                        lock (_lock) { _data = parsed; }
                    }
                }
                else
                {
                    CreateDefault();
                    return;
                }
                Save();
                TShock.Log.ConsoleInfo($"[弹幕插件] 已加载 {_data.Count} 个预设");
            }
            catch (Exception ex)
            {
                TShock.Log.ConsoleError($"[弹幕插件] 加载预设失败（保留旧配置）: {ex.Message}");
            }
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path_)!);
                string json = JsonConvert.SerializeObject(_data, Formatting.Indented);
                File.WriteAllText(Path_, json, Encoding.UTF8);
            }
            catch (Exception ex) { TShock.Log.ConsoleError($"保存预设失败: {ex.Message}"); }
        }

        // Presets.json 默认内容（CreateDefault）
        private void CreateDefault()
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path_)!);
            File.WriteAllText(Path_, @"
{
  ""示例预设"": {
    ""原始弹幕"": { ""弹幕ID"": 100, ""速度X"": 6.0, ""速度Y"": 0.0, ""数量"": 1, ""散布范围"": 0.0, ""X轴偏移"": 0.0, ""Y轴偏移"": 0.0, ""伤害"": 30, ""持续时间(帧)"": 0 },
    ""子弹幕"": { ""是否触发"": true, ""子弹幕ID"": 20, ""数量"": 4, ""速度X"": 4.0, ""速度Y"": 4.0, ""伤害"": 15, ""散布角度"": 45.0, ""持续时间(帧)"": 30, ""自动瞄准"": false, ""仅命中敌怪触发"": true },
    ""分裂弹"": { ""是否触发"": false, ""分裂次数"": 1, ""分裂间隔(ms)"": 0, ""分裂速度X"": 0.0, ""分裂速度Y"": 0.0, ""启用差度位"": false, ""差度位始角"": 0.0, ""差度位射数"": 0, ""差度位射角"": 0.0, ""差度位半径"": 0.0, ""启用差度"": false, ""差度射数"": 0, ""差度射角"": 0.0, ""启用差位"": false, ""差位射数"": 0, ""差位偏移X"": 0.0, ""差位偏移Y"": 0.0, ""分裂弹幕ID"": 0, ""自动瞄准"": false },
    ""延时(ms)"": 0, ""加血量"": 0, ""伤害半径"": 0.0, ""范围伤害"": 0, ""Buff ID"": 0, ""Buff时长(秒)"": 0, ""召唤怪物ID"": 0, ""召唤总数"": 0, ""立即消失"": false, ""发射原始"": true, ""自动瞄准"": false
  }
}", Encoding.UTF8);
            Load();
        }

        public Preset? Get(string name) { lock (_lock) { _data.TryGetValue(name, out var p); return p; } }

        /// <summary>
        /// 读取文件，若因文件被占用失败则重试（最多 3 次，间隔 100ms）
        /// </summary>
        private static string ReadFileWithRetry(string path)
        {
            for (int i = 0; i < 3; i++)
            {
                try { return File.ReadAllText(path, Encoding.UTF8); }
                catch (IOException) when (i < 2) { System.Threading.Thread.Sleep(100); }
            }
            return File.ReadAllText(path, Encoding.UTF8); // 最后一次不捕获
        }
    }

    // ═══════════════════════════════════════════
    // 武器效果配置（★ 修复热加载）
    // ═══════════════════════════════════════════
    public class WeaponEffectConfig
    {
        private static readonly string Path_ = System.IO.Path.Combine("tshock", "BarragePlugin", "WeaponEffects.json");
        private List<WeaponEffect> _data = new();
        private readonly object _lock = new();

        public void Load()
        {
            try
            {
                if (File.Exists(Path_))
                {
                    string raw = ReadFileWithRetry(Path_);
                    var parsed = JsonConvert.DeserializeObject<List<WeaponEffect>>(raw);
                    if (parsed != null)
                    {
                        lock (_lock) { _data = parsed; }
                    }
                }
                else
                {
                    CreateDefault();
                    return;
                }
                Save();
                TShock.Log.ConsoleInfo($"[弹幕插件] 已加载 {_data.Count} 条武器效果");
            }
            catch (Exception ex)
            {
                TShock.Log.ConsoleError($"[弹幕插件] 加载武器效果失败（保留旧配置）: {ex.Message}");
            }
        }

        /// <summary>★ 新增 Save 方法，与其他配置保持一致</summary>
        public void Save()
        {
            try
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path_)!);
                string json = JsonConvert.SerializeObject(_data, Formatting.Indented);
                File.WriteAllText(Path_, json, Encoding.UTF8);
            }
            catch (Exception ex) { TShock.Log.ConsoleError($"保存武器效果失败: {ex.Message}"); }
        }

        private void CreateDefault()
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path_)!);
            File.WriteAllText(Path_, @"[
  {
    ""物品ID"": 1,
    ""预设名"": ""示例预设"",
    ""触发概率"": 0.5,
    ""偏移X"": 0.0,
    ""偏移Y"": 0.0,
    ""自动瞄准"": false,
    ""需要敌怪"": false,
    ""索敌范围"": 600.0,
    ""武器弹幕作原始"": false
  }
]", Encoding.UTF8);
            Load();
        }

        public WeaponEffect? Get(int itemId) { lock (_lock) { return _data.Find(e => e.物品ID == itemId); } }

        private static string ReadFileWithRetry(string path)
        {
            for (int i = 0; i < 3; i++)
            {
                try { return File.ReadAllText(path, Encoding.UTF8); }
                catch (IOException) when (i < 2) { System.Threading.Thread.Sleep(100); }
            }
            return File.ReadAllText(path, Encoding.UTF8);
        }
    }

    // ═══════════════════════════════════════════
    // 召唤物配置
    // ═══════════════════════════════════════════
    public class SummonConfig
    {
        private static readonly string Path_ = System.IO.Path.Combine("tshock", "BarragePlugin", "SummonConfig.json");
        private SummonSettings _data = new();
        private readonly object _lock = new();

        public SummonSettings Settings { get { lock (_lock) return _data; } }

        public void Load()
        {
            try
            {
                if (File.Exists(Path_))
                {
                    string raw = ReadFileWithRetry(Path_);
                    var parsed = JsonConvert.DeserializeObject<SummonSettings>(raw);
                    if (parsed != null)
                    {
                        lock (_lock) { _data = parsed; }
                    }
                }
                else
                {
                    CreateDefault();
                    return;
                }
                Save();
                TShock.Log.ConsoleInfo($"[弹幕插件] 已加载 {_data.召唤物配置.Count} 种召唤物配置");
            }
            catch (Exception ex)
            {
                TShock.Log.ConsoleError($"[弹幕插件] 加载召唤物配置失败（保留旧配置）: {ex.Message}");
            }
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path_)!);
                string json = JsonConvert.SerializeObject(_data, Formatting.Indented);
                File.WriteAllText(Path_, json, Encoding.UTF8);
            }
            catch (Exception ex) { TShock.Log.ConsoleError($"保存召唤物配置失败: {ex.Message}"); }
        }

        private void CreateDefault()
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path_)!);
            File.WriteAllText(Path_, @"{
  ""启用"": true,
  ""召唤物配置"": [
    { ""召唤物ID"": 628, ""发射间隔毫秒"": 500, ""发射模式"": ""规律"", ""自动瞄准"": false,
      ""弹幕列表"": [
        { ""弹幕ID"": 297, ""伤害"": 40, ""速度"": 10.0, ""概率权重"": 1.0, ""持续时间(帧)"": 0 },
        { ""弹幕ID"": 1, ""伤害"": 20, ""速度"": 12.0, ""概率权重"": 1.0, ""持续时间(帧)"": 0 }
      ]
    }
  ]
}", Encoding.UTF8);
            Load();
        }

        public SummonEntry? GetEntry(int projectileType)
        {
            lock (_lock) { return _data.召唤物配置?.FirstOrDefault(e => e.召唤物ID == projectileType); }
        }

        private static string ReadFileWithRetry(string path)
        {
            for (int i = 0; i < 3; i++)
            {
                try { return File.ReadAllText(path, Encoding.UTF8); }
                catch (IOException) when (i < 2) { System.Threading.Thread.Sleep(100); }
            }
            return File.ReadAllText(path, Encoding.UTF8);
        }
    }
}