# 子系统架构与关键不变量

本文档记录 `DIYChefFastInit` 各核心子系统的设计边界与不可破坏的运行时不变量。修改对应模块前请先核对相关条款。

## 1. 插件启动、元数据登记与 `prefer.txt` 热刷新

安装目录由 ChefCatalog 独立枚举，偏好只决定个人菜单。每个目录的 LocalID 对应进程内追加列表下标。旧编号可省略或重复。SourceIndex 在后台读取模型、实际贴图和材质及身体模板，按部件名计算 SHA-256。磁盘索引只提供调度提示，命中仍需重新验证。

### 启动与补丁注册顺序（`DIYChefPlugin`）

- 插件 GUID 为 `dev.gua.overcooked.diychef`（与上游 `OC2DIYChef` 及 Harmony ID 保持一致，配置文件沿用 `BepInEx/config/dev.gua.overcooked.diychef.cfg`）。
- `Awake()` 通过 `ConfigSettings` 绑定公开配置项（`[ChefSelection] GridEnabled`、`[ChefSelection] SinglePlayerDensity`、`[ChefSelection] RandomChefMode`、`[Network] ShareAppearances`、`[Network] MaxUploadKiBps`），并以 `Browsable = false` 隐藏内部/诊断键（`[Loading] Diagnostics`、`[Network] ShareConsentConfirmed`、`[PlayerHats] Player<N>Split<S>`），随后尝试零依赖反射连接 `OC2ModSettings` 并注册全部 Harmony 补丁（`Patch`、`FrontendChefCustomisationPatch`、`ChefGridPatches`、`FrontendCancelTrace`、`ChefGridFrontendUpdate`、`ChefGridLobbyPatches`、`ChefGridPlayerMenu`、`ChefGridWorldMap`、`OnlinePatch`、`SteamAppearance`、`Patch.PatchInternal`）。
- `Start()` 在 BepInEx Chainloader 创建完全部插件后再次尝试连接 `OC2ModSettings`、同步当前语言并初始化 `ModelTestCompatibility`；`Update()` 监测语言切换刷新配置元数据。
- `OnDestroy()` 逆序安全释放大厅会话、网格菜单、主题贴图、输入屏蔽器、头像缓存、ModelTest 桥接、加载器、帽子事务与 `OC2ModSettings` 租约。

### 旧版厨师迁移

- [LegacyChefMigration](../Compatibility/LegacyChefMigration.cs) 在后台检查插件目录。新版两个偏好文件中任一个能解析出启用的厨师时，直接跳过。旧 DLL 存在时，用 BepInEx 自带的 Mono.Cecil 读取 `BepInPlugin` 的 GUID 和版本。DLL 已移除时，识别标准目录、带 `Chef_` 或 `HAT=` 的名单、厨师模型及自制帽子的文件组合。
- [LegacyChefMigrationDialog](../ChefGrid/LegacyChefMigrationDialog.cs) 等到主菜单稳定，再用原生对话框确认来源。它先于首次联机分享提示显示。发现和浏览阶段只读，玩家确认后重新判断来源和目标是否符合条件。
- [LegacyChefResources](../Compatibility/LegacyChefMigrationResources.cs) 在插件扫描范围外准备资源，先放入完整的模型目录，归档所选旧文件，最后发布名单。重名帽子的 OBJ、材质、贴图和偏好引用一起改名。出错时撤回本次放入的目录并尝试还原旧文件。成功后主线程立即触发一次目录和偏好刷新，后续仍只用当前 DLL 所在目录。

### 轻量登记、默认厨师与联机替代（`DIYChefCustomisation` / `ChefDefaults`）

- 读档成功后仅登记 `INFO`（`ID`、`BODY`）、选择顺序、帽子清单与资源文件路径，登记完成后再按选择预热模型；重复读档不得重复登记或重复订阅事件。
- 必须严格区分两个概念（`ChefDefaults`）：
  - **默认厨师（`initialChefID` / `initialDIYChefID`）与随机厨师（`RandomChef` / `RandomChefPicker`）**：`prefer.txt` 中第一个有效且可用的厨师（可以是已登记的 DIY 厨师或已解锁官方厨师）。进入游戏或添加尚未选人的本地玩家时（`NetworkUtils.SelectRandomAvatar` 前缀）自动应用，不重置已选好的本地玩家或远端玩家。开启 `[ChefSelection] RandomChefMode` 时：
    - `OnStartup`：每次启动游戏首次为本地玩家分配厨师时从当前可用池（`prefer.txt` 中已解锁官方 + 已启用 DIY，无 `prefer.txt` 时全部已解锁官方）随机抽选，多人尽量不重样；
    - `PerLevel`：在 `ClientKitchenLoader.Start`（及 `AssignChefOwnershipFromNetwork` 前缀兜底，按 `ClientKitchenLoader` 实例 ID 去重）为所有本地玩家随机换厨师（尽量不连续重复、多人尽量不重样），并同步 `ClientMessenger.ChefAvatar` 与 `SteamAppearance.RequestUpdate()`；
    - 仅随机厨师，帽子沿用抽中厨师的默认帽或玩家当前槽位帽子；绝不修改 `defaultChefID`（联机替代官方厨师）。
  - **联机替代官方厨师（`defaultChefID` / `defaultChefHead`）**：`prefer.txt` 中第一个**已解锁的官方厨师**；若列表中没有任何可用官方厨师，则弹出 `DefaultInvalid` 提示并回退到 `Chef_Snowman`。有效的纯 DIY 列表不会因回退而被插入雪人条目；仅当整个列表没有任何可选条目时才补入替代厨师。
