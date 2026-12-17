# 厨房暖暖 · `LevelBrowser` 风格原生卡通 UI 改造计划

2026-12-17 · 已合并至 `master` · 阶段 1–4 改造、实机打磨与旧位图资源清理均已完成

**目标体验**　让厨师选择网格（`ChefGrid`）拥有与 [Overcooked2-LevelBrowser](../../../Overcooked2-LevelBrowser/) 一致的《胡闹厨房 2》原生卡通浮雕视觉质感——圆润抗锯齿的渐变画板、倾斜 1° 带厨师帽徽章的立体横幅、白底冰蓝渐变浮雕卡片、清晰的立体按压按钮与状态色反馈——同时完整保留 `DIYChefFastInit` 独有的 **1–4 人同屏并行选人、512×512 实时动画预览、独立换帽、12 语种与三场景入口（主菜单 / 街机大厅 / 世界地图）**。

---

## 1. 现状诊断：为什么 `LevelBrowser` 的 UI 观感明显更好

对照 [Overcooked2-LevelBrowser/src/UI/NativePanel.cs](../../../Overcooked2-LevelBrowser/src/UI/NativePanel.cs)、[PanelGraphic.cs](../../../Overcooked2-LevelBrowser/src/UI/PanelGraphic.cs) 与当前 [ChefGridMenu.cs](../../ChefGrid/ChefGridMenu.cs)、[ChefGridTheme.cs](../../ChefGrid/Layout/ChefGridTheme.cs)，核心差距集中在五个方面：

| 维度 | 当前 `ChefGrid` | `Overcooked2-LevelBrowser` | 观感差异 |
| --- | --- | --- | --- |
| 参考坐标系 | `1280×720` | `1920×1080` | 高分参考画布下圆角、阴影、描边与字号精细度明显更高 |
| 图形绘制原语 | 普通 `UnityEngine.UI.Image`（纯色直角矩形）+ 内嵌单张位图背景 `GridBackgroundFlat.png` + `bundle24` 标题图 | 自研 `PanelGraphic : MaskableGraphic` 程序化矢量 Mesh（36 段圆角、垂直线性渐变、`1.1px` 抗锯齿羽化边缘、矢量图标） | 零锯齿、零拉伸失真、支持统一圆角与渐变质感，无需外部贴图或脆弱的 `FitVisibleArtwork` 透明边裁剪 |
| 层次与立体感 | 扁平半透蓝灰格子 + 4 条直角粗框拼成的选中边框 + 平面细线滚动条 | **三层主画板**（深蓝底影 `Depth` + 亮白高光边 `Rim` + 冰蓝渐变面板 `Panel`）+ 左上角倾斜 `+1°` 立体徽章横幅 + 所有卡片/按钮均带 `5–6px` 立体厚度阴影 | 具备原版《胡闹厨房 2》典型的卡通厚涂与塑料浮雕层次 |
| 信息布局 | 1–4 人统一“上网格 + 下窄详情条”；1 人模式下 15 列宽网铺满后下方预览显得孤立松散 | 清晰的**主内容卡墙 + 右侧独立白色浮雕详情卡**，内置分隔线与全宽确认大按钮 | 视觉焦点明确、主次分明、留白呼吸感强 |
| 字体与状态色 | 全部动态 OS 字体 + 单一蓝灰控件色 | 克隆原版 `T17Text` 卡通粗圆字体 + 明确的**三态色板**（冰蓝空闲 / 海蓝选中 / 琥珀橙聚焦）+ 半透深青锁定遮罩 | 原版融合度极高，悬停/聚焦/锁定/就绪一眼可辨 |

---

## 2. 关键架构边界：移植什么，绝不能照搬什么

### 2.1 必须保持独立的 `ChefGrid` 架构（不可照搬 `LevelBrowser` 的部分）

