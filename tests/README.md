# DIYChefFastInit 回归测试

本目录包含 23 个独立可执行的回归测试项目与 5 个运行脚本，均**直接编译当前生产源码**并配合隔离替身，不启动 *Overcooked! 2*，也不改写游戏目录。各项目中间产物输出在被忽略的 `tests/obj/` 下。

## 环境要求

- **纯托管测试**：19 个 `.NET` 测试项目分别面向 `net10.0`（11 个）或 `net11.0`（8 个），需安装对应 .NET SDK（若本机仅安装 `.NET 11`，运行 `net10.0` 项目可附加 `-p:RollForward=Major`）。
- **需要游戏程序集的项目**：`DiskCacheRegression`、`ObjImportRegression` 及 4 个 `net35` Mono 项目需本地存在 *Overcooked! 2*（可通过 `-p:GameDir="..."` 或 `OC2_GAME_DIR` 指定）。
- **x86 Mono 脚本**：`Run-DiskCacheMonoRegression.ps1`、`Run-PlayerHatRegression.ps1`、`Run-PortraitCacheMonoRegression.ps1` 会调用 `%WINDIR%/Microsoft.NET/Framework/v4.0.30319/csc.exe` 编译 `tools/research/chef-cache-probe/MonoCacheHost.cs`，并在游戏自带 `Overcooked2_Data/Mono/EmbedRuntime/mono.dll` 中运行，且缓存相关项目需先执行 `./tools/Fetch-Lz4.ps1`。

## 运行方式

### 运行单个 .NET 回归项目

```powershell
dotnet run --project tests/I18nRegression.csproj -c Release
dotnet run --project tests/ChefGridRegression.csproj -c Release
dotnet run --project tests/ChefDefaultsRegression.csproj -c Release
dotnet run --project tests/ChefLoadingRegression.csproj -c Release
dotnet run --project tests/PlayerHatRegression.csproj -c Release
```

### 运行脚本（含 x86 Mono 与基线比对）

```powershell
# OBJ 解析与蒙皮权重基线比对（自动从 git 历史提取基线）
powershell -NoProfile -ExecutionPolicy Bypass -File tests/Run-ParserRegression.ps1

# 磁盘缓存 / 原生 SHA-256 / LZ4HC（游戏自带 x86 Mono）
powershell -NoProfile -ExecutionPolicy Bypass -File tests/Run-DiskCacheMonoRegression.ps1

# 每玩家帽子与网络报文（.NET 11 + 游戏真实 BitStream 的 x86 Mono 往返）
powershell -NoProfile -ExecutionPolicy Bypass -File tests/Run-PlayerHatRegression.ps1

# 头像二进制缓存与 PNG 迁移（游戏自带 x86 Mono + 实测 LZ4HC）
powershell -NoProfile -ExecutionPolicy Bypass -File tests/Run-PortraitCacheMonoRegression.ps1
```

### 外观包与传输

执行 tools/Fetch-Lz4.ps1 和 tools/Build-ChefCodec.ps1 后运行 tests/Run-AppearanceMono.ps1 -Resources "<Resources 绝对路径>"。附加 -Packages 可测试整包、第三人转发和同房关闭再开启分享后的中继恢复。样本应包含至少一个厨师目录。房间测试使用真实编解码器、调度器与文件系统，Steam 收发和最后的 Unity 挂载使用替身。两次运行可对比相同输入的 digest。

### 离线预生成 OBJ 网格缓存

```powershell
dotnet run --project tests/DiskCacheRegression.csproj -c Release -- --warm "<插件 Resources 目录>" "<游戏目录>/BepInEx/cache/DIYChefFastInit"
```

## 套件覆盖表