- `BODY` 默认模板为 `AvatarDirectory.Avatars[15]`，登记时对原版身体网格的顶点权重缺陷执行 `FixBodyMeshBug`（修正 `boneWeights[166]` 与 `[256]`）。

### `prefer.txt` 5 秒热刷新与大厅快捷切人（`ChefPreferenceFile` / `ChefPreferences`）

- `Update()` 每 5 秒（`Time.realtimeSinceStartup`）读取 `<pluginDir>/prefer.txt`（兼容 `prefer.txt.txt`），通过 `(path, content)` 精确比对识别同尺寸同时间戳修改；文件被编辑器锁定时保留旧配置并在下个 5 秒重试。支持厨师行尾 `PRIVATE` 与独立指令行 `PRIVATE_HAT=<HatName>` 标记私有外观；通过网格 UI 切换私有状态时会原位无损写回 `prefer.txt` 并同步缓存文本避免冗余重载。
- 热刷新采用增量合并：保留已有 DIY 厨师 ID 与已缓存资源，仅新增未登记条目；更新完成后递增 `PreferenceRevision`，触发 `PlayerHatNetwork.Refresh()`、`OnPrivacyChanged` 与 `ChefGridMenu.RefreshPreferences()`（仅失效默认帽发生变更的小图）。
- **异常回滚边界**：热刷新失败时恢复 `preferredChefs`、`enableLobbySwitchChef`、`privateChefs`、`privateHats`、`defaultChefID`、`initialChefID`、`initialDIYChefID` 并安排下次重试。同时恢复替代名称、目录和资源登记，回收本次追加的对象。
- **`LOBBYSWITCHCHEF=TRUE` 门禁（`SelectionPatches`）**：仅在 `ChefGridMenu.Active != null || ChefGridLobby.Blocking` 时暂停，**不检查 `GridEnabled`**；因此网格关闭期间该快捷键仍可在大厅工作。

---

## 2. 按需加载、主线程预算与资源所有权

### 前端异步调度、预热与同步显示（`ChefLoading`）

- 本地外观包未就绪且贴图缓存未命中时，导入线程用 WIC 解码边长不超过 2048 的 PNG，翻转为 Unity 行序。按 RGBA 各级 mip 的实际字节数申请缓冲。若加上已分配的原生像素缓冲超过 64 MiB，导入线程等待释放，取消时退出。主线程可在导入结束前逐张接收、上传并释放缓冲，用 `Apply(true, true)` 生成缩小层，日志标记 `source=worker-png`。超尺寸或 WIC 不支持的 PNG 仍可回退到 `LoadImage`。