`LevelBrowser` 是**单焦点菜单**（全屏同时只有一个 `EventSystem.currentSelectedGameObject`，由 P1/房主控制），因此可以克隆 `FrontendOptionsMenu` 并依赖 `T17Button.navigation` 与 `T17ScrollView`。

`ChefGrid` 的场景与并发模型完全不同，**不得**改为克隆 `FrontendOptionsMenu` 或交由单一 `EventSystem` 驱动：

1. **1–4 位本地玩家同屏并行操作**：Unity `EventSystem` 每帧只能持有一个焦点对象，必须继续由 `ChefGridMenu` + [ChefGridControls.cs](../../ChefGrid/Input/ChefGridControls.cs) + [ChefGridReadySet.cs](../../ChefGrid/Input/ChefGridReadySet.cs) 驱动多光标并行移动、换帽与确认。
2. **三场景统一根画布**：`ChefGrid` 同时服务主菜单（`FrontendChefMenu`）、街机大厅（[ChefGridLobbyMenu.cs](../../ChefGrid/Lobby/ChefGridLobbyMenu.cs)）与世界地图暂停界面（[ChefGridWorldMap.cs](../../ChefGrid/Lobby/ChefGridWorldMap.cs)），并非每个场景都有 `FrontendOptionsMenu`。保留独立顶层 `ScreenSpaceOverlay` 画布（`sortingOrder = 2000`）才能避免嵌套画布缩放错乱并保持三场景一致。
3. **既有输入保护与异常降级不变量**：完整保留 [ChefGridEngagementGuard.cs](../../ChefGrid/Input/ChefGridEngagementGuard.cs)（防副玩家被 `Esc`/`B` 踢出）、[ChefGridFrontendUpdate.cs](../../ChefGrid/Lobby/ChefGridFrontendUpdate.cs)（恢复停摆的 `FrontendRootMenu.Update`）、[ChefGridPauseGuard.cs](../../ChefGrid/Lobby/ChefGridPauseGuard.cs)（排空世界地图暂停键）以及初始化/运行期异常自动退回原版轮播菜单的安全网。
4. **x87 浮点一致命中边界**：继续由纯托管无 Unity 依赖的 [ChefGridPanelLayout.cs](../../ChefGrid/Layout/ChefGridPanelLayout.cs) 统一输出渲染矩形与鼠标命中区域，保持离线回归测试（`ChefGridRegression`）可独立验证。
5. **非 UI 子系统零改动**：`prefer.txt`、`ResourceCache`、`PackageStore`、`SteamAppearance`、`PlayerHats`、`ChefGridPortraits`、`ChefGridLivePreview`、`ChefGridAlphaMask` 均保持原契约不变。

### 2.2 完整移植的 `LevelBrowser` 视觉与交互语言

将 `LevelBrowser` 的**渲染原语、视觉层次、色板体系、比例节奏与声音/悬停反馈**完整引入 `ChefGrid`，实现“外表与 `LevelBrowser` 一脉相承、内核保留多人并行能力”的融合方案。

---

## 3. 视觉设计规范（`1920×1080` 参考画布）

### 3.1 统一色板（与 `LevelBrowser` 对齐 + 玩家围巾色融合）

