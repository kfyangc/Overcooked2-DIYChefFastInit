# 子系统架构与关键不变量

本文档记录 `DIYChefFastInit` 各核心子系统的设计边界与不可破坏的运行时不变量。修改对应模块前请先核对相关条款。

## 1. 插件启动、元数据登记与 `prefer.txt` 热刷新

### 启动与补丁注册顺序（`DIYChefPlugin`）

- 插件 GUID 为 `dev.gua.overcooked.diychef`（与上游 `OC2DIYChef` 及 Harmony ID 保持一致，配置文件沿用 `BepInEx/config/dev.gua.overcooked.diychef.cfg`）。
- `Awake()` 依次绑定 `ChefLoading`、`ChefGridMenu`、`PlayerHats` 配置，注册全部 Harmony 补丁（`Patch`、`FrontendChefCustomisationPatch`、`ChefGridPatches`、`FrontendCancelTrace`、`ChefGridFrontendUpdate`、`ChefGridLobbyPatches`、`ChefGridPlayerMenu`、`ChefGridWorldMap`、`OnlinePatch`、`Patch.PatchInternal`）。
- `Start()` 在 BepInEx Chainloader 创建完全部插件后初始化 `ModelTestCompatibility`。
- `OnDestroy()` 逆序安全释放大厅会话、网格菜单、主题贴图、输入屏蔽器、头像缓存、ModelTest 桥接、加载器与帽子事务。

### 轻量登记、默认厨师与联机替代（`DIYChefCustomisation` / `ChefDefaults`）

- 读档成功后仅登记 `INFO`（`ID`、`BODY`）、选择顺序、帽子清单与资源文件路径，**不在启动阶段解析 OBJ 或解码 PNG**；重复读档不得重复登记或重复订阅事件。
- 必须严格区分两个概念（`ChefDefaults`）：
  - **默认厨师（`initialChefID` / `initialDIYChefID`）**：`prefer.txt` 中第一个有效且可用的厨师（可以是已登记的 DIY 厨师或已解锁官方厨师）。进入游戏或添加尚未选人的本地玩家时（`NetworkUtils.SelectRandomAvatar` 前缀）自动应用，不重置已选好的本地玩家或远端玩家。
  - **联机替代官方厨师（`defaultChefID` / `defaultChefHead`）**：`prefer.txt` 中第一个**已解锁的官方厨师**；若列表中没有任何可用官方厨师，则弹出 `DefaultInvalid` 提示并回退到 `Chef_Snowman`。有效的纯 DIY 列表不会因回退而被插入雪人条目；仅当整个列表没有任何可选条目时才补入替代厨师。
- `BODY` 默认模板为 `AvatarDirectory.Avatars[15]`，登记时对原版身体网格的顶点权重缺陷执行 `FixBodyMeshBug`（修正 `boneWeights[166]` 与 `[256]`）。

### `prefer.txt` 5 秒热刷新与大厅快捷切人（`ChefPreferenceFile` / `ChefPreferences`）

- `Update()` 每 5 秒（`Time.realtimeSinceStartup`）读取 `<pluginDir>/prefer.txt`（兼容 `prefer.txt.txt`），通过 `(path, content)` 精确比对识别同尺寸同时间戳修改；文件被编辑器锁定时保留旧配置并在下个 5 秒重试。
- 热刷新采用增量合并：保留已有 DIY 厨师 ID 与已缓存资源，仅新增未登记条目；更新完成后递增 `PreferenceRevision`，触发 `PlayerHatNetwork.Refresh()` 与 `ChefGridMenu.RefreshPreferences()`（仅失效默认帽发生变更的小图）。
- **异常回滚边界**：热刷新失败时恢复 `preferredChefs`、`enableLobbySwitchChef`、`defaultChefID`、`initialChefID`、`initialDIYChefID` 并安排下次重试（已追加的 `diyChefs` 与 `defaultChefHead` 不会回滚）。
- **`LOBBYSWITCHCHEF=TRUE` 门禁（`SelectionPatches`）**：仅在 `ChefGridMenu.Active != null || ChefGridLobby.Blocking` 时暂停，**不检查 `GridEnabled`**；因此网格关闭期间该快捷键仍可在大厅工作。