- 网格预览和已有模型的普通前端切换通过 `FrontendChef.SetChefData` 前缀拦截未就绪的 DIY 厨师/帽子，保留旧模型继续渲染，仅对每个 `ChefMeshReplacer.GetInstanceID()` 保留最新请求。
- `Update()` 每次只推进一个活跃 `ResourceCache.Prepare()` 协程（玩家预览请求优先于独立 `requestedHats`），主线程每帧工作预算约 **3 ms**（后台 `ImportWorker` 尚未结束时立即 `yield`）。单次原生 Unity 调用（如 `Texture2D.Apply`）无法被预算抢占。
- 注册后预热默认 DIY 厨师的 `FrontEnd` 模型。启动随机模式跳过固定首选，在抽选后预热实际选中的 DIY 厨师。关卡内绑定后预热该厨师的 `UI` 模型，引用归零后取消未完成的 UI 预热。预热在玩家请求和独立帽子之后调度，共用原有预算。
- **本地大厅首次显示**时，`PlayerHats.Bind` 已绑定本地用户。若首次请求是 DIY 厨师，`Submit` 直接放行且不登记异步请求，`ChefMeshReplacer.SetChefData` 前缀中的 `EnsureImmediate` 会继续同一型号的预热，同步等到厨师和帽子就绪。等待时间记录为 `FrontEnd synchronous compatibility waitMs=...`。厨师加载失败时回退至 `chef.template`。
- **其他首次显示**中，启用外观包时，远端大厅、UI 模型和 `UIPlayerMenuBehaviour` 可先使用官方模板，资源就绪后再应用等待中的外观。网格预览仍异步加载。
- 注册或热刷新后，`ChefUiCache` 在全局空闲时逐个准备偏好列表里的本地 DIY 厨师，无需进入街机或启用手柄切换。后台优先复用本地包和 DXT 缓存，缺失时生成，逐张释放校验像素。主线程分帧构建 UI 预制体，预热时间片约 1 ms。玩家选择、帽子和进关加载优先。预热失败仍可按需导入，未完成预热时仍可能走原始 PNG 路径。
- 启用全局预热时，本地可选厨师的 UI、FrontEnd 和 InGame 型号共用同一资源条目，即使尚未创建 UI 型号也可保留。全部资源合计目标 512 MiB，包含网格和纹理的估算值。其余资源仍受普通缓存限制（x86 64 MiB / 3 个厨师，x64 128 MiB / 6 个厨师）。`Trim` 优先回收从未使用的预热条目，再按实际使用时间回收最久未使用的条目。正在使用、构建或等待的资源不会被回收。此目标与单个外观包的解码预算独立。
- 可用虚拟地址空间、物理内存和提交余量取最小值。低于 512 MiB 暂停构建 UI，低于 448 MiB 暂停新包任务并将目标减至 256 MiB，低于 384 MiB 取消后台包任务并恢复普通缓存策略。余量连续 3 秒达到 512 MiB 后恢复预热，跳过仍然就绪的模型。
- **会话级失败锁存**：单次导入失败（`ImportFailed` / `FailedModels`）在当前游戏会话内保持锁存，不自动重试。

### 资源所有权、蒙皮绑定与材质隔离（`ResourceCache` / `MeshBinding` / `ResourceUse`）

- `ResourceCache.Own<T>` 追踪所有插件创建的 Unity 对象，准备单型号变体时记录回滚检查点，确保取消或异常不会销毁已发布的其他型号变体。
- `MeshCompaction` 在导入线程中合并位置、法线、UV 逐位相同且 UV 朝向一致的顶点，保留三角形顺序与镜像接缝。只修改交给 Unity 的私有几何数组，磁盘缓存、联机包和解码预算仍按原数据处理。导入日志的 `sourceVertices` 与 `runtimeVertices` 分别记录合并前后的顶点数。
- 同一资源内，几何数据、权重规则和有序骨骼名称一致时共用只读方式使用的 Mesh，绑定矩阵由骨骼名确定。每个渲染器仍使用自己的骨骼 Transform 和材质。刚性部件用 `SkinQuality.Bone1`，`Body_Body` 用 `SkinQuality.Bone2` 按顶点高度计算权重并降序排列。`bindposes` 与 `boneWeights` 必须在 `mesh.triangles` 之前赋值。超过 65,535 顶点使用 `IndexFormat.UInt32`。保持 `mesh.isReadable == true`，克隆前禁止调用 `UploadMeshData(true)`。
- **完整身体替换补丁**：`ChefMeshReplacer.ReplaceModel` transpiler 按方法签名与前置 `Ldstr "Body"` 定位并回退至 `"Body_Body"`，不依赖易碎的固定 IL 下标。
- **渲染器实例材质隔离（`ResourceUse`）**：仅挂在运行期实例（绝不挂在预制体），维护 `ResourceCache.References` 引用计数。`CaptureMaterials()` 必须遍历 `renderer.materials`（强制取得每渲染器独立副本，不读取 `sharedMaterials`，也不凭名称中的 `"(Instance)"` 猜测所有权），并排除 `ResourceCache.OwnsMaterial()` 管理的共享材质，防止销毁餐车厨师时误毁 `ModelTest` 等外部插件的共享粒子预制体材质。

---

## 3. 持久化磁盘缓存与无损 LZ4HC 压缩

### 统一二进制容器（`AssetDiskCache` / `MeshDiskCache` / `TextureDiskCache`）