| 语义角色 | 顶部色 / 主色 | 底部色 / 渐变终点 | 立体底影 (`Depth`) | 用途 |
| --- | --- | --- | --- | --- |
| 全屏渐变背景 | `#318f93`（可配 0.88–0.94 alpha） | `#00112d` | — | 取代当前黑灰半透遮罩，营造原版深海青蓝氛围 |
| 主画板外框 | `#f3fdff`（Rim 白边，7px） | `#f3fdff` | `#092e45`（下偏 12px） | 主容器大外框（圆角 `36px`） |
| 主画板底面 | `#e6f8ff` | `#90cde9` | — | 主容器内底面（圆角 `30px`） |
| 顶部倾斜横幅 | `#48d0e1` | `#2099be` | `#216e98`（下偏 7px） | 左上角倾斜 `+1°` 徽章横幅（圆角 `22px`） |
| 浮雕白卡 / 普通厨师格 | `#ffffff` | `#eefaff` | `#68a4c4` / `#6eaacc`（下偏 5–6px） | 厨师头像卡格、详情白卡、玩家子卡 |
| 主文字 / 辅助文字 / 分隔线 | `#144565`（Ink） | `#427892`（副文案） | `#cde7f1`（2px 细分隔线） | 厨师名、类型、序号与卡片内部分区 |
| 焦点 / 悬停强调态 | `#ffb745` | `#ff8628` | `#cc661d`（Rust） | 按钮悬停、单人模式当前选中卡、交互反馈 |
| 次级激活 / 默认按钮 | `#3284ad` | `#216e98` | `#17557d` | 确认按钮默认态、返回按钮、滚动条滑块 |
| 玩家已就绪态（Ready） | `#39b87c` | `#238f5d` | `#176340` | 玩家确认就绪后的徽章与状态反馈 |
| 未解锁遮罩 | `rgba(8,61,89,0.48)` | `rgba(5,41,64,0.83)` | — | 未解锁官方厨师格覆盖层 + 矢量锁图标 |
| 滚动条轨道 / 滑块 | 轨道 `#98cfe5` | 滑块 `#216e98` | — | 圆角胶囊滚动条（宽度 `12px`，圆角 `6px`） |

**玩家围巾色融合规则**：
- 保留现有的 `SelectedChefData.Colour.MaskColour` 提亮策略，但不再直接涂成刺眼的纯平实色方块：
  - 将玩家色自动派生为三阶色组：**顶面高光**（略提亮）、**底面主色**（原提亮色）、**立体底影**（亮度 × 0.62）；
  - **2–4 人模式**：每个玩家面板顶部状态栏与当前选中格使用该玩家围巾色的立体渐变 + 3px 白色内描边，确保 4 人同屏一眼分清各自光标；
  - **1 人模式**：选中卡与焦点按钮默认采用 `LevelBrowser` 标志性的琥珀橙渐变（`#ffb841 → #ff872a`），玩家顶栏保留围巾色徽章点缀（也可在决策阶段确认是否 1 人也统一用玩家围巾色）。

### 3.2 矢量绘制原语：`ChefGridGraphic : MaskableGraphic`

参照 `Overcooked2-LevelBrowser/src/UI/PanelGraphic.cs` 新建 [ChefGridGraphic.cs](../../ChefGrid/Layout/ChefGridGraphic.cs)，零贴图依赖、支持 `.NET 3.5` / `C# 7.3`：

- **`Shape.Box`**：36 段圆角抗锯齿矩形（边缘 `1.1px` Alpha 羽化），支持垂直线性渐变（`top` → `bottom`）与可选纹理（`Texture`）居中裁切圆角绘制（可直接用于圆角裁剪的 128×128 厨师小图，避免额外 `Mask` 模板缓冲开销）。
- **`Shape.TopRoundedBox`**：仅顶部两角圆角、底部平直的矩形，用于多人卡片顶部的玩家状态色带。
- **`Shape.Lock`**：纯矢量锁头图形（拱形锁梁 + 圆角锁体），用于未解锁官方厨师占位格。
- **`Shape.Check`**：纯矢量圆润对勾，用于玩家已确认（READY）状态徽章。
- **`Shape.ChevronLeft` / `Shape.ChevronRight`**：纯矢量圆角左右箭头，替代换帽控件里单薄的 `‹` / `›` 字符。
- **矢量厨师帽徽章**：复用 `LevelBrowser` 横幅左侧由 4 个白色圆角块 + 1 条青色接缝组成的经典厨师帽几何体，天然契合“厨房暖暖 / 选择厨师”主题。

