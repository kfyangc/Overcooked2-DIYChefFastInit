# 日志、性能测量与验证指南

本文档用于开发调试、性能分析和实机回归验证。

## 日志文件位置

| 日志 | 路径 | 用途 |
| --- | --- | --- |
| BepInEx 主日志 | `<GameDir>/BepInEx/LogOutput.log` | 插件版本、补丁注册、缓存后端、加载/压缩分段、`Diagnostics` 采样与错误告警（检索 `DIYChef`） |
| Unity 原生输出日志 | `%USERPROFILE%/AppData/LocalLow/Team17/Overcooked2/output_log.txt` | 原生渲染、Shader、纹理上载错误与原生崩溃栈（部分底层报错仅出现在此处） |

## 关键日志关键字

### 启动、配置与热刷新

- `Imported legacy chefs.` 记录迁移备份路径。遇到 `Legacy chef detection failed`、`Legacy chef migration failed` 或 `Legacy chef dialog failed` 时，分别检查扫描、文件迁移和对话框阶段的异常。

- `Version <ver>; <assemblyLocation>` / `Patched: <method>`：核对实际加载的 DLL 路径、版本与 Harmony 补丁清单。
- `Register chefs=<n> hats=<n> elapsedMs=<ms> (metadata only)`：读档后轻量元数据登记耗时；失败时输出 `Registration failed <path>: <ex>`。
- `Skipping built-in hat: missing Hat_...` 表示厨师模板缺少对应的原版帽子节点。检查后面是否有 `Register chefs=`，确认登记流程走完。若缺少 `Hat_Baseballcap`，依赖该节点的自定义帽子也无法构建。
- `Reloaded prefer.txt entries=<n> privateChefs=<n> privateHats=<n> (existing chefs and resource caches preserved)`：5 秒轮询触发热刷新成功；文件被占用或解析异常时输出 `prefer.txt read will retry: ...` 或 `prefer.txt refresh kept the previous configuration: ...`。
- `ModelTest particle compatibility enabled: <pluginId>` / `ModelTest particle compatibility disabled; chef loading continues. ...`：ModelTest 兼容层状态（未安装时保持静默）。

### 磁盘缓存与后台 LZ4HC 压缩

- `Disk cache checksum backend=<windows-native|managed>`：SHA-256 校验后端；回退时输出 `Native SHA-256 unavailable; using managed fallback: ...`。
- `Texture cache compression=LZ4HC level=9; native=x86` / `LZ4 unavailable; keeping raw texture cache: ...`：原生 LZ4 1.9.4 初始化状态。
- `Compressed texture cache <file> codec=<LZ4HC|raw> pixelBytes=<n> storedBytes=<n>`：后台单文件无损压缩完成记录（无收益时记 `codec=raw`）。
- `Disk cache fallback <path>: ...` / `Portrait cache write failed <path>: ...`：缓存未命中、损坏重建或写入失败降级。

### 按需加载、切换耗时与内存回收

- `Import <name> readParseMs=... meshDiskHits=... textureDiskHits=... textureReadMs=... meshReadMs=... materialReadMs=... meshSourceReadHashMs=... cacheReadMs=... payloadHashMs=... textureDecodeMs=... meshDecodeMs=... workerCpuMs=... collections=... files=... hashContexts=... nativeHashes=... nativePixelBytes=...`：后台工作线程完整分段统计。
- `Texture <name>/<key> source=<package|disk-lz4|disk-pixels|png> format=<format> size=<width>x<height> decodeUploadMs=...` 记录单张贴图的来源、格式、尺寸和主线程上传耗时。
- `Ready <name>/<type> prepareMs=... cacheBytes=...` / `PrepareCost <name>/<type> mainThreadMs=...`：资源就绪总耗时与主线程累计分片耗时。
- `Apply <head>/<type> inputToApplyMs=...` / `<type> synchronous compatibility waitMs=...` 分别记录异步切换延迟和首次显示等同步路径的等待时间。
- `Evict <name> bytes=<n> reason=cache-budget`：超预算回收闲置缓存。
- `Loading failed chef=<name> ...` / `Apply failed <head>: ...`：单厨师加载或应用失败（会话内锁存）。