- 缓存根目录固定为 `BepInEx/cache/DIYChefFastInit/`（小图在 `portraits/`，释放的原生 LZ4 库与许可证在 `native/`）。
- 缓存文件名由规范化大写全路径的托管 SHA-256 十六进制串生成（避免短路径初始化 Windows 原生加密上下文），扩展名为 `.mesh` 或 `.texture`。
- **76 字节统一文件头**包括 `Magic = 0x46434844`（`"DHCF"`）、`Schema`（`1` = 原始网格/原始纹理，`2` = 可压缩纹理）、`Kind`（`1` = Mesh，`2` = Texture，`3` = DXT）、`SourceHash`（源文件或 WebP 数据的 32 字节 SHA-256，生成型头像传 `null`）、`PayloadHash`（**未压缩**载荷的 32 字节 SHA-256）。
- **`dxt/*.dxt`** 由本地和联机外观共享。Schema 1 的 12 字节元数据记录宽、高和每块字节数。后台使用 LZ4HC 9 级压缩完整缩小层链，Schema 2 追加与 `.texture` 相同的 8 字节压缩头。仅在文件变小且解压校验通过后替换原文件。
- **`.mesh`（Schema 1）**：存储已 X 翻转并展开的顶点浮点数组（每顶点 8 个 `float`）与 `Int32` 索引数组；`MeshCacheCodec.Decode` 在小端主机上采用 `unsafe` 固定指针 + `Buffer.BlockCopy` 批量还原，绕开旧 Mono `BinaryReader` 逐标量开销。
- **`.texture`（Schema 1 / 2）**：20 字节元数据（`Width`、`Height`、`Format`、`MipCount`、`PixelLength`）仅接受 `RGB24` / `RGBA32` / `ARGB32` / `BGRA32`，**在任何缓冲区分配前**使用 `checked` 算术校验完整 mip 链长度与尺寸上限。Schema 2 追加 8 字节压缩头（`codec = 0` 表示无收益的原始载荷，`codec = 1` 表示 LZ4 块；`storedLength` 须通过 `CompressBound` 与剩余流长校验）。
- 缓存发布一律先写 `.<guid>.tmp`，在 `publishGate` 锁内原子替换（`File.Replace` / `File.Move`）。过期缓存、旧版头像缓存及崩溃残留 `.tmp` 不会自动清理，可通过删除缓存目录安全重建。

### 原生加速与后台 LZ4HC 压缩（`AssetHash` / `NativePixelBuffer` / `Lz4Codec` / `TextureCacheCompression`）

- **`AssetHash`**：在 Windows 上调用 `advapi32.dll` CryptoAPI SHA-256，并通过线程局部引用计数 `Batch` 在单次导入内复用同一个加密上下文；若原生调用失败则永久回退 `SHA256Managed` 并记录一次日志。
- **`NativePixelBuffer`**：使用 `Marshal.AllocHGlobal` 在原生堆分配临时像素缓冲并以 64 KiB 分块流式读写，经 `Texture2D.LoadRawTextureData(IntPtr, int)` 上载后立即释放，避免 22 MiB 贴图冲击旧 x86 Mono 托管堆。
- **`Lz4Codec`**：要求 32 位 Windows（`IntPtr.Size == 4`），按 SHA-256 校验并原子释放内嵌的 LZ4 1.9.4 x86 DLL，按绝对路径 `LoadLibraryEx` 加载后**在进程生命周期内保持不卸载**（防止退出期收尾的后台压缩线程崩溃）。
- **两阶段写入与无损压缩**：冷 PNG 解码先由快速写入线程落盘 Schema 1（前台绝不等待 LZ4HC 编码，且同时最多持有一个待写解码缓冲），随后交由单个 `BelowNormal` 后台线程（`"DIYChef LZ4HC cache"`）以 LZ4HC level 9 压缩。压缩前礼让 `WriterBusy`，写完 `.tmp` 后必须回读解压并核验完整 SHA-256，最后在 `publishGate` 内复核原文件仍为同一 `(sourceHash, Schema == 1)` 才原子替换；无压缩收益时改写为 Schema 2 `codec = 0` 避免后续启动重复尝试。启动扫描递归覆盖 `portraits/`。

---

## 4. 厨师网格选择、实时预览与静态缩略图

### 网格画布与并发选人（`ChefGridMenu` / `ChefGridPanelLayout` / `ChefGridRoster` / `ChefGridReadySet`）