> **为什么不用 `RectMask2D` / `Mask` 裁切每个格子？**  
> 15×4 = 60 个格子若各自挂 `Mask` 会显著增加 stencil DrawCall 与合批打断；直接让 `ChefGridGraphic` 用 `Texture`（小图 `Texture2D`）在 `OnPopulateMesh` 里做圆角顶点与 UV 映射，**无需任何模板遮罩**，零额外材质、零额外 RenderTexture，且完全兼容 `Unity 2017.4`！

### 3.3 字体策略（兼顾原版卡通感与 12 语种/自定义目录名不缺字）

- **标题与固定 UI 文本（优先原版卡通字体）**：
  - 尝试从当前场景已加载的 `T17Text`（如 `FrontendRootMenu` / `InGameCustomisation` / `PauseMenu`）中只读提取其 `font` 引用（不克隆整个菜单行为，不修改原对象），用于顶部大横幅、玩家状态条、确认/返回大按钮、胶囊标签。
  - 若当前场景未能找到可用原版字体，自动回退至 `Font.CreateDynamicFontFromOSFont(I18n.GetUiOsFontCandidates(I18n.CurrentLanguage), ...)`。
- **动态厨师名与自定义帽子名（高可读性 + 全字符集防方块）**：
  - 第三方 DIY 厨师目录名与自定义帽子名可能包含生僻汉字、假名、韩文、西里尔字母、Emoji 或特殊符号，原版装饰字库往往缺字或小字号糊成一团。
  - 厨师名、自定义帽子名与小号按键提示行继续使用 `I18n.GetUiOsFontCandidates` 动态系统字体（28–36px 高清渲染），保证 12 语种与任意自定义名称清晰锐利、永不出“豆腐块”。
- **文本清晰度**：大号白色标题（如横幅标题、确认大按钮）可选加一层极简 `Shadow`（偏移 `(0, -2)`，`rgba(9,46,69,0.45)`），进一步贴近原版 UI 质感。

---

## 4. 布局蓝图（1 人双栏精品布局 + 2–4 人并排浮雕卡）

画布统一采用 `1920×1080`（`ScaleWithScreenSize` + `Expand`），主画板坐标与 `LevelBrowser` 保持一致：`x=48, y=56, w=1824, h=888`（底部保留 `y=956..1040` 给操作提示与返回栏，视觉比例高度统一）。

### 4.1 顶栏与底部通用区域

- **左上倾斜横幅**（`x=30, y=31, h=100`, `rotation=+1°`）：白色矢量厨师帽 + 标题 `选择厨师 · 68 位厨师`（宽度随标题文字长度自适应，如 460–640px）。
- **右上状态胶囊**（`y=77, h=54`, 靠右对齐至 `x=1836`）：
  - 单人模式：显示当前定位/来源概览（例如 `12 / 68` 胶囊或当前厨师类型胶囊）；
  - 多人模式：显示团队就绪进度胶囊（例如 `1 / 3 已确认`，全员就绪前海蓝，就绪时高亮），让 4 人房间状态一目了然。
- **底部栏**（`y=966, h=60`）：
  - 左侧：圆角立体 `返回 P1` 按钮（`x=48, w=210, h=58`，带手柄图标或 `Esc` 键帽胶囊，悬停变琥珀橙）；
  - 中/右侧：简洁操作提示胶囊条（例如 `↑↓←→ / 鼠标 选人 · 切菜键 换帽 · Enter/A 确认`），跟随 P1 当前输入设备动态显示。

### 4.2 单人模式（1P）：`LevelBrowser` 经典“左卡墙 + 右浮雕详情卡”

单人模式占绝大多数日常使用场景，彻底告别旧版“15 列极细长条 + 下方孤立小图”的失衡布局，改为与 `LevelBrowser` 同构的双栏黄金比例：