### 厨师网格、预览与 `[CancelTrace]`

- `Chef grid opened entries=<n> layout=<single-split-Spacious|single-split-Cozy|single-split-Standard|parallel-cards> parallelPlayers=<n>` / `Chef grid opened from own player name menu` 记录前端与街机大厅的网格打开情况。
- `Chef grid unavailable; original menu retained: ...` / `Chef grid closed after an error; original menu retained: ...` / `Portrait studio unavailable; ...` / `Live preview unavailable: ...`：网格或预览降级告警。
- `[CancelTrace] Restoring missing native FrontendRootMenu.Update after chef grid.`：关闭主菜单网格后检测到原版根菜单停摆并自动补调。
- `[CancelTrace] frame=... <reason> focus=... dialogs=... grid=... lobbyBlocking=... stack={...}`：由 [Diagnostics/FrontendCancelTrace.cs](../Diagnostics/FrontendCancelTrace.cs) 输出的前端取消链只读诊断（**注**：当前版本在正式构建中始终启用，不受 `Diagnostics` 开关控制）。

### 开启 `[Loading] Diagnostics = true` 时的附加指标

- `Bind <res>/<part> vertices=<n> bones=<n> readable=<bool>`：各部件绑定细节。
- `ApplyCost <head> elapsedMs=<ms>` / `FirstCameraRender <chef> inputToRenderMs=<ms> frame=<n>`：单次应用耗时与首个相机绘制帧回调延迟。
- 每 5 秒输出一次 `Sample`：
  `Sample frames=<n> p95Ms=<ms> maxMs=<ms> privateBytes=<n> workingSet=<n> cacheBytes=<n> temporaryBytes=<n> nativePixelBytes=<n> pinned=<n> budgetBlockedByPins=<bool> pending=<n> active=<name|->`

## 性能与 32 位进程内存测量方法

- **Windows 原生内存采样**：游戏自带 x86 Mono 下 `Process.PrivateMemorySize64` 返回 `0`，因此 [Diagnostics/ProcessMemory.cs](../Diagnostics/ProcessMemory.cs) 通过 `psapi.dll!GetProcessMemoryInfo` 采集真实 `privateBytes` 与 `workingSet`。评估 32 位地址空间压力时，需在**主菜单冷启、连续浏览网格、进入关卡、返回大厅**等明确状态下同步记录 `privateBytes`、`workingSet` 与 `cacheBytes`。
- **解读计时数据时必须遵守的边界**：
  1. **禁止累加嵌套子项或独立中位数**：`Import` 行中的 `meshSourceReadHashMs`、`cacheReadMs`、`payloadHashMs`、`textureDecodeMs`、`meshDecodeMs` 均嵌套在 `textureReadMs` / `meshReadMs` 之内，不可重复相加。
  2. **离线 x86 Mono 探针不等于游戏实测帧耗时**：表中离线性能探针在热 OS 页缓存上运行时，不加载 UnityPlayer、不创建 Unity 对象、不执行 GPU 上传，也不反映主线程帧竞争与 GC 停顿；现代 `.NET 10` 基准同样不能代表游戏内旧 x86 Mono（CLR 2.0）表现。
  3. **采样口径局限**：`FirstCameraRender` 仅表示 Unity 相机完成该帧绘制回调，不代表显示器扫描输出或 GPU 硬件耗时；`collections` 为全进程 GC 次数而非单次导入因果证明；`workerCpuMs` 受 Windows 线程 CPU 计时粒度限制；`LZ4HC` 压缩显著降低磁盘体积（实测约 91%），但在部分贴图上解压时间可能略高于原始像素读取。

## 离线诊断与基准工具

均不启动游戏，也不修改游戏原资源：