- 主菜单、世界地图暂停菜单与街机/对战大厅三处入口全部统一挂载于独立顶层 1920×1080 `ScreenSpaceOverlay` 画布（`Expand` 适配，`sortingOrder = 2000`），采用半透明暗底背景吸收画板外点击（透出实时 3D 场景与立体画板阴影），避免主菜单底层 `Friends` 穿透与缩放差异；主菜单打开与关闭松键过渡期通过 `ChefGridFrontendGuard` 持续禁用本地 `T17EventSystem` 并排空 `FrontendRootMenu.m_uiCancelButton` 的释放沿，防止瞬时退出时误触官方“退出游戏”弹窗。三处共用同一套左上角返回胶囊按钮（置于倾斜标题横幅左侧，含矢量返回箭头、真实手柄图标/键帽与悬停高亮），彻底释放底部空间使主画板拉高至 `1000px`。所有圆角渐变面板、阴影、圆角头像裁剪与锁头/对勾/箭头图标由程序化 `ChefGridGraphic : MaskableGraphic` 直接绘制，无需每格模板遮罩。
- 单人左侧头像网格提供宽松（`Spacious`，6×4，单格 188）、舒适（`Cozy`，7×5，单格 156）和标准（`Standard`，9×6，单格 124）三档。右侧详情卡位置固定。切换密度时按选中的厨师索引调整滚动位置。旧值 `Comfortable` 和 `Compact` 在配置绑定时迁移到标准档。
- 2–4 位本地玩家共用主画板，玩家卡并排等宽，分别为 6、4、3 列，均为 4 行，单格固定为 124×124。确认键位于右侧文字下方，双人按钮宽度上限为 360，左侧留给实时预览。玩家顶栏与选中卡采用由 `SelectedChefData.Colour.MaskColour × 4` 派生的三阶立体渐变（含自动高对比文字色），未选中头像保持原亮度。
- 各本地玩家并行移动、换帽与独立确认（再按确认可重新编辑自己）；全部确认后统一提交退出。**仅 P1** 触发取消，取消通过按稳定输入身份 `(engagement, split)` 记录的 `ChefSelectionSnapshot` 与 `PlayerHatTransaction` 还原全部参与者的初始官方厨师、DIY ID 与帽子。
- 鼠标悬停选格（不自动滚动）、单击直接确认；静止鼠标不抢占手柄光标。
- **未解锁官方厨师**：`ChefGridRoster.Build` 在 `Enabled` 时保留 `prefer.txt` 中未解锁官方厨师条目（`Locked = true`），网格原位渲染 `未解锁` / `LOCKED` 占位，不发起头像加载，禁止鼠标悬停/点击，并由 `ChefGridNavigation.MoveSelectable` 在方向键与翻页时跳过。
- 网格初始化或运行期遇到未处理异常时自动关闭并退回原版轮播菜单（当前宿主菜单会话内锁存降级）。
- **统一 12 语种本地化与动态字体（`Infrastructure/I18n.cs`）**：全部玩家可见文本（警告弹窗、厨师网格、街机大厅名字栏按钮）收敛为强类型 `TextKey` 与 `I18n.Get` / `I18n.Format`，实时跟随 `Localization.GetLanguage()` 并在缺失或异常时回退 `English`（12 语种独立词条表，简繁分开）。`ChefGridMenu` 经 `I18n.GetUiOsFontCandidates` 按语种选择系统清晰动态字体，并为 `ui.Player`、`ui.Kind`、`ui.Status` 与按钮标签启用 `BestFit` 防止窄面板长文案截断。

### 选人网格内的偏好编辑（`ChefGridEditor` / `ChefGridEditRoster`）

- 编辑器在同一根画布切换内容，保留标题栏和返回键。两组头像各固定为 5×6，沿用玩家网格的单元格和滚动逻辑，右侧复用单人详情卡和帽子控件。编辑期间修改单人密度会在返回选人界面后生效。悬停 120 毫秒触发临时预览，经过格子间隙时保持当前预览，点击或拖动立即固定选中，不调用 `ChefGridRoster.Select`。
- 选人和编辑模式共用 `ChefGridPreviewFrame`。切换厨师时保留手动相机上次渲染的完整画面，等待超过 250 毫秒才在角落转圈。只有实时预览不可用时，编辑器才用头像兜底。
- `ChefGridReorder` 在按下已启用头像并移动至少 8 个画布像素后创建排序副本。滚动时按当前首行重新计算目标位置，只在有效位置松开鼠标时调用一次 `Move`。取消、失焦和外部刷新均丢弃副本。
- 通过本地目录键匹配已安装的 DIY 厨师。未启用列表只包含本地可用的厨师，`# DIYChef-OFF` 注释中的帽子只用于预览和恢复。复用首位本地玩家的预览场景和共享缩略图场景，显式绑定列表帽子，退出后恢复玩家绑定。只请求当前预览及可见格子的资源。
- 写入前检查文件内容是否与编辑快照一致。保存后立即调用偏好刷新，沿用未换帽厨师的缩略图。移动、启用或停用后按厨师对象跟随选中项，玩家实际选角与编辑器选中项相互独立。

### 512×512 实时预览与 256×256 静态缩略图（`ChefGrid/Portraits/`）