```text
+---------------------------------------------------------------------------------+
| [🎩 选择厨师 · 68 位厨师] (倾斜+1°)                         [P1 选择中 · 12/68]  |
+---------------------------------------------------------------------------------+
| +--------------------------------------------------+  +-----------------------+ |
| |  [格] [格] [格] [格] [格] [格] [格] [格]   [‖]  |  |   +---------------+   | |
| |  [格] [格] [格] [格] [格] [格] [格] [格]   [ ]  |  |   |               |   | |
| |  [格] [格] [格] [格] [格] [格] [格] [格]   [ ]  |  |   |  512×512 实时  |   | |
| |  [格] [格] [格] [格] [格] [格] [格] [格]   [ ]  |  |   |   动画预览     |   | |
| |  [格] [格] [格] [格] [格] [格] [格] [格]   [ ]  |  |   |  (冰蓝圆角台)  |   | |
| |  (8列 × 5行 = 40格，每格约 140×140 立体圆角卡)   |  |   +---------------+   | |
| |                                                  |  |  厨师名（大号粗体）    | |
| |                                                  |  |  [额外厨师]  12 / 68  | |
| |                                                  |  |  ───────────────────  | |
| |                                                  |  |  [ ‹ | 默认帽子 | › ]  | |
| |                                                  |  |    按 Ctrl 换帽子      | |
| |                                                  |  |  [=== 确 认 (Enter) ==]| |
| +--------------------------------------------------+  +-----------------------+ |
+---------------------------------------------------------------------------------+
| [ 返回 P1 (Esc) ]                                 方向键/鼠标 选人 · Ctrl 换帽   |
+---------------------------------------------------------------------------------+
```

- **左侧网格区**（`x=84, y=164, w=1278, h=744`）：
  - **8 列 × 5 行**（40 格同屏），单格 `144×144`（间隙 `14px`，圆角 `18px`，底影 `5px`），头像清晰度比当前 `72×72`（1280×720 下等效 108px）提升约 33%，且白底圆角卡片质感极佳。
  - 右侧紧贴圆角滚动条（宽 `12px`，间距 `12px`）。
- **右侧白色浮雕详情卡**（`x=1402, y=164, w=434, h=744`，圆角 `23px`，底影 `#6eaacc`）：
  - 实时预览舞台：`320×320` 圆角冰蓝柔光底台（`#dff5ff → #bfe6f7`，圆角 `20px`），完整展示 512×512 透明动画厨师。
  - 厨师名（36px 粗体 `Ink`）+ 胶囊徽章（`官方厨师` / `额外厨师`）与位置 `12 / 68` + 细分隔线（`#cde7f1`）。
  - 立体换帽选择器（高度 `54px`，圆角 `16px`，左右 `46px` 矢量箭头区 + 中间帽名可点击重置默认，悬停局部高亮）+ 换帽快捷键提示行。
  - 全宽确认大按钮（高度 `72px`，圆角 `18px`，立体底影 `6px`，与 `LevelBrowser` 的 `Enter` 按钮同规格），内置原生手柄图标或 `Enter` 键帽胶囊。

### 4.3 多人并行模式（2P / 3P / 4P）：等宽浮雕玩家卡片横排

多人模式下，主画板内部横排 `N` 张独立浮雕白卡（区域 `x=84..1836, y=164..908`，总宽 `1752px`，卡间距 `18px`，卡片圆角 `22px`，底影 `#6eaacc`）：