---

## 2. 按需加载、主线程预算与资源所有权

### 前端异步调度、预热与同步显示（`ChefLoading`）

- 网格预览和已有模型的普通前端切换通过 `FrontendChef.SetChefData` 前缀拦截未就绪的 DIY 厨师/帽子，保留旧模型继续渲染，仅对每个 `ChefMeshReplacer.GetInstanceID()` 保留最新请求。
- `Update()` 每次只推进一个活跃 `ResourceCache.Prepare()` 协程（玩家预览请求优先于独立 `requestedHats`），主线程每帧工作预算约 **3 ms**（后台 `ImportWorker` 尚未结束时立即 `yield`）。单次原生 Unity 调用（如 `Texture2D.Apply`）无法被预算抢占。
- 注册后预热默认 DIY 厨师的 `FrontEnd` 模型，关卡内绑定后预热该厨师的 `UI` 模型。预热在玩家请求和独立帽子之后调度，共用原有预算。关卡厨师引用归零后取消未完成的 UI 预热。
- **同步路径（`EnsureImmediate`）** 覆盖关卡、非网格首次显示、UI 模型和 `UIPlayerMenuBehaviour` 菜单。：由 `ChefMeshReplacer.SetChefData` 前缀触发，复用同资源同型号的进行中任务，取消冲突任务，通过 `Thread.Sleep(1)` 同步等待所需厨师与帽子就绪，单独记录 `<modelType> synchronous compatibility waitMs=...`。加载失败时回退至 `chef.template`。
- **LRU 预算回收（`Trim`）**：当估算缓存字节超过 `[Loading] CacheBudgetMiB` 或常驻厨师数超过 `MaxCachedChefs` 时，按 `LastUsed` 回收闲置条目；`Bytes == 0`、`References != 0`、`resource == active` 或仍在等待队列（`Wants`）中的资源绝不回收。
- **会话级失败锁存**：单次导入失败（`ImportFailed` / `FailedModels`）在当前游戏会话内保持锁存，不自动重试。

### 资源所有权、蒙皮绑定与材质隔离（`ResourceCache` / `MeshBinding` / `ResourceUse`）

- `ResourceCache.Own<T>` 追踪所有插件创建的 Unity 对象，准备单型号变体时记录回滚检查点，确保取消或异常不会销毁已发布的其他型号变体。
- **每渲染器独立蒙皮网格**：保留原始不可变几何数组，为每个渲染器新建完整绑定网格并保持 `mesh.isReadable == true`（**绝不在克隆预制体前调用 `UploadMeshData(true)`**）。刚性部件用 `SkinQuality.Bone1`，`Body_Body` 用 `SkinQuality.Bone2` 按顶点高度计算权重并降序排列；`bindposes` 与 `boneWeights` 必须在 `mesh.triangles` 之前赋值；超过 65,535 顶点自动启用 `IndexFormat.UInt32`。
- **完整身体替换补丁**：`ChefMeshReplacer.ReplaceModel` transpiler 按方法签名与前置 `Ldstr "Body"` 定位并回退至 `"Body_Body"`，不依赖易碎的固定 IL 下标。
- **渲染器实例材质隔离（`ResourceUse`）**：仅挂在运行期实例（绝不挂在预制体），维护 `ResourceCache.References` 引用计数。`CaptureMaterials()` 必须遍历 `renderer.materials`（强制取得每渲染器独立副本，不读取 `sharedMaterials`，也不凭名称中的 `"(Instance)"` 猜测所有权），并排除 `ResourceCache.OwnsMaterial()` 管理的共享材质，防止销毁餐车厨师时误毁 `ModelTest` 等外部插件的共享粒子预制体材质。

---

## 3. 持久化磁盘缓存与无损 LZ4HC 压缩