- **实时预览（`ChefGridLivePreview` / `ChefGridHeading` / `ChefGridAlphaMask`）**：
  - 每位本地玩家独立在空间隔离坐标 `(10000 + (slot + 1) * 100, -10000, 10000)` 维护一个 512×512 `ARGB32` `RenderTexture`（**不写入磁盘缓存**），使用 `UnscaledTime` / `AlwaysAnimate` 播放原版选人动画；离屏 `FrontendChef` 清空缓存以确保原版 `SetCorrectAnimations` + `TrigChooseChef` 正确触发，避免眼镜/眼睛错位。
  - `ChefGridHeading` 在原版动画更新后将 `Jnt_Body` 水平朝向锁定为 `−21.6362°`，再修正 `Head` 水平朝向与身体对齐，同时保留点头/歪头/眨眼动作。
  - `ChefGridAlphaMask` 通过 `CommandBuffer`（`CameraEvent.AfterEverything`，`UI/Default` 仅写 `_ColorMask = Alpha`）为可见厨师渲染器补写透明通道（排除隐藏节点与粒子），解决原版 UI 厨师 Shader 只写 RGB 的问题。
- **预览光照**：实时预览和静态缩略图的黑白两次绘制都经由 `ChefGridPreviewScene.Render`。每次绘制前保存当前背景的环境光模式、三色渐变、反射强度和雾开关。绘制期间使用固定中性环境光，关闭场景反射和雾，从外部方向光的照射范围中临时排除厨师和帽子图层，启用影棚白色方向光。在 `finally` 中恢复场景设置和灯光掩码并关闭影棚方向光。
- **静态缩略图（`ChefGridPortraits` / `ChefGridPortraitCache`）**：
  - 统一使用中性 `No_Team` 服装与厨师在 `prefer.txt` 中的默认帽，跨玩家与场景共享 256×256 高清缓存；离屏影棚采用单位缩放（1×），恢复中性预制体姿势并按骨骼主导权重剔除 `Eyes2_Blinks` 面片，结合脸部/眼睛/下巴标尺与烘焙顶点取景，经黑+白双底渲染由 `ChefGridTransparency.Combine` 数学还原透明通道，采样模式为 `Clamp` + `Bilinear`。
  - 磁盘缓存键格式为 `"portrait-v15-256-default-hat|<headName>|<hat>|<yaw>|<colour>|<Assembly-CSharp.dll Size/Ticks>|<resourceFiles>"`（注意：程序集戳取自游戏 `Assembly-CSharp.dll`，修改插件构图或光照时需手动递增 `portrait-vN` 版本前缀）。
  - 生产查找顺序为 `.texture` → 同键旧 `.png`（通过上限 **16 MiB**、礼让模型写的 `TextureCacheWriteQueue` 异步迁移为 `.texture` 并入 LZ4HC 队列）→ 离屏渲染生成（直接读取 `GetRawTextureData`，不在主线程 `EncodeToPNG`）。当前生产代码 `ChefGridPortraits.TryLoad` 固定传入 `supplied = null`，**不加载作者 `preview.png`**。
  - 预热批量读取预算 `6 ms/帧`，内存 LRU 上限 `Max(96, wanted.Count)`。

---

## 5. 输入保护、街机大厅与世界地图入口

- **输入沿与设备提示（`ChefGridControls` / `ChefGridButtonPrompts`）**：独立处理初次按住吞沿、确认/换帽按下沿、返回松开沿（对齐原版菜单与 LevelBrowser 手感）与方向长按重复（0.35 s 首次延迟 / 0.10 s 重复），同 `(pad, side)` 重绑定保持按住状态。分屏键盘上下轴读 `MovementY`（±0.75），确认/取消直读 InControl `KeyBindingSource`；`Esc` 统一作键盘返回，释放左 Ctrl 供换帽键使用。手柄与分屏键盘提示跟随真实键位映射，**非分屏键盘确认/返回固定显示 `Enter` / `Esc`**（换帽键仍跟随真实映射）。
- **副玩家防误退、主菜单零等待进出与菜单恢复（`ChefGridEngagementGuard` / `ChefGridPatches` / `ChefGridFrontendUpdate`）**：打开网格时向 `GamepadEngagementManager` 注册独立屏蔽令牌并排空原版 `m_cancelButtons`，直到关闭当帧结束且所有取消键松开后才释放，防止按 `Esc`/`B` 移除 P2–P4。主菜单 `FrontendChefMenu` 启用全屏网格时跳过原版 `PushForwardCamera` / `PullBackCamera` 约 2 秒镜头过渡动画，实现进出零延迟交互（网格关闭或异常退回原版轮播时自动恢复原版镜头）。`ChefGridFrontendUpdate` 在 `LateUpdate` 检测并补调停摆的原版 `FrontendRootMenu.Update()`，避免关闭主菜单网格后故事/设置页返回键失效。
- **街机大厅与世界地图（`ChefGridPlayerMenu` / `ChefGridLobby` / `ChefGridWorldMap` / `ChefGridPauseGuard`）**：
  - 街机大厅在 `LocalSetup`、`OnlineSetup`、`LocalThemeSelection`、`OnlineThemeSelection`、`Matchmake` 状态下，仅借用原版按钮外观在本地玩家名字栏中插入独立行容器 `DIYChef_ChangeChefRow`，自行维护点击、悬停、焦点与导航（上行到顶不回绕），**不修改原版 `m_menuOptions`**，也绝不注入世界地图名字栏。
  - 世界地图暂停界面直接挂钩原版 `InGameCustomisation.{Show,Update,Hide,OnDestroy}` 复用同一网格；确认后调用 `menu.Hide()` 与 `ClosePauseMenu()` 返回地图，取消则停留在暂停界面。`ChefGridPauseGuard` 在 `ChefGridLobby.Blocking` 期间排空暂停与会话 UI 键，防止松键误重开或退出。关闭时仅还原仍由本模块持有的 `GameInputConfig`。