- **每张玩家卡片结构（自上而下）**：
  1. **玩家状态顶栏**（`h=52`，`TopRoundedBox` 玩家围巾色渐变）：左侧 `P1` 围巾色胶囊，中间 `选择中` / `✓ 已确认`，右侧序号 `12 / 68`。
  2. **圆角头像网格 + 圆角滚动条**（`h≈420`，4 行）：
     - 2P：每卡宽 `867px` → 7 列 × 4 行（单格 `102px`，间隙 `10px`）
     - 3P：每卡宽 `572px` → 5 列 × 4 行（单格 `96px`，间隙 `10px`）
     - 4P：每卡宽 `424px` → 4 列 × 4 行（单格 `88px`，间隙 `8px`）
  3. **分隔线 + 下部实时预览与控制区**（`h≈240`）：
     - 左侧圆角冰蓝预览舞台（2P `210×210` / 3P `180×180` / 4P `154×154`）；
     - 右侧依次排列：厨师名、类型胶囊、紧凑换帽胶囊控件（左右矢量箭头 + 帽名）、换帽提示；
     - 底部全宽立体确认按钮（`h=54`，圆角 `15px`，点击或按键在 `确认` / `重新选择` 间切换，状态色鲜明）。

> 注：以上精确像素尺寸将在阶段 2 通过纯托管 `ChefGridPanelLayout` 参数化验证（确保 1P/2P/3P/4P 下无任何元素重叠、溢出或小于最小可读尺寸）。

---

## 5. 交互体验与细节打磨

1. **三态悬停与即时反馈**
   - 鼠标悬停在任意可交互控件（厨师格、换帽左/中/右区、确认按钮、返回按钮、滚动条滑块）时，渲染明确的琥珀橙或提亮反馈；
   - 换帽和确认/取消触发对应的游戏原生音效（`UIButtonDown` / `UIButtonBack` 等），与 `LevelBrowser` 听感一致。
2. **设备按键徽章统一封装**
   - 保留 [ChefGridButtonPrompts.cs](../../ChefGrid/Input/ChefGridButtonPrompts.cs) 精准的多设备/分屏/改键解析逻辑；
   - 当返回键盘文本（如 `Enter`、`Esc`、`LeftCtrl`）时，不再只显示裸文字，而是包一层精致的**圆角白底键帽胶囊**（圆角 `8px`，深色字），视觉上与手柄原生彩色按钮图标高度统一。
3. **打开与预览过渡更顺滑**
   - 保持现有预览淡入（`0.15s`）与零阻断异步小图加载；
   - 小图加载指示器（[ChefGridLoadingIndicator.cs](../../ChefGrid/Portraits/ChefGridLoadingIndicator.cs)）在白底冰蓝卡片内调整配色为 `Deep (#216e98)`，比旧版暗蓝背景上更清晰轻盈。
4. **街机大厅名字栏按钮风格协调（可选扩展）**
   - 当前 [ChefGridPlayerMenu.cs](../../ChefGrid/Lobby/ChefGridPlayerMenu.cs) 已借用游戏原版名字栏按钮外观，本身与原版融合极好，本计划默认**保持不变**，只重点重构厨师网格主面板。

---

## 6. 实施阶段与文件清单

按依赖拆为 4 个独立可编译、可回退的阶段，每阶段独立提交：

### 阶段 1 · 矢量绘制原语与主题体系
- [x] 新增 `ChefGrid/Layout/ChefGridGraphic.cs`：实现 `MaskableGraphic` 圆角渐变框、顶部圆角框、圆角纹理裁剪、矢量锁头/对勾/左右箭头。
- [x] 重写 [ChefGrid/Layout/ChefGridTheme.cs](../../ChefGrid/Layout/ChefGridTheme.cs)：收敛 `LevelBrowser` 风格色板、玩家围巾色三阶派生函数、以及 `T17Text` 字体只读探测与 OS 字体回退封装。
- [x] 保持旧版 `ChefGridMenu` 仍可编译运行（平滑过渡）。

### 阶段 2 · `1920×1080` 响应式布局引擎与离线回归
- [x] 重构 [ChefGrid/Layout/ChefGridPanelLayout.cs](../../ChefGrid/Layout/ChefGridPanelLayout.cs)：
  - 坐标系升级为 `1920×1080`；
  - `count == 1` 使用“左 8×5（宽松）/ 9×6（紧凑）卡墙 + 右白色浮雕详情卡”双栏布局（经 `[ChefSelection] SinglePlayerDensity` 配置）；
  - `count == 2..4` 使用等宽并排浮雕卡片布局（7 / 5 / 4 列 × 4 行）；
  - 补全滚动条、换帽三区（左/中/右）、确认按钮、返回按钮的精确浮点边界与 `HitTest`；
  - 保留 `Follow`、翻页与 `LastFirstRow` 逻辑，适配 1P 的 5/6 行与 2–4P 的 4 行（`Rows` 改为实例属性）。