### 统一二进制容器（`AssetDiskCache` / `MeshDiskCache` / `TextureDiskCache`）

- 缓存根目录固定为 `BepInEx/cache/DIYChefFastInit/`（小图在 `portraits/`，释放的原生 LZ4 库与许可证在 `native/`）。
- 缓存文件名由规范化大写全路径的托管 SHA-256 十六进制串生成（避免短路径初始化 Windows 原生加密上下文），扩展名为 `.mesh` 或 `.texture`。
- **76 字节统一文件头**：`Magic = 0x46434844`（`"DHCF"`）、`Schema`（`1` = 原始网格/原始纹理，`2` = 可压缩纹理）、`Kind`（`1` = Mesh，`2` = Texture）、`SourceHash`（源文件完整 32 字节 SHA-256，可检测同尺寸同时间戳修改；生成型头像传 `null`）、`PayloadHash`（**未压缩**载荷的 32 字节 SHA-256）。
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

- 挂载于独立顶层 1280×720 `ScreenSpaceOverlay` 画布（`sortingOrder = 2000`），避免继承父菜单缩放破坏 `CanvasScaler`。
- 1–4 位本地玩家并排各自独立面板：固定 4 行，列数按人数自适应为 **15 / 7 / 4 / 3 列**（72 px 格 + 4 px 间隙，间隙不命中）。玩家状态条与选框取 `SelectedChefData.Colour.MaskColour × 4`（钳位至 `[0, 1]`），黑色标签经 `alignByGeometry` 垂直居中；未选中头像保持原亮度（`UnselectedDimOpacity` 已移除）。
- 各本地玩家并行移动、换帽与独立确认（再按确认可重新编辑自己）；全部确认后统一提交退出。**仅 P1** 触发取消，取消通过按稳定输入身份 `(engagement, split)` 记录的 `ChefSelectionSnapshot` 与 `PlayerHatTransaction` 还原全部参与者的初始官方厨师、DIY ID 与帽子。
- 鼠标悬停选格（不自动滚动）、单击直接确认；静止鼠标不抢占手柄光标。
- **未解锁官方厨师**：`ChefGridRoster.Build` 在 `Enabled` 时保留 `prefer.txt` 中未解锁官方厨师条目（`Locked = true`），网格原位渲染 `未解锁` / `LOCKED` 占位，不发起头像加载，禁止鼠标悬停/点击，并由 `ChefGridNavigation.MoveSelectable` 在方向键与翻页时跳过。
- 网格初始化或运行期遇到未处理异常时自动关闭并退回原版轮播菜单（当前宿主菜单会话内锁存降级）。
- **统一 12 语种本地化与动态字体（`Infrastructure/I18n.cs`）**：全部玩家可见文本（警告弹窗、厨师网格、街机大厅名字栏按钮）收敛为强类型 `TextKey` 与 `I18n.Get` / `I18n.Format`，实时跟随 `Localization.GetLanguage()` 并在缺失或异常时回退 `English`（12 语种独立词条表，简繁分开）。`ChefGridMenu` 经 `I18n.GetUiOsFontCandidates` 按语种选择系统清晰动态字体，并为 `ui.Player`、`ui.Kind`、`ui.Status` 与按钮标签启用 `BestFit` 防止窄面板长文案截断。

### 512×512 实时预览与 128×128 静态缩略图（`ChefGrid/Portraits/`）

- **实时预览（`ChefGridLivePreview` / `ChefGridHeading` / `ChefGridAlphaMask`）**：
  - 每位本地玩家独立在空间隔离坐标 `(10000 + (slot + 1) * 100, -10000, 10000)` 维护一个 512×512 `ARGB32` `RenderTexture`（**不写入磁盘缓存**），使用 `UnscaledTime` / `AlwaysAnimate` 播放原版选人动画；离屏 `FrontendChef` 清空缓存以确保原版 `SetCorrectAnimations` + `TrigChooseChef` 正确触发，避免眼镜/眼睛错位。
  - `ChefGridHeading` 在原版动画更新后将 `Jnt_Body` 水平朝向锁定为 `−21.6362°`，再修正 `Head` 水平朝向与身体对齐，同时保留点头/歪头/眨眼动作。
  - `ChefGridAlphaMask` 通过 `CommandBuffer`（`CameraEvent.AfterEverything`，`UI/Default` 仅写 `_ColorMask = Alpha`）为可见厨师渲染器补写透明通道（排除隐藏节点与粒子），解决原版 UI 厨师 Shader 只写 RGB 的问题。