---

## 6. 每玩家帽子、联机同步与 ModelTest 兼容

### 每玩家帽子与联机协议（`PlayerHats` / `SteamAppearance` / `PlayerHatNetwork` / `OnlinePatch`）

- 本地玩家按输入槽位 `Player<engagement>Split<split>` 在 `[PlayerHats]` 持久化帽子（默认 `@default` 遵循 `prefer.txt`），与共享 `ChefAvatarData` 解耦，允许同厨师戴不同帽子；`PlayerHatOwner` 挂在渲染实例上供主菜单、大厅与关卡内统一解析。
- SteamAppearance 随 Steam 房间 Open / Close 开始与结束。每 250 毫秒读取成员声明。外观编辑期间保留上次发布值，退出后等待连续输入稳定再发布包含所有本地槽位的快照。
- 按 Steam 成员及 Machine、Engagement、Split 匹配。快照携带会话、单调修订、协议版本、资源格式版本、官方替代和厨师、帽子指纹。本机所有已安装资源都可匹配。缺厨师时忽略槽位覆盖并使用发送者的官方替代及其默认帽。只缺帽时回退到该厨师的默认帽，再回到游戏原生状态。
- OnlinePatch 不再发送或解析旧消息 67 和 68 的载荷。没有兼容声明时保留官方外观。离线时仅保留本地用户，重排按游戏用户身份迁移本地编号。

### 首次本地显示

前台导入通过 PackageStore.TryPrepared 非阻塞探测已校验的标准包。编码锁正忙或缺包时先读取本地原图及模型，沿用已有的无损缓存，临时原图不再生成额外的 DHCF 贴图缓存。TextureUpgrade 在后台串行转换，在主线程每帧最多更新一张贴图。通过旧贴图的对象引用匹配缓存材质和 ResourceUse 持有的实例材质，保留当前骨架、模型与玩家选择。资源淘汰或关闭时取消任务。热读直接使用标准包，远端下载不触碰原图路径。

### 标准包与房间共享