- [x] 同步更新 `tests/ChefGrid/` 中的布局与鼠标命中回归测试，新增 1P 双栏（宽松/紧凑）与 2P/3P/4P 防重叠/边界一致性断言。

### 阶段 3 · `ChefGridMenu` 视觉层重构
- [x] 重构 [ChefGrid/ChefGridMenu.cs](../../ChefGrid/ChefGridMenu.cs) 中的 `BuildUI()`、`Refresh()`、`Mouse()` 与坐标换算（`1920×1080` 映射 `x = point.x + 960, y = 540 - point.y`）：
  - 搭建全屏渐变背景 + 三层浮雕主画板 + 左上倾斜 `+1°` 厨师帽横幅 + 右上状态胶囊；
  - 构建圆角立体厨师格（含圆角裁剪小图、锁定深青遮罩+矢量锁、P1/多人统一围巾色选中高亮态、悬停反馈）；
  - 构建单人右侧浮雕详情卡与多人底部详情区（圆角冰蓝预览台、类型胶囊、分隔线、矢量换帽胶囊、全宽确认大按钮、键帽徽章）；
  - 构建底部返回按钮与设备操作提示栏。
- [x] 新增 `GridTeamReady` 与 `SinglePlayerDensity` 12 语种词条至 [Infrastructure/I18n.cs](../../Infrastructure/I18n.cs) 并通过 `I18nRegression`（含 12 语种枚举可逆转换验收）。

### 阶段 4 · 清理冗余资源、回归验证与文档同步
- [x] 移除不再使用的 `assets/UI/grid-background-flat.png`（及提示词文件）、`OC2DIYChef.csproj` 中对应 `<EmbeddedResource>` 条目与未使用的 `LegendRibbon` 图形/主题常量。
- [x] 运行离线回归（`ChefGridRegression`、`I18nRegression`、`ChefGridLobbyRegression`、`ChefGridPlayerMenuRegression`、`ChefGridPreviewRegression`、`PlayerHatRegression`）与 Release 构建。
- [x] 完成三入口（主菜单 / 世界地图 / 街机大厅）实机迭代验收并同步 `AGENTS.md`、`docs/development.md`、`docs/architecture.md`、`README_CN.md` 与 `README.md`。

---

## 7. 风险点与应对措施

| 风险 | 影响 | 应对方案 |
| --- | --- | --- |
| 原版 `T17Text` 字体在部分场景未加载或某些语种缺字 | 标题或按钮出现方块/空白 | 仅在安全探测到原版字体时用于固定 UI 标题/按钮，且对 CJK / 俄语 / 波兰语实机核验；自定义厨师名与帽子名固定使用 `I18n.GetUiOsFontCandidates` 系统动态字体 |
| `1920×1080` 坐标系下宽屏（21:9）或窄屏（4:3 / 16:10）比例异常 | 遮罩露边或卡片截断 | 全屏渐变背景外扩铺满（参照 `LevelBrowser` `-1600,-800,5120,2680`）；`CanvasScaler` 保持 `ScaleWithScreenSize` + `Expand`，主画板居中锚定 |
| 1P 从 15×4 变为 8×5 后，`PageUp` / `PageDown` 与 `Follow` 滚动手感变化 | 键盘/手柄翻页跳幅不自然 | `Follow` 使用实例级 `Rows`，翻页步长按 `Math.Max(1, layout.Rows - 1)` 自动适配 |
| 单格 `ChefGridGraphic` 顶点数过多导致 UI 合批重建开销 | 低配机快速滚屏时主线程毛刺 | 仅渲染当前可见格（1P 40 格 / 4P 共 64 格）；仅在颜色或纹理引用真正变化时触发 `SetVerticesDirty()` / `SetMaterialDirty()`（严格沿用 `LevelBrowser.PanelGraphic` 的脏标记短路） |
| 三个入口（主菜单 / 街机大厅 / 世界地图）打开/关闭状态回归 | 取消链或输入锁死 | 不修改 `ChefGridLobbyMenu`、`ChefGridWorldMap`、`ChefGridEngagementGuard`、`ChefGridFrontendUpdate` 与 `ChefGridPauseGuard` 的交互契约，实机逐入口复测 |