| 项目 | 目标框架 | 外部依赖 | 覆盖范围 |
| --- | --- | --- | --- |
| AppearanceMonoRegression.csproj | net35 | 游戏 Mono、LZ4、ChefCodec | WIC 缩放、WebP、Zstd、DHCF 热读、DXT1/5 缩小层、RGBA32 降级、损坏重建、取消释放、量化回退、整包及模拟第三人转发 |
| AppearanceRegression.csproj | net10.0 | 无 | 指纹、索引损坏、四人快照、预览取消与断线重连 |
| `ChefDefaultsRegression.csproj` | `net10.0` | 无 | `ChefDefaults`：官方/DIY 首位默认、联机替代顺序、`Chef_Snowman` 回退、纯 DIY 列表、未解锁过滤与初始同步派发 |
| `ChefLoadingRegression.csproj` | `net10.0` | 无 | 用原生方法替身调用 `ChefLoading.Submit`、`EnsureImmediate` 与 `Update`，验证本地首次模型分配、复用预热、换人、失败回退、远端占位和预览取消。实际渲染需实机验证。 |
| `ChefGridLoadingRegression.csproj` | `net11.0` | 无 | `ChefGridLoadingIndicator`：借用旋转图标与程序化回退环网格及旋转 |
| `ChefGridLobbyRegression.csproj` | `net10.0` | 无 | `ChefGridLobby*`、`ChefGridPlayerContext`、`ChefGridPauseGuard`、`ChefGridWorldMap`（使用 `NativeStubs` 替身） |
| `ChefGridPlayerMenuRegression.csproj` | `net10.0` | 无 | `ChefGridPlayerMenu`、`ChefGridFrontendUpdate`：街机名字栏独立按钮注入、布局导航、焦点恢复与根菜单更新恢复 |
| `ChefGridPreviewRegression.csproj` | `net11.0` | 无 | `ChefGridPreviewScene`、`ChefGridAlphaMask`、`ChefGridHeading`：固定朝向锁定、头部对齐与 Alpha `CommandBuffer` |
| `ChefGridRegression.csproj` | `net10.0` | 无 | 15 份测试覆盖 `ChefGridPanelLayout`、`ChefGridReadySet`、`ChefGridRoster`（含未解锁占位）、`ChefGridNavigation`、`ChefGridVisibility`、`ChefGridPose`、`ChefGridFraming`、`ChefGridTransparency`、`ChefGridCacheWarmup`、`ChefGridControls`、`ChefGridEngagementGuard`、`ChefGridButtonPrompts`/`PromptRules`、`ChefGridPortraitColour`（另含遗留 `ChefGridLayout`/`ScrollBar`/`DoubleClick`） |
| `ChefPreferenceRegression.csproj` | `net11.0` | 无 | `ChefPreferenceFile`：解析、注释、别名、去重、5 秒轮询、`prefer.txt.txt` 回退、同尺寸同时间戳变更检测与文件锁重试 |
| `ChefSelectionRegression.csproj` | `net10.0` | 无 | `ChefSelectionSnapshot`、`ChefSelectionMenu`：按 `(slot, split)` 取消恢复、分屏区分、玩家重排与同步顺序 |
| `DiskCacheRegression.csproj` | `net10.0` | `GameDir` | 磁盘缓存容器、网格/纹理读写、LZ4HC 压缩、写队列、`ImportWorker`、`ObjImporter`、`AssetHash`、`NativePixelBuffer`（含 `--warm`） |
| `DiskCacheMonoRegression.csproj` | `net35` | `GameDir` + x86 Mono + `lib/lz4` | 同上磁盘缓存与编解码套件在游戏自带 x86 Mono 下的运行验证 |
| `LegacyMessageCompatRegression.csproj` | `net11.0` | 无 | 跳过旧版厨师与帽子消息，保留后续消息边界 |
| `LiveChefAppearanceRegression.csproj` | `net11.0` | 无 | 关卡内远程厨师挂载和回退 |
| `I18nRegression.csproj` | `net11.0` | 无 | `Infrastructure/I18n.cs`：UTF-8 BOM、12 语种 × 全量 `TextKey` 非空与占位符一致性、繁中独立译文、OS 字体候选、动态语言跟随与异常回退 |
| `ModelTestCompatibilityRegression.csproj` | `net10.0` | 无 | `ModelTestCompatibility`：插件 ID 匹配、反射签名检查、延迟 `resourcesLoaded`、同帧合并、异常停用 |
| `ObjImportRegression.csproj` | `net10.0` | `GameDir` + 基线文件 | `ObjImporter` + `SkinWeights` 与历史基线 `a7245bbf` 的逐顶点/法线/UV/三角形一致性（经 `Run-ParserRegression.ps1` 运行） |
| `PlayerHatRegression.csproj` | `net11.0` | 无 | `PlayerHats`、`PlayerHatTransaction`、`PlayerHatMessage`、`PlayerHatNetwork`：本地/远端解析、循环、回滚、双层回退及模拟 Steam 房间 |
| `PlayerHatNativeRegression.csproj` | `net35` | `GameDir` + x86 Mono | `PlayerHatMessage` 对接游戏真实 `BitStreamWriter`/`BitStreamReader`/`ChefAvatarMessage` 的 x86 Mono 往返验证 |
| `PortraitCacheRegression.csproj` | `net11.0` | `lib/lz4` | `ChefGridPortraitCache` 与 `TextureCacheWriteQueue`：旧 PNG 迁移、格式/尺寸校验、损坏回退与队列上限（详见 [PortraitCache/README.md](PortraitCache/README.md)） |
| `PortraitCacheMonoRegression.csproj` | `net35` | `GameDir` + x86 Mono + `lib/lz4` | 同上头像缓存套件在游戏 x86 Mono 下含原生 LZ4HC 压缩解压的实测 |
| `ResourceUseRegression.csproj` | `net10.0` | 无 | `ResourceUse`：`materials` 与 `sharedMaterials` 所有权隔离、引用计数与销毁清理 |

## 覆盖边界说明

- **未纳入离线编译的模块**：生产源码中依赖重度 Unity/Harmony 宿主的编排类（如 `ChefGridMenu`、`ChefLoading`、`ResourceCache`、`RenderingPatches`、`DIYChefCustomisation` 及大部分 `Networking/` 补丁）未直接被离线项目编译，大厅与地图测试采用 `ChefGridMenu` 替身。
- **避免以原始断言总数评估覆盖率**：`ChefGridRegression` 中大量参数化断言覆盖已退役的 10×5 `ChefGridLayout` 遗留代码，汇报验证结果时应说明具体测试场景而非单纯引用断言总数。
- **不替代实机回归**：所有离线测试均不加载 UnityPlayer、不验证真实 Shader/RenderTexture 画面、真实手柄设备与双人 Steam 联机；原生边界改动必须对照 [docs/diagnostics.md](../docs/diagnostics.md) 的实机清单复核。