| 工具 | 入口 | 用途 |
| --- | --- | --- |
| 缓存与校验探针 | `tools/research/chef-cache-probe/Run-Probe.ps1` | 在游戏 x86 Mono 下实测 CryptoAPI vs 托管 SHA-256、网格批量解码与导入循环耗时 |
| 网格格式探针 | `tools/research/cache-formats/Run-MeshFormatProbe.ps1` | 对比 `.obj` 原解析与 `.mesh` 缓存的体积、耗时与逐顶点一致性（见其 [README](../tools/research/cache-formats/README.md)） |
| 头像缓存探针 | `tools/research/portrait-cache-formats/Run-PortraitCacheProbe.ps1` | 对比 PNG（GDI+ 代理）与 `.texture` Schema 1/2 体积与读取耗时（见其 [README](../tools/research/portrait-cache-formats/README.md)） |
| 纹理压缩对比 | `tools/research/texture-compression/Run-Probe.ps1` | 评估 Raw / LZ4 / LZ4HC / Zstd / Deflate 等编解码器在 x86 Mono 下的速度与压缩率 |
| 离线纹理压缩器 | `tools/Compress-TextureCache.ps1` | 离线批量压缩缓存根目录顶层的 Schema 1 `*.texture`（不含 `portraits/`） |

## 实机回归验证清单

离线托管与 Mono 回归（见 [tests/README.md](../tests/README.md)）无法覆盖 Unity 渲染管线、原生 UI 布局、真实设备输入与双人 Steam 联机。发布或改动原生边界前，按影响范围核对以下实机项，并在汇报中严格区分“已实测项”与“未实测项”：

- [ ] 用临时副本验证旧版迁移。让两个改名目录同时可用，其中一份没有 DLL。检查主菜单先显示迁移提示，切换来源、取消、再次启动后确认，核对路径、手柄焦点、分享提示顺序、厨师和帽子刷新以及备份。新版名单已有厨师时应跳过。
- [ ] **读档启动与冷/热缓存**：冷启清空 `BepInEx/cache/DIYChefFastInit/` 与二次热启，核对 `Disk cache checksum backend=windows-native`、`Texture cache compression=LZ4HC level=9` 及后台压缩无报错
- [ ] 在 **主菜单选人网格** 验证单人宽松 6×4、舒适 7×5 和标准 9×6。切换档位后选中项保持可见，编辑列表每栏固定 5×6，2–4 人分别为 6、4、3 列，每列 4 行。检查半透明背景、玩家围巾色高亮、悬停/单击确认、再确认重编、仅 P1 返回取消还原、副玩家不被 `Esc`/`B` 踢出，以及关闭网格后故事/设置页返回键正常。
- [ ] **主菜单首次显示**分别检查固定首选 DIY、启动随机选中其他 DIY、官方首选。冷启动与热启动时本地玩家第一帧应直接显示所选厨师。随机模式下核对未选中的首位 DIY 没有提前占用预热任务，并记录 `FrontEnd synchronous compatibility waitMs`（已就绪时无需等待）。
- [ ] **未解锁官方厨师占位**：`prefer.txt` 包含未解锁 DLC/关卡厨师时，原位显示“未解锁”/“LOCKED”、不加载头像、鼠标不可点且方向键/翻页自动跳过
- [ ] **512×512 实时预览与 256×256 缩略图**：核对透明背景无黑边/白边、固定朝向 −21.64° 且头部水平对齐、眨眼/眼睛/眼镜无穿模、缩略图加载旋转动画与二次打开缓存命中
- [ ] 在 **编辑列表** 中悬停未启用的 DIY 厨师，点击固定预览，启用后连续换帽和排序。检查预览与头像同帽，停用再启用可恢复原帽。返回后核对各玩家选角、独立帽子和确认状态，检查多人模式下编辑按钮与标题、随机模式按钮之间的间距。
- [ ] 在选人网格和编辑列表快速划过多张头像，检查预览没有突然放大、空白或短暂切回已选厨师。拖动已启用头像跨页排序，核对橙色序号与保存位置一致。滚动后按 Esc 取消，检查顺序、文件和原滚动位置不变。
- [ ] **`prefer.txt` 5 秒热刷新与自定义默认厨师**：修改排序与 `HAT=` 后 5 秒内自动刷新网格与受影响小图；将 DIY 厨师放首位进游戏/加本地玩家自动选用；纯 DIY 列表无多余雪人且联机回退 `Chef_Snowman`
- [ ] **独立换帽与持久化**：同厨师多人戴不同帽子，按键/箭头循环、点帽名还原默认、取消回滚、确认后写入 `[PlayerHats]` 并在主菜单/大厅/关卡内保持一致
- [ ] **街机大厅与世界地图入口**：街机本地玩家名字栏出现“切换厨师”且不影响原版导航；世界地图暂停界面“更换厨师”确认返回地图、取消保留暂停；`GridEnabled=false` 正确恢复原版轮播并隐藏大厅网格入口
- [ ] **双人 Steam 联机（同版本）**：双方均有/单方缺失 DIY 厨师与自定义帽子时的外观与帽子双层回退（缺失 DIY 厨师时使用对方联机替代官方厨师及其 `prefer.txt` 默认帽，不串用槽位覆盖）
- [ ] **ModelTest 兼容与资源释放**　安装 ModelTest 后，分别检查首次加载、缓存命中和销毁餐车厨师时的粒子特效及材质。长时间切换时开启 `Diagnostics`，检查内存能否稳定回落。
- [ ] 在玩家加入、离开或重排后，检查预览、输入焦点和帽子是否仍对应原玩家。测试菜单过渡期间确认或取消，以及退回菜单后再次选人。
- [ ] 分别测试资源损坏、读档时无法读取单个 `INFO`、缩略图写入期间关闭选人界面。记录读档是否完成、其他厨师是否可选及重新进入后的表现。
- [ ] 用测试模板分别保留两顶原版帽子、只保留圣诞帽、只保留棒球帽、两顶都不保留。确认读档后能进入主菜单，缺失的帽子只记警告，其他帽子仍能登记。再次读档和刷新偏好后，检查帽子列表与资源缓存没有重复项。