---

## 8. 实机验收清单（实现完成后执行）

- [ ] **视觉一致性**：与 `Overcooked2-LevelBrowser` 对照主画板三层浮雕、倾斜 `+1°` 厨师帽横幅、卡片圆角与阴影、滚动条与按钮三态，确认整体视觉统一无违和。
- [ ] **1P / 2P / 3P / 4P 全人数布局**：分别测试 1、2、3、4 名本地玩家（含分屏键盘 + 手柄混用），核对单人双栏与多人并排无文字截断、无重叠、预览居中无裁切。
- [ ] **三场景入口**：分别在主菜单「更换厨师」、街机大厅名字栏「切换厨师」、世界地图暂停界面「更换厨师」打开/确认/取消，核对返回键、副玩家防误退与 `FrontendRootMenu` 正常。
- [ ] **12 语种与未解锁占位**：切换中文/繁中/英文/日文/韩文/德语/俄语，核对横幅、按钮、换帽栏、未解锁锁定遮罩与自定义生僻字厨师名显示清晰无乱码。
- [ ] **性能表现**：开启 `[Loading] Diagnostics = true` 连续滚动 60+ 厨师列表并快速切人，核对帧耗时 P95 与内存曲线相较旧版无明显回退。

---

## 9. 最终实机定稿决策

1. **1 人模式选中格高亮色**：统一使用 **P1 围巾色**（与 2–4 人保持一致的三阶渐变与白色内框；交互按钮悬停反馈沿用 `LevelBrowser` 琥珀橙）。
2. **1–4 人统一单格尺寸与 256×256 小图**：静态缩略图升级为 `256×256`（`portrait-v12-256-default-hat`）并修正眨眼面片穿孔；`[ChefSelection] SinglePlayerDensity` 演进为 `Comfortable`（**9×6**，默认）与 `Compact`（**10×7**）；2P/3P/4P 改为 4 行滚动网格（**6 / 4 / 3 列**），与 1P 宽松模式统一为 `124×124 px` 单格尺寸。
3. **三入口统一独立画布、顶栏返回与半透明暗底**：主菜单、世界地图与街机大厅全部统一至独立 `1920×1080 Expand` `ScreenSpaceOverlay` 画布，半透明暗底（`#061018` 125 → `#03080e` 158）衬托 `1824×1000` 悬浮主画板；返回按钮移至左上角倾斜横幅左侧，完整释放底部高度用于增加网格行数。
4. **细节与交互手感**：换帽栏拆分为 3 个独立立体胶囊消除悬停套框，2P 控制列限宽 `360px` 并居中，2P–4P 确认键缩进右侧文字列下方释放动态预览高度；主菜单跳过原版镜头缩放实现零延迟进出，取消改为松开 `Esc`/`B` 触发并由 `ChefGridFrontendGuard` 防止透传触发官方“退出游戏”弹窗。
5. **字体策略**：固定 UI 标题/按钮优先只读借用游戏原生 `T17Text` 卡通字体（自动回退），动态厨师名/自定义帽子名/提示行使用系统动态字体保证全字符集清晰不缺字。
