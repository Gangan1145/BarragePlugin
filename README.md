# BarragePlugin 弹幕释放器

- 作者: 淦
- 通过指令以玩家或怪物为中心释放弹幕，支持速度XY、数量、范围、XY偏移、伤害、范围伤害、延时、Buff、召唤怪物、弹幕分裂、原始弹幕开关、立即消失等高级功能，并提供预设配置与重载。

## 指令

### 玩家中心指令 `/bp`

| 语法 | 权限 | 说明 |
|------|------|------|
| `/bp <弹幕ID> [速度X] [速度Y] [数量] [范围] [X偏移] [Y偏移] [伤害] [范围伤害] [伤害半径] [玩家名] [延时(ms)] [Buff ID] [Buff时长(秒)] [召唤怪物ID] [召唤总数] [分裂个数] [分裂速度X] [分裂速度Y] [分裂间隔X] [分裂间隔Y] [散射角度] [发射原始(1/0)] [立即消失(1/0)]` | `barrage.use` | 以玩家为中心释放弹幕；不指定玩家名时默认为自己，指定其他玩家需要额外权限 `barrage.others`。 |
| `/bp preset <预设名> [玩家名]` | `barrage.use` | 使用预设配置以玩家为中心释放弹幕（预设名需在配置文件中定义）。 |

### 怪物中心指令 `/bn`

| 语法 | 权限 | 说明 |
|------|------|------|
| `/bn <弹幕ID> [速度X] [速度Y] [数量] [范围] [X偏移] [Y偏移] [伤害] [范围伤害] [伤害半径] <NPC ID> [延时(ms)] [Buff ID] [Buff时长(秒)] [召唤怪物ID] [召唤总数] [分裂个数] [分裂速度X] [分裂速度Y] [分裂间隔X] [分裂间隔Y] [散射角度] [发射原始(1/0)] [立即消失(1/0)]` | `barrage.use` | 以怪物（NPC）为中心释放弹幕，NPC ID 必须为纯数字（如 2）。 |
| `/bn preset <预设名> <NPC ID>` | `barrage.use` | 使用预设配置以怪物为中心释放弹幕。 |

### 其他指令

| 指令 | 权限 | 说明 |
|------|------|------|
| `/bpreload` | `barrage.use` | 重新加载预设配置文件（`tshock/BarragePlugin/Presets.json`），无需重启服务器。 |

> **权限补充**：
> - `barrage.use`：允许使用 `/bp`、`/bn` 及 `/bpreload` 指令。
> - `barrage.others`：允许在 `/bp` 指令中指定其他玩家为中心（未拥有时只能对自己使用）。

## 配置

> 配置文件位于 `tshock/BarragePlugin/Presets.json`。首次启动插件会自动生成该文件（内容为空）。修改后执行 `/bpreload` 即可生效。

```json5
{
  "默认弹幕": {
    "ProjectileId": 100,
    "VelocityX": 0,
    "VelocityY": 0,
    "Count": 1,
    "Range": 0,
    "OffsetX": 0,
    "OffsetY": 0,
    "Damage": 0,
    "AreaDamage": 0,
    "DamageRadius": 0,
    "Delay": 0,
    "BuffId": 0,
    "BuffDuration": 0,
    "SpawnNpcId": 0,
    "SpawnNpcCount": 0,
    "SplitCount": 1,
    "SplitVelX": 0,
    "SplitVelY": 0,
    "SplitSpreadX": 0,
    "SplitSpreadY": 0,
    "ScatterAngle": 0,
    "ShootOriginal": true,
    "InstantDestroy": false
  },
  "散射火球": {
    "ProjectileId": 101,
    "VelocityX": 5,
    "VelocityY": 0,
    "Count": 1,
    "Range": 30,
    "Damage": 20,
    "AreaDamage": 30,
    "DamageRadius": 100,
    "SplitCount": 5,
    "ScatterAngle": 90,
    "ShootOriginal": true
  },
  "召唤阵": {
    "ProjectileId": 102,
    "VelocityX": 0,
    "VelocityY": 0,
    "Count": 1,
    "Range": 0,
    "SpawnNpcId": 1,
    "SpawnNpcCount": 5,
    "SplitCount": 1,
    "ShootOriginal": false,
    "InstantDestroy": true
  }
}
```
- **预设名称**：任意字符串，用于 /bp preset 或 /bn preset 调用。

