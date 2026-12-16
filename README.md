# Token May Cry · 魔人评分

[![Everywhere Mod](https://img.shields.io/badge/Everywhere-Mod-ff6fb5)](https://github.com/Sylinko/Everywhere)
[![Just for Fun](https://img.shields.io/badge/purpose-just%20for%20fun-9b5cff)](#-纯属娱乐--just-for-fun)
[![License MIT](https://img.shields.io/badge/license-MIT-4fc3ff)](LICENSE)
[![Version v1.2.2](https://img.shields.io/badge/version-v1.2.2-ff4fa3)](https://github.com/rabbitism/token-may-cry/releases)

给 Everywhere 的每一轮对话来一次浮夸的 Stylish Rank 结算：**D → C → B → A → S → SS → SSS**。

每轮对话结束后，插件会读取这一轮的 token 消耗、生成速度、思考量、工具调用、代码输出等指标，折算成一个“风格分”，然后**直接在聊天窗口内部**（输入框上方的右下角）铺开一张自动消失的评分卡——不会另开窗口：评级字母先像老虎机一样从低到高滚动，再「哐」地砸在卡片中央；随之而来的还有冲击波、火花、余烬、斜切红黑底板、旋转放射光、风格槽和逐项加分拆解。评级越高，特效越夸张。

> [!IMPORTANT]
> **纯属娱乐 · Just for Fun**
> 这是一个整活向模组：评分规则没有任何严谨性或科学依据，不代表对模型质量、费用或效率的真实评价，也不应用于任何严肃决策。灵感来自经典 Stylish Action 游戏的评级玩法；本项目与 Capcom 及《Devil May Cry》系列没有任何关联、赞助或背书，也未使用其美术或商标素材。

---

## 它长什么样

- **两种风格，随时切换**：默认是 **粉彩魔法少女** 风格——奶白圆角卡片、粉紫渐变字、心形星徽、飘浮爱心与闪烁星星、彩虹风格槽；在模组设置里可以切换到 **DMC 硬派 · 红黑斜切** 风格——黑红斜切卡片、Impact 大字、光轮 / 余烬 / 冲击波。卡片尺寸为原来的 70%（620×430 → 434×301 DIP），不再挡住半个聊天窗。
- **全新模组图标**：粉彩圆角徽章 + 戴皇冠的星星 + 粉色爱心 + `SSS` 小牌，小尺寸下也清晰可辨；粉彩风格的卡片标题旁也换成了同款心形星徽。
- **排名大字**：Impact 斜体大字，按等级使用灰 → 蓝 → 绿 → 金 → 橙 → 红 → 金红流光的配色；S 级以上自带旋转光轮、飘散余烬和呼吸辉光，SSS 还会抖屏、白闪、金色冲击波和斜向扫光。
- **评级头衔**：每个等级都有中英文双标题和一句随机吐槽。
- **左侧拆解栏**：`输出连击`、`深度思考`、`行云流水`、`武器切换`、`代码华彩`、`连段续接`、`段数如潮`、`无伤格挡`、`破绽`…… 每一项都显示加减了多少风格分；下方还有风格倍率、生成耗时、生成速度、调用/工具次数、输入/输出 token。
- **风格槽**：超过 65 / 130 / 200 / 275 / 350 / 425 分时跨过对应等级的刻度，分数数字会从 0 滚动到最终得分。
- **徽章**：`无伤`、`皇家护卫`、`魔人化`、`切武器`、`工具大师`、`疾风`、`代码华彩`、`连段`、`火力全开`、`中途取消`、`演出事故`、`空挥` 等。
- **历史与记录**：右上角显示最近 6 轮的评级小方块；打破个人最高分时头顶会闪 `NEW RECORD!`；连续拿到 S 及以上会显示 `STYLE STREAK ×N`。
- **自动消失**：整段演出约 7.2 秒，随后自动隐藏；卡片不参与命中测试，期间完全不拦截鼠标，也不会影响输入框和消息列表的操作。

---

## 配置项

打开 **Everywhere 主窗口 → 模组（拼图图标）→ 已安装 → Token May Cry → 设置**，找到「评分卡风格」下拉框：

| 选项 | 说明 |
| :--- | :--- |
| 粉彩魔法少女 · 粉紫星光 | 默认。奶白圆角卡片、Arial Rounded 圆体字、粉紫青彩虹渐变、飘浮爱心与闪烁星星、彩虹风格槽 |
| DMC 硬派 · 红黑斜切 | 黑红斜切卡片、Impact 斜体大字、光轮 / 余烬 / 冲击波 |

切换后立即生效（当前正在播放的卡片也会实时换装），并保存在模组数据目录的 `settings.json`：

```json
{
  "style": "magic"
}
```

`style` 取值为 `"magic"` 或 `"dmc"`；文件缺失或取值非法时回退到 `"magic"`。

---

## 一轮对话是怎么判定的？

插件同时使用两条路径，互为兜底：

1. **前景操作完成事件**：监听 `ChatContext` 的 `ForegroundOperationCompleted`（宿主内部事件，经反射挂载且随卸载反挂）。这是最准确的“这一轮答完了”信号，即使后台任务仍在运行也能准时结算。
2. **轮询兜底**：每 80ms 检查当前对话的 `IsBusy` 是否从 `true` 落到 `false`，并观察当前路径末尾是否出现了新的、刚完成的助手消息。

结算对象是：**当前选中路径上，最后一条用户消息之后的所有助手消息**。同一轮里因工具调用产生的多次模型调用、思考段、正文段、工具调用记录都会合并统计。刚启用插件、切换对话或切换分支时，旧的已完成回合会被记为基线，不会补发评分；如果启用插件时这一轮还在生成中，那么它结束后仍会正常评分。

如果助手回复被中途取消、或最后一条助手消息带错误，会分别追加 `-30` / `-25` 的固定扣分。

---

## 评分规则

设：

- `O` = 输出 token（`OutputTokenCount`）
- `R` = 思考 token（`ReasoningTokenCount`）
- `I` = 输入 token，`C` = 缓存命中输入 token，`F = max(0, I - C)` = 未命中缓存、需要重新读的输入
- `S` = 本轮累计生成耗时（`TotalGenerationSeconds`），`TPS = O / S`
- `calls` = 本轮助手消息条数（一次工具循环里多次模型调用会累加在同一条上；多条则额外加分）
- `tools` = 工具调用次数，`kinds` = 不同工具名数量
- `code` = 正文里的代码块数量（按成对的 ``` 计）
- `spans` = 本轮所有思考 / 正文 / 工具调用片段总数

### 加分项（原始分）

| 项目 | 公式 | 直觉 |
| :--- | :--- | :--- |
| 输出连击 | `55 × log10(1 + O / 300)` | 输出越多连击越长；对数增长，长回答也追得上短回答 |
| 深度思考 | `34 × log10(1 + R / 200)` | 思考 token 是魔人槽，越想越燃 |
| 行云流水 | `30 × clamp((TPS - 80) / 240, 0, 1)` | 80 token/s 得 0 分，320 token/s 及以上拿满 30 分 |
| 武器切换 | `4 × min(tools, 10) + 4 × min(kinds, 5)` | 工具调用像换武器，花样越多越华丽 |
| 代码华彩 | `4 × min(code, 5)` | 代码块是收尾大招 |
| 连段续接 | `5 × min(calls - 1, 5)` | 一轮里多段助手消息 = 连段没有断 |
| 段数如潮 | `0.5 × min(spans, 30)` | 思考 / 正文 / 工具片段越多，命中数越高 |
| 无伤格挡 | `8 × (C / I) + 8`（当缓存率 ≥ 98% 且 `I ≥ 8000`） | 缓存命中相当于皇家护卫，几乎不花新输入就是无伤 |
| 破绽 | `-min(35, 10 × log10(1 + F / 2000))` | 未命中缓存、要重新读的输入越多越像“挨打” |

### 风格倍率

```
倍率 = 1 + 0.04 × min(tools, 5)
         + 0.03 × min(code, 4)
         + 0.04 × min(calls - 1, 4)
         + 0.02 × min(kinds, 4)
```

最终分：

```
得分 = max(0, round(原始分 × 倍率 + 固定扣分))
```

也就是说：**光烧 token 不一定高分**——输出多、想得深、手速快、工具和代码花样多、缓存命中高，才会滚出夸张的大数字；上下文塞了一堆新东西却只回几句话，会被“破绽”拖下来。

### 评级表

| 评级 | 所需分数 | 中文头衔 | 英文头衔 | 备注 |
| :---: | :---: | :--- | :--- | :--- |
| D | 0 – 64 | 惨淡收场 | DISMAL | 灰白配色，只有轻微冲击波 |
| C | 65 – 129 | 敷衍了事 | CRUEL | 冷蓝配色 |
| B | 130 – 199 | 有点东西 | BADASS | 绿色配色 |
| A | 200 – 274 | 天启连击 | APOCALYPTIC | 金色配色，开始出现放射光 |
| S | 275 – 349 | 狂野终结 | SAVAGE! | 橙色，光轮 + 余烬 + 强化辉光 |
| SS | 350 – 424 | 病态操作 | SICK SKILLS!! | 猩红，双层反向光轮 + 更多火花 |
| SSS | ≥ 425 | 燃尽全场 | SMOKIN' SEXY STYLE!!! | 金红流光、抖屏、三圈冲击波、满屏火花 |

风格槽的满格参考分是 450；越接近 SSS 顶端，槽越满。

用本机真实历史对话抽样校准过：普通一轮大多落在 B / A，认真干活的长回合能到 S，做得又多又快的偶尔 SS，SSS 属于传说时刻（大输出 + 长思考 + 多工具 + 高缓存 + 高语速同时出现）。

---

## 本地记录

插件只在自己的 `DataDirectory` 下写一个很小的 `record.json`：

```json
{
  "bestScore": 381,
  "bestRank": "SS",
  "totalRounds": 42,
  "streak": 2,
  "recentRanks": ["B", "A", "S", "SS", "SS"]
}
```

用于显示最高分、连续 S 次数和右上角历史评级。除此之外**不读取聊天内容以外的文件、不联网、不上传任何数据**。

---

## 开发者演示模式

没有对话也能看效果：

- 在模组的 `DataDirectory`（`~/.everywhere/mods-data/rabbitism.token-may-cry/`）里放一个空的 `demo.flag` 文件并重新加载模组；
- 或者设置环境变量 `TOKEN_MAY_CRY_DEMO=1` 后启动；
- 以 `--dev-host` 启动 Everywhere（Mod Dev Host 即如此启动）时也会自动进入演示；如果 DevHost 里没有聊天窗口，会临时创建一个深色的「Chat Preview Host (DevHost)」预览窗口来承载卡片（仅演示模式、仅 DevHost；正式模式永远不会新建窗口）。

演示模式每约 8.4 秒播放一轮示例评分（从 S 开始循环：S → SS → SSS → D → C → B → A），不写入 `record.json`。删掉 `demo.flag` 并重新加载模组即可回到正常评分。

## 构建与打包

要求 .NET 11 SDK，并且本机已安装 Everywhere（默认 `C:\Program Files\Everywhere`，可在 `pack.json` 的 `host` 修改）。

```powershell
cd TokenMayCry
./pack.ps1
```

产物：

- `stage/`：已校验的解包目录（含宿主生成的 `mod.json`）
- `dist/rabbitism.token-may-cry-1.2.2.zip`：可导入的模组包

评分逻辑的纯逻辑自检：

```powershell
dotnet run --project ScoreLab -c Release
```

它会验证评级阈值、单调性（输出 / 思考 / 缓存 / 工具越多分越高）、取消与错误扣分、空回复 D 级，以及七档演示预设是否落在预期评级。

## 兼容性与实现说明

- 目标宿主：`1.0.0-canary.20261214.40` 起，`net11.0-windows10.0.19041.0`，Avalonia 12.2.0.1。
- 编译期引用宿主程序集（`Private=false`），不随包分发任何宿主 DLL。
- 界面全部用 C# 直接绘制（`Control.Render` + `DrawingContext`），没有 XAML、图片或外部字体文件；字体使用系统自带的 Impact、Microsoft YaHei UI 与 Bahnschrift。
- 评分卡不是独立窗口：插件定位 `Everywhere.Views.ChatWindow`，把一个 `RankRevealControl` 追加到其 `Content` 根 `Panel` 的子级末尾（若未来 `Content` 不是 `Panel`，会退化为包一层 `Grid`），设置右下对齐、`IsHitTestVisible=false`，演出结束后 `IsVisible=false`。内部按 620×430 设计坐标绘制，再整体缩放 0.70 到 434×301 DIP。因此卡片天然被聊天窗口裁剪、跟随窗口移动/最小化，也不会出现在任务栏或 Alt+Tab 里。
- 卸载时会 `Stop()` 动画计时器、从根 `Panel` 移除控件（或还原被包裹的原始 `Content`），并对称反挂 `ForegroundOperationCompleted`；所有定时器都在 `DisposeAsync` / `DisposeUi` 中释放。`record.json` 使用源生成的 `JsonSerializerContext`，不触碰全局 `JsonSerializerOptions.Default`。
- 配置项通过宿主公开的 `IModSettingsRegistry.Register(context, () => SettingsItems)` 注册为标准的 `SettingsSelectionItem`，不依赖 Mod SDK 的源生成器；`settings.json` 同样使用独立的源生成 `JsonSerializerContext`。
- 依赖 `ForegroundOperationCompleted` 这个非公开事件做精确触发，但它是**可选增强**：事件缺失时会自动退回纯 `IsBusy` 轮询。

## 目录结构

```
TokenMayCry/
├─ TokenMayCry.csproj        模组工程
├─ TokenMayCryMod.cs         IMod 入口
├─ TokenMayCrySession.cs     轮询 / 事件 / 注入聊天窗口 / 演示轮播 / 记录
├─ RoundMetricsExtractor.cs  从聊天数据聚合一轮指标
├─ StyleScore.cs             评分公式
├─ StyleRank.cs              评级、头衔、吐槽
├─ RankRevealControl.cs      全部动画与绘制
├─ TokenMayCryRecord.cs      本地记录与源生成 JSON 上下文
├─ TokenMayCrySettings.cs    风格配置（magic / dmc）与模组设置项
├─ DemoRounds.cs             七档演示预设
├─ ScoreLab/                 纯逻辑自检程序
├─ tools/ModPacker/          通过宿主 Packaging 程序集生成并校验 mod.json
├─ Assets/Icon.svg
├─ pack.json / pack.ps1
└─ README.md / LICENSE
```

## 许可

MIT

## 标签 / Tags

`#EverywhereMod` `#Everywhere` `#TokenMayCry` `#JustForFun` `#纯属娱乐` `#整活` `#StylishRank` `#TokenUsage` `#Gamification` `#Avalonia`

> 再次强调：**Token May Cry 纯属娱乐**，图一乐就好。