- **静态缩略图（`ChefGridPortraits` / `ChefGridPortraitCache`）**：
  - 统一使用中性 `No_Team` 服装与厨师在 `prefer.txt` 中的默认帽，跨玩家与场景共享 128×128 缓存；离屏影棚采用单位缩放（1×），恢复中性预制体姿势并按骨骼权重剔除 `Eyes2_Blinks` 面片，结合脸部/眼睛/下巴标尺与烘焙顶点取景，经黑+白双底渲染由 `ChefGridTransparency.Combine` 数学还原透明通道，采样模式为 `Clamp` + `Bilinear`。
  - 磁盘缓存键格式为 `"portrait-v10-default-hat|<headName>|<hat>|<yaw>|<colour>|<Assembly-CSharp.dll Size/Ticks>|<resourceFiles>"`（注意：程序集戳取自游戏 `Assembly-CSharp.dll`，修改插件构图时需手动递增 `portrait-vN` 版本前缀）。
  - 生产查找顺序为 `.texture` → 同键旧 `.png`（通过上限 **8 MiB**、礼让模型写的 `TextureCacheWriteQueue` 异步迁移为 `.texture` 并入 LZ4HC 队列）→ 离屏渲染生成（直接读取 `GetRawTextureData`，不在主线程 `EncodeToPNG`）。当前生产代码 `ChefGridPortraits.TryLoad` 固定传入 `supplied = null`，**不加载作者 `preview.png`**。
  - 预热批量读取预算 `6 ms/帧`，内存 LRU 上限 `Max(96, wanted.Count)`。

---

## 5. 输入保护、街机大厅与世界地图入口

- **输入沿与设备提示（`ChefGridControls` / `ChefGridButtonPrompts`）**：独立处理初次按住吞沿、按下沿与方向长按重复（0.35 s 首次延迟 / 0.10 s 重复），同 `(pad, side)` 重绑定保持按住状态。分屏键盘上下轴读 `MovementY`（±0.75），确认/取消直读 InControl `KeyBindingSource`；`Esc` 统一作键盘返回，释放左 Ctrl 供换帽键使用。手柄与分屏键盘提示跟随真实键位映射，**非分屏键盘确认/返回固定显示 `Enter` / `Esc`**（换帽键仍跟随真实映射）。
- **副玩家防误退与菜单恢复（`ChefGridEngagementGuard` / `ChefGridFrontendUpdate`）**：打开网格时向 `GamepadEngagementManager` 注册独立屏蔽令牌并排空原版 `m_cancelButtons`，直到关闭当帧结束且所有取消键松开后才释放，防止按 `Esc`/`B` 移除 P2–P4。`ChefGridFrontendUpdate` 在 `LateUpdate` 检测并补调停摆的原版 `FrontendRootMenu.Update()`，避免关闭主菜单网格后故事/设置页返回键失效。
- **街机大厅与世界地图（`ChefGridPlayerMenu` / `ChefGridLobby` / `ChefGridWorldMap` / `ChefGridPauseGuard`）**：
  - 街机大厅在 `LocalSetup`、`OnlineSetup`、`LocalThemeSelection`、`OnlineThemeSelection`、`Matchmake` 状态下，仅借用原版按钮外观在本地玩家名字栏中插入独立行容器 `DIYChef_ChangeChefRow`，自行维护点击、悬停、焦点与导航（上行到顶不回绕），**不修改原版 `m_menuOptions`**，也绝不注入世界地图名字栏。
  - 世界地图暂停界面直接挂钩原版 `InGameCustomisation.{Show,Update,Hide,OnDestroy}` 复用同一网格；确认后调用 `menu.Hide()` 与 `ClosePauseMenu()` 返回地图，取消则停留在暂停界面。`ChefGridPauseGuard` 在 `ChefGridLobby.Blocking` 期间排空暂停与会话 UI 键，防止松键误重开或退出。关闭时仅还原仍由本模块持有的 `GameInputConfig`。