- 目录元数据留在主线程，后台 SourceIndex 处理源指纹。导入工作线程按需生成或复用 packages 下的包，并沿用现有 Unity 资源所有权和 Mipmap 上传链。缺少原生编解码器时保留旧的本地加载路径，停用资源下载。
- 资源格式包含类型、源指纹、解析后的身体模板、按名称排序的部件、材质参数和最长边 2048 的 WebP Q95 数据。每个部件单独压缩，逐面检查量化还原后的退化和朝向。单包上限 8 MiB。协议 v2 下，几何与去重后的基础层 RGBA 共用 128 MiB，不单独限制几何总量。各部件的顶点数和索引合法性仍须校验。缩小层、编码临时区和 Unity 上传副本另计。房间校验逐张释放像素。包内名称不能指定缓存路径。
- 相同 PNG 只编码一次，先按部件、身体、头部的实际匹配顺序省略可回退的贴图。仍有重复时使用包格式 v3，负长度表示前面第几条贴图记录（从 1 计数，宽高必须匹配）。解码及原始 PNG 首次加载只为每组相同内容分配一份纹理，其余名称共用该对象。无额外引用时共用包格式 v2。源指纹保持原算法。
- Steam 成员数据同时发布协议 v1 的 `oc2.diychef.appearance`、`oc2.diychef.packages` 和协议 v2 的同名 `.v2` 键。按会话、修订、协议版本依次优先，包声明必须匹配相应快照。协议 v1 仅发布展开贴图引用后仍符合 8 MiB 传输、32 MiB 几何、64 MiB 合计限制的包格式 v2。超限时仍可按源指纹匹配本地资源。两套声明共用隐私检查。
- `AppearanceTexture` 在工作线程读取或生成 DXT。基础层全不透明用 DXT1，其余用 DXT5。设备不支持对应格式或任一边长无法按 4 对齐时，保留同尺寸 RGBA32。DXT 按 WebP 摘要索引，采用 DHCF Kind 3，校验宽高、块大小、整链长度和摘要。损坏时从 WebP 重建。DXT 直接上传完整链，RGBA32 由 Unity 生成缩小层。热读和原位替换共用上传逻辑。
- Steam 成员同时声明已确认外观及与会话、修订绑定的包摘要。两者独立到达时先按源指纹匹配本地安装项。收到有效包引用后才查询本地包和 online 缓存。资源校验、解码成功并落盘后才允许转发。
- **隐私、首次许可弹窗与禁止上传边界（`ShareConsentDialog` / `ShareAppearances` / `PRIVATE` / `PRIVATE_HAT=`）**：`[Network] ShareAppearances` 默认 `false`，首次升级后进入主菜单且读档完成、无原版对话遮挡时自动弹出 12 语种原生卡通浮雕弹窗 `ShareConsentDialog`（`sortingOrder = 2100`，复用 `ChefGridFrontendGuard` 隔离主菜单输入），展示共享约定与私有操作指引，并提供默认关闭的滑动开关；确认前（`ShareConsentConfirmed == false`）绝不上传任何外观包。当全局关闭或某源指纹对应的本地厨师/帽子被标记为私有时，`SteamAppearance.CanShareSource` 返回 `false`；`PackageReference.Encode` 对该源写入 32 字节全 0（不声明包摘要），`RoomPackages` 不为其启动上传预打包、不响应中继转发，且 `RoomTransfer.Room(..., shareableHashes)` 会撤销对应包的转发资格并向活跃上传发送 `Cancel`。本机显示不受影响。重新允许分享后，调度器会重新登记房间仍需的已验证包。源指纹仍随 `AppearanceSnapshot` 广播，因此已安装同款本地文件的玩家仍可直接匹配显示，未安装玩家不会收到任何文件包。
- 频道 24176 用可靠包发送请求、供给、选定、数据、确认和取消。首选原使用者，等待约两秒后向其余兼容成员询问。每台机器一次接收一个包，最多三个发送对象共享上传预算。`RoomTransfer` 每块发送 8 KiB，初始速率取 512 KiB/s 与配置上限中的较小值。`[Network] MaxUploadKiBps` 默认 1024，范围为 32–8192，下次进房生效。发送队列积压或帧间隔超过 80 ms 时暂停数据发送。握手等待上限为 35 秒，接收停滞 12 秒或上传等待回执 15 秒后超时。未取得可用外观时保留官方替代。
- 旧协议兼容隔离（`OnlinePatch`）：`Message.Deserialise` 遇到旧版 `MessageType 67` / `68` 时仅读取 8-bit 类型字节并返回 `false`（与原版未知消息行为一致），不再解析旧载荷，避免跨旧版线格式差异越界耗尽 `BitStreamReader._bufferLengthInBits` 导致 `PeerBase.HandleReceivedBatchMessage` 死循环或丢失同批次可靠消息。
- 厨师和帽子分别按包去重。使用中的房间资源、正在加载和显示的资源包固定。`online/` 和 `dxt/` 共享 2 GiB 限额，优先按最近最少使用顺序清理本机 DXT，其次清理闲置下载包。生成 DXT 不淘汰标准包。本地生成的标准包独立存储。写临时文件后原子替换。
- 进厨房关卡（`ClientKitchenLoader.ReplaceMesh`）时，若远程玩家的 DIY 厨师已在本地安装或房间包校验就绪，直接原生替换 `selectedChef` 建立完整骨架、动画与挂点（避免跨模板缺骨）；尚未就绪或进图后晚到达的外观由 `LiveChefAppearance` 在 `GameState.StartEntities` 初始化 `PlayerAttachmentCarrier` 挂点、且空手无背包动画稳定后，将克隆的外观部件绑定到原骨架（忽略零权重模板骨，已换人、离房或带权重骨骼缺失时撤销/跳过挂载）。关卡联机外观一致性仍需实机验证。

### ModelTest 粒子兼容（`ModelTestCompatibility`）

- 由 `ChefMeshReplacer.SetChefData` 后缀触发（跳过 `ChefGridPortraitActor` 离屏演员），同帧内多次更换合并为单次请求，在 `LateUpdate` 等待 `resourcesLoaded == true` 后清空 `pending` 再调用 `particleReplacer.Execute()`（允许回调期间产生的新更换继续排队）。任何反射或调用异常即告警并永久停用，绝不影响厨师加载。
