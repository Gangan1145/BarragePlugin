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
                    string raw = File.ReadAllText(Path_, Encoding.UTF8);
                    lock (_lock)
                    {
                        _data = JsonConvert.DeserializeObject<Dictionary<string, Preset>>(raw) ?? new();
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
            catch (Exception ex) { TShock.Log.ConsoleError($"加载预设失败: {ex.Message}"); }
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path_)!);
                File.WriteAllText(Path_, JsonConvert.SerializeObject(_data, Formatting.Indented), Encoding.UTF8);
            }
            catch (Exception ex) { TShock.Log.ConsoleError($"保存预设失败: {ex.Message}"); }
        }

        private void CreateDefault()
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path_)!);
            File.WriteAllText(Path_, @"{
  ""示例预设"": {
    ""原始弹幕"": { ""弹幕ID"": 100, ""速度X"": 5.0, ""速度Y"": 0.0, ""数量"": 3, ""散布范围"": 20.0, ""X轴偏移"": 0.0, ""Y轴偏移"": 0.0, ""伤害"": 30, ""持续时间(帧)"": 0 },
    ""子弹幕"": { ""是否触发"": true, ""子弹幕ID"": 20, ""数量"": 2, ""速度X"": 3.0, ""速度Y"": 3.0, ""伤害"": 15, ""散布角度"": 30.0, ""持续时间(帧)"": 0 },
    ""分裂弹"": { ""是否触发"": true, ""分裂次数"": 2, ""分裂间隔(ms)"": 500, ""分裂速度X"": 0.0, ""分裂速度Y"": 0.0, ""启用差度位"": true, ""差度位始角"": 0.0, ""差度位射数"": 8, ""差度位射角"": 45.0, ""差度位半径"": 50.0, ""启用差度"": false, ""差度射数"": 0, ""差度射角"": 0.0, ""启用差位"": false, ""差位射数"": 0, ""差位偏移X"": 0.0, ""差位偏移Y"": 0.0 },
    ""延时(ms)"": 0, ""加血量"": 0, ""伤害半径"": 0.0, ""范围伤害"": 0, ""Buff ID"": 0, ""Buff时长(秒)"": 0, ""召唤怪物ID"": 0, ""召唤总数"": 0, ""立即消失"": false, ""发射原始"": true, ""自动瞄准"": false
  }
}", Encoding.UTF8);
            Load();
        }

        public Preset? Get(string name) { lock (_lock) { _data.TryGetValue(name, out var p); return p; } }
    }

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
                    string raw = File.ReadAllText(Path_, Encoding.UTF8);
                    lock (_lock) { _data = JsonConvert.DeserializeObject<List<WeaponEffect>>(raw) ?? new(); }
                }
                else
                {
                    Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path_)!);
                    File.WriteAllText(Path_, @"[ { ""物品ID"": 1, ""预设名"": ""示例预设"", ""触发概率"": 0.5, ""偏移X"": 0.0, ""偏移Y"": 0.0, ""自动瞄准"": false, ""需要敌怪"": false, ""索敌范围"": 600.0 } ]", Encoding.UTF8);
                    Load();
                }
                TShock.Log.ConsoleInfo($"[弹幕插件] 已加载 {_data.Count} 条武器效果");
            }
            catch (Exception ex) { TShock.Log.ConsoleError($"加载武器效果失败: {ex.Message}"); }
        }

        public WeaponEffect? Get(int itemId) { lock (_lock) { return _data.Find(e => e.物品ID == itemId); } }
    }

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
                    string raw = File.ReadAllText(Path_, Encoding.UTF8);
                    lock (_lock) { _data = JsonConvert.DeserializeObject<SummonSettings>(raw) ?? new(); }
                }
                else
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
                Save();
                TShock.Log.ConsoleInfo($"[弹幕插件] 已加载 {_data.召唤物配置.Count} 种召唤物配置");
            }
            catch (Exception ex) { TShock.Log.ConsoleError($"加载召唤物配置失败: {ex.Message}"); }
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path_)!);
                File.WriteAllText(Path_, JsonConvert.SerializeObject(_data, Formatting.Indented), Encoding.UTF8);
            }
            catch (Exception ex) { TShock.Log.ConsoleError($"保存召唤物配置失败: {ex.Message}"); }
        }

        public SummonEntry? GetEntry(int projectileType)
        {
            lock (_lock) { return _data.召唤物配置?.FirstOrDefault(e => e.召唤物ID == projectileType); }
        }
    }
}