---

## 6. 每玩家帽子、联机同步与 ModelTest 兼容

### 每玩家帽子与联机协议（`PlayerHats` / `DIYChefNetwork` / `PlayerHatNetwork` / `OnlinePatch`）

- 本地玩家按输入槽位 `Player<engagement>Split<split>` 在 `[PlayerHats]` 持久化帽子（默认 `@default` 遵循 `prefer.txt`），与共享 `ChefAvatarData` 解耦，允许同厨师戴不同帽子；`PlayerHatOwner` 挂在渲染实例上供主菜单、大厅与关卡内统一解析。
- **自定义消息协议**：`OnlinePatch.MessageDeserialisePatch` 通过 `BitStreamReaderExtension.ReadByteAhead(8)` 预读消息类型并在 `NetworkMessageTracker` 中跳过统计：
  - **类型 `67`（`DIYChefMessage`）**：保持与上游兼容；C→S 携带 `ChefAvatarMessage` + `8-bit diyChefID`，S→C 广播 `UsersChangedMessage` + 4 个 `8-bit userDIYChefID`。
  - **类型 `68`（`PlayerHatMessage`）**：1-bit `ServerSnapshot` + 3-bit `count (0..4)` + 每用户 `ChefAvatarMessage` 及 3 个 8-bit 长度前缀 UTF-8 字符串（上限 255 字节）：`Hats`（槽位覆盖）、`ChefHats`（发送者当前厨师的 `prefer.txt` 解析帽）、`DefaultHats`（发送者联机替代官方厨师的 `prefer.txt` 解析帽）。**报文不含版本号，要求房主与全部客机使用相同版本**。
- **远端帽子解析与回退不变量**：
  - 房主原样缓存自身未安装的远端帽子名，确保转发给其他客机时不丢信息。
  - 在收到某位远端玩家的首个类型 `68` 报文前（或对方未安装本模组时），暂以本机 `prefer.txt` 解析；收到报文后完全以对方上报结果为准：
    1. 若对方所选 DIY 厨师在本机缺失（`DefaultFallback = true`），渲染对方联机替代官方厨师并固定使用对方上报的 `DefaultHats`（**忽略其槽位覆盖**，防止原厨师帽子串到替代厨师上）。
    2. 否则，若对方 `Hats` 覆盖不为 `@default` 且本机可用则使用 `Hats`；若缺失则优先回退到对方上报且本机可用的 `ChefHats`；若仍为空或本机缺失，返回 `""` 交由游戏恢复该模型的默认帽子状态（不套用观看者的 `prefer.txt`）。
- **用户变更与断线清理（`UserSyncPatches`）**：断线或切离线时压缩 `userDIYChefID` 仅保留本地玩家；`ClientUserSystem.OnUsersChanged` 按 `(Machine, Engagement, Split)` 重映射 `userDIYChefID`（用标志位避免经 `DIYChefNetwork` 触发时重复重映射）。

### ModelTest 粒子兼容（`ModelTestCompatibility`）

- 由 `ChefMeshReplacer.SetChefData` 后缀触发（跳过 `ChefGridPortraitActor` 离屏演员），同帧内多次更换合并为单次请求，在 `LateUpdate` 等待 `resourcesLoaded == true` 后清空 `pending` 再调用 `particleReplacer.Execute()`（允许回调期间产生的新更换继续排队）。任何反射或调用异常即告警并永久停用，绝不影响厨师加载。
