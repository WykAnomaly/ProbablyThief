# 深空当铺：可能是偷盗 / Probably Thief

《深空友人帐》的夜间外出扩展。

本模组为夜间外出增加新的地点、行动与事件，并让随行熟客的夜间特质在拾荒和零元购中产生实际效果。主模组负责特质定义、生成、等级、经验、邀请与档案显示；本模组负责这些特质的行为、零元购地点与行动结算。

## Mod 信息

```text
Mod ID      probably_thief
DLL         ProbablyThief.dll
命名空间    ProbablyThief
安装目录    Mods/ProbablyThief
```

依赖：

```text
deep_space_friend_book
```

主模组本身依赖 PhoneDTMF，因此电话邀请相关功能还需启用 PhoneDTMF。

## 主要功能

### 零元购商场

- 新增夜间外出地点「零元购商场」，由黑市熟人带入。
- 进入后选择目标区域：上层区住宅、上层区医院、配给站仓库、工程部、治安部仓库。
- 每次行动会在「有所收获」「触发事件」「一无所获」之间结算，并累积警戒值。
- 警戒值满后会被看守抓住：本次收获被没收、罚款、降低对应阵营声望。
- 包含多种随机事件与抉择，例如铤而走险、拿或放、天降之物、怠惰的看守、伪装、暂避锋芒、过路费。
- 每个区域有独立战利品池、事件池和阵营归属。

### 夜间特质效果

- 扩展《深空友人帐》的夜间特质：随行熟客的等级和效果会实际影响零元购行动。
- 黑市职业特质：无影手、大盗、善后人、惯犯、神偷。
- 拾荒客特质：谨小慎微、眼疾手快、废料淘金客、废料拆解工、拾荒大师、模组爱好者、破烂换钱。
- 进入夜间地点后显示随行熟客与当前生效的增益面板；面板高度会按内容自动适配。

### 数据外置

- `Data/Locations.json`：目标区域、阵营、战利品池、事件池。
- `Data/LootTables.json` / `Data/LootGroups.json`：战利品表与分组。
- `Data/Events.json`：事件定义与选项。
- `Localization/Loot.json` / `Localization/UI.json`：物品、地点与界面文本。

## 快捷键

- `F10`：打开 ProbablyThief 的设置/调试菜单；输入框处于输入状态时不会触发。

## 安装

1. 安装并启用《深空友人帐》（`deep_space_friend_book`）及 PhoneDTMF。
2. 将 `dist/ProbablyThief/` 内的全部文件放入：

```text
<游戏目录>\Mods\ProbablyThief\
```

3. 在 Mod 菜单中启用 `probably_thief`。

## 构建

需要 .NET SDK 与游戏 `Managed` 目录，并已安装《深空友人帐》。

```powershell
dotnet build .\ProbablyThief.csproj -c Release -p:ManagedDir="<游戏目录>\Probably Stolen_Data\Managed" -p:MainModDir="<游戏目录>\Mods\DeepSpaceFriendBook"
```

构建产物位于 `bin/Release/`；仓库中的 `dist/` 是最近一次构建。

## 授权范围

- `src/` 下由 WykAnomaly 原创的源代码：MIT。
- `Data/`、`Localization/` 下由 WykAnomaly 原创的 JSON 数据，以及由其源代码编译的 `ProbablyThief.dll`：MIT。
- `Textures/Items/` 下由 WykAnomaly 生成并选用的背景图：随本仓库以 MIT 授权。
- 文档、游戏本体、原版模组及第三方素材不在此授权范围内。
- 本模组依赖《深空友人帐》，其代码与素材版权归其作者；本仓库不包含主模组代码。

完整许可见 [LICENSE](LICENSE)。

## 来源与致谢

- 主模组：WykAnomaly，《深空友人帐 / Deep Space Friend Book》。
- 游戏：《深空当铺 / Probably Stolen》。
- 背景图由 MOSS 图像模型生成，经作者筛选后使用。