- 所有字段均为可选，缺失时使用默认值（如 0、1、true 等）。

- **分裂参数详解**：

`SplitCount`：分裂个数（包括基础弹幕，若 ShootOriginal=true 则总数 = Count + (SplitCount-1)；否则总数 = SplitCount-1）。

`SplitVelX / SplitVelY`：分裂弹基准速度（若不指定则使用基础速度）。

`SplitSpreadX / SplitSpreadY`：均匀间隔模式下，分裂弹速度在基准速度上按等差数列偏移。

`ScatterAngle`：角度散射模式下，分裂弹均匀分布在基准速度方向两侧的总角度（度）。

`速度模式优先级`：SplitVel 非零 → 精确基准速度；ScatterAngle>0 → 角度散射；SplitSpread 非零 → 均匀间隔；否则所有分裂弹速度等于基准速度。

`ShootOriginal`：是否发射原始弹幕（1=是，0=否）。

`InstantDestroy`：弹幕生成后是否立即消失（1=是，0=否），范围伤害、Buff、召唤怪物等效果仍会触发。

## 更新日志

### v2026.3.18.3
- 修复立即消失功能，确保弹幕生成后真正消失，不影响范围效果。

### v2026.3.18.2
- 新增原始弹幕开关，可控制是否发射基础弹幕。

### v2026.3.18.1
- 改进分裂逻辑：分裂弹速度可独立设置，并支持均匀间隔与角度散射模式。
- 修复参数解析 bug，确保零值参数正确占位。

### v2026.3.17.6
- 新增分裂弹独立速度设置，支持精确速度控制。

### v2026.3.17.5
- 修复 buff 参数为 0 时后续参数失效的问题。

### v2026.3.17.4
- 新增弹幕分裂功能（随机偏差/均匀间隔/角度散射）。
- 修复连续释放功能（后因稳定性问题移除）。

### v2026.3.17.3
- 回退稳定版本，移除连续释放功能。

### v2026.3.17.2
- 新增召唤怪物功能（总数控制）。

### v2026.3.17.1
- 新增弹周 Buff 功能。

### v2026.3.17.0
- 现有功能：玩家/NPC中心弹幕、速度XY分量、数量、范围、XY偏移、伤害、范围伤害、延时、预设配置、重载指令。

### v2026.3.16.4
- 新增预设配置文件及 /bpreload 重载指令。

### v2026.3.16.3
- 修复 AI 索引越界错误（临时版本，后回滚）。

### v2026.3.16.2
- 尝试添加 AI 参数（后因兼容性问题移除）。

### v2026.3.16.1
- 将弹幕方向控制改为直接指定速度XY分量（移除角度参数）。

### v2026.3.16.0
- 新增角度参数控制弹幕方向（后经调整）。

### v2026.3.15.7
- 新增延时发射功能（毫秒单位）。

### v2026.3.15.6
- /bn 指令仅接受纯数字 NPC ID（移除 npc: 前缀）。

### v2026.3.15.5
- 新增范围伤害（原爆炸伤害）及伤害半径参数。

- 将 /barrage 拆分为 /bp 和 /bn 两个独立指令。

### v2026.3.15.4
- 新增 X/Y 轴固定偏移功能。

### v2026.3.15.3
- 移除友善/敌对功能，简化参数。

### v2026.3.15.2
- 新增伤害参数。

### v2026.3.15.1
- 尝试添加友善/敌对区分（后移除）。

### v2026.3.15.0
- 初始版本：支持以玩家或怪物为中心释放弹幕，具备速度、数量、散布范围等基础功能。

## 反馈

- 优先提交 Issue → [共同维护的插件库](https://github.com/ICU-Club/BarragePlugin.git)
- TShock 官方 QQ 群：816771079