## 联机外观与贴图验证

- [ ] 首次本地使用未缓存的高清样本，确认先显示原图，日志出现 Switched local textures to 2048 Q95 后观察同一模型的透明边缘和玩家色。切换或取消后不得串图。再次加载时核对 source=package、format 和 size，确认全不透明用 DXT1、带透明度用 DXT5，缺少对应设备支持时保持原尺寸 RGBA32。

观察日志中的 package、provider、handshakeMs、verified bytes 和 elapsedMs。owner 表示从使用者取得，peer 表示从同房其他持有者取得。它们不能区分 Steam 直连和 Steam 中继。握手超时、数据停滞与回执超时分别记录。Keeping original in-game appearance 表示未能安全挂载部件。

- [ ] 分别检查首次确认前、关闭分享、单独标记私有和重新开启分享。记录已装同款时的显示、未安装时的下载、同房转发以及取消预览后的表现。
- [ ] 两名新版玩家使用不同目录和旧编号，分别验证已启用、未启用、无资源三种情况。浏览、取消、分屏换帽和快速确认时记录远端变化次数。
- [ ] 用新版、旧版和原版房主分别测试。模拟房主可达但两名客机之间握手超时，核对第三名成员能否提供已验证的包。记录开局时下载尚未完成、使用者退出、晚加入、重连、第三人转发、缓存命中、无人可用的表现。
- [ ] 关卡内对照移动、切菜、拿锅、放下、背包、传送、暂停菜单、换帽、眨眼、玩家染色与场景切换。检查挂点和动作连续性，记录任何保留替代外观的情况。
- [ ] 对照冷启动、第二次进房和原插件的首次显示耗时、峰值工作集、P95 帧耗时、总上传与房主延迟。离线编解码时间不能代替这些实机数据。
