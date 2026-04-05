using Newtonsoft.Json;
using TShockAPI;

namespace BarragePlugin;

public class Configuration
{
    #region 配置项
    [JsonProperty("插件开关")]
    public bool Enabled { get; set; } = true;

    [JsonProperty("默认弹幕ID")]
    public int DefaultProjId { get; set; } = 1;

    [JsonProperty("默认数量")]
    public int DefaultCount { get; set; } = 10;

    [JsonProperty("默认半径")]
    public float DefaultRadius { get; set; } = 50f;

    [JsonProperty("默认速度")]
    public float DefaultSpeed { get; set; } = 8f;

    [JsonProperty("默认伤害")]
    public int DefaultDamage { get; set; } = 20;

    [JsonProperty("最大允许数量")]
    public int MaxCount { get; set; } = 100;

    [JsonProperty("最大允许半径")]
    public float MaxRadius { get; set; } = 500f;
    #endregion

    #region 读写方法
    public void Write(string path)
    {
        string json = JsonConvert.SerializeObject(this, Formatting.Indented);
        File.WriteAllText(path, json);
    }

    public static Configuration Read(string path)
    {
        if (!File.Exists(path))
        {
            var config = new Configuration();
            config.Write(path);
            return config;
        }
        else
        {
            string json = File.ReadAllText(path);
            return JsonConvert.DeserializeObject<Configuration>(json) ?? new Configuration();
        }
    }
    #endregion
}