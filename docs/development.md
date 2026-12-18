# 开发与构建指南

本文档面向 `DIYChefFastInit` 的开发者与贡献者，说明本地构建、版本管理、源码结构、回归测试与外部兼容契约。

## 环境要求

- **游戏与插件运行环境**：Windows Steam x86 版 *Overcooked! 2*（含 BepInEx 5 x86），用于提供编译期引用的游戏 `Managed/` 与 `BepInEx/core/` 程序集
- **.NET SDK**：
  - 编译主插件需 .NET SDK（[OC2DIYChef.csproj](../OC2DIYChef.csproj) 通过 `FrameworkPathOverride=$(GameDir)/Overcooked2_Data/Managed` 面向 `.NET Framework 3.5` / `C# 7.3`，开启 `AllowUnsafeBlocks`）
  - 运行全部独立回归测试需 `.NET 10 SDK` 与 `.NET 11 SDK`（详见 [tests/README.md](../tests/README.md)）
  - 运行 x86 Mono 回归脚本与离线探针需 Windows 自带 `.NET Framework 4.0` `csc.exe` 与游戏内嵌 `Overcooked2_Data/Mono/EmbedRuntime/mono.dll`

## 构建命令

```powershell
# 1. 下载并校验固定版本的官方 x86 LZ4 动态库（写入被忽略的 lib/lz4-win-x86.dll）
./tools/Fetch-Lz4.ps1

# 构建静态链接 WebP、Zstd 和 rgbcx 的 Win32 模块，需要 Visual Studio 2022 C++ 和 CMake
./tools/Build-ChefCodec.ps1

# 2. 编译 Release 产物（也可预先设置环境变量 OC2_GAME_DIR）
dotnet build -c Release "-p:GameDir=<Overcooked! 2 安装目录>"
```

- **构建产物**：`bin/Release/DIYChefFastInit.dll`（不复制游戏与 BepInEx 程序集）
- **前置校验**：`CheckGameDirectory` 目标在编译前校验 `lib/lz4-win-x86.dll` 与 `lib/ChefCodec-x86.dll` 及 `$(GameDir)/Overcooked2_Data/Managed/Assembly-CSharp.dll` 是否存在
- **内嵌资源**：[OC2DIYChef.csproj](../OC2DIYChef.csproj) 将以下资源直接嵌入插件 DLL，安装时只需单个 `DIYChefFastInit.dll`：
  1. `lib/lz4-win-x86.dll` → `OC2DIYChef.Native.LZ4.x86`（首次运行时释放至 `BepInEx/cache/DIYChefFastInit/native/`）
  2. `third_party/lz4/LICENSE` → `OC2DIYChef.Native.LZ4.LICENSE`（随原生库写出 `LZ4-LICENSE.txt`）
  3. `lib/ChefCodec-x86.dll` 及 `libwebp` `COPYING`、`Zstd` `LICENSE`、`rgbcx` MIT 许可（按原生模块摘要释放到缓存目录；升级原生接口后须重新执行 `tools/Build-ChefCodec.ps1`）

### 版本号唯一来源

[Plugin/Version.cs](../Plugin/Version.cs) 中的 `PluginVersion.Value` 是版本号的唯一来源：

- `[BepInPlugin]`（[Plugin/DIYChefPlugin.cs](../Plugin/DIYChefPlugin.cs)）直接引用 `PluginVersion.Value`
- `AssemblyVersion` / `AssemblyFileVersion`（[Properties/AssemblyInfo.cs](../Properties/AssemblyInfo.cs)）直接引用 `PluginVersion.Value`
- [OC2DIYChef.csproj](../OC2DIYChef.csproj) 在构建期通过正则从 `Plugin/Version.cs` 读取 `<Version>`

设计文档与 README 中不硬编码具体版本号。

## 源码目录结构

| 路径 | 职责 |
| --- | --- |
| `Plugin/` | BepInEx 入口（`DIYChefPlugin`）、`PluginVersion` 唯一版本常量与补丁注册顺序 |
| `Infrastructure/` | 统一 12 语种多语言词条表与系统字体候选（`I18n`、`TextKey`，保留 UTF-8 BOM） |
| `Customisation/` | `prefer.txt` 解析与 5 秒热刷新、厨师/帽子元数据登记、默认厨师与联机替代解析、每玩家帽子配置与事务、选人取消快照、原版选择与表情轮盘补丁 |
| `Networking/` | Steam 房间外观快照、外观包传输、旧消息 `67` 和 `68` 的隔离处理、联机同步入口、`BitStreamReader` 预读扩展、用户列表变更与断线压缩补丁 |
| `Loading/` | 按需加载调度（`ChefLoading`，约 3 ms 主线程预算与关卡内同步入口）、`ResourceCache` 生命周期与 LRU 回收、`ResourceUse` 渲染器实例引用计数与材质隔离 |
| `AssetPipeline/Import/` | 后台工作线程资源导入（`ImportWorker`）、Wavefront OBJ 纯托管解析（`ObjImporter`）、外观包编码、校验和本地贴图转换 |
| `AssetPipeline/Cache/` | `DHCF` 统一磁盘缓存容器（`AssetDiskCache`）、`.mesh` 读写与批量解码、`.texture` Schema 1/2 读写、后台低优先级 LZ4HC 压缩与独立头像写队列 |
| `AssetPipeline/Native/` | Windows CryptoAPI SHA-256 批处理与托管回退（`AssetHash`）、原生 x86 LZ4 绑定（`Lz4Codec`）、WebP、Zstd 与 DXT 编解码接口（`AppearanceCodec`）、原生堆分块像素缓冲（`NativePixelBuffer`） |
| `AssetPipeline/Models/` | 厨师与帽子资源对象、20 组骨骼绑定矩阵、双骨骼/单骨骼蒙皮权重与网格绑定、渲染与材质替换补丁 |
| `ChefGrid/` | 厨师网格主控（`ChefGridMenu`）与花名册构建（`ChefGridRoster`，含未解锁厨师占位） |
| `ChefGrid/Input/` | 独立输入沿与长按重复（`ChefGridControls`）、加入/退出屏蔽保护（`ChefGridEngagementGuard`）、并行确认集合（`ChefGridReadySet`）、多设备图标提示 |
| `ChefGrid/Layout/` | 横排面板几何（`ChefGridPanelLayout`）、程序化矢量图形原语（`ChefGridGraphic`）、网格导航（`ChefGridNavigation`）与主题色板/字体（`ChefGridTheme`）；*注：`ChefGridLayout`、`ChefGridScrollBar` 与 `ChefGridDoubleClick` 为已退役的 10×5 布局遗留代码，生产路径不再调用* |
| `ChefGrid/Lobby/` | 街机大厅本地玩家名字栏入口（`ChefGridPlayerMenu`）、大厅网格会话与焦点恢复、世界地图暂停菜单接管与暂停键保护、`FrontendRootMenu.Update` 恢复补丁 |
| `ChefGrid/Portraits/` | 离屏影棚（`ChefGridPreviewScene`）、512×512 实时动画预览与 Alpha 通道修复、固定朝向修正、256×256 静态缩略图构图/姿势/透明还原与二进制缓存迁移 |
| `Compatibility/` | 可选 `ModelTest` 粒子兼容桥接（无编译期程序集引用） |
| `Diagnostics/` | Windows `GetProcessMemoryInfo` 进程内存采样（`ProcessMemory`）、前端取消链只读观测器（`FrontendCancelTrace`） |
| `assets/` | 手动安装示意图和官方厨师名称对照表 |
| `tests/` | 独立托管/Mono 回归测试项目与运行脚本（见 [tests/README.md](../tests/README.md)） |
| `tools/` | LZ4 拉取脚本、离线纹理缓存压缩工具及 `tools/research/` 下的 x86 Mono 性能探针 |
| `docs/` | [文档导航与手动安装](README.md)、双语制作指南、开发文档与[发布说明](releases/) |

> `Customisation/SelectionPatches.cs`、`AssetPipeline/Models/RenderingPatches.cs`、`Networking/UserSyncPatches.cs` 等文件通过 `partial class Patch` 拆分，保留原始命名空间（`OC2DIYChef`）、公开类型名与 Harmony 补丁目标身份。

## 回归测试与离线工具

- **独立回归测试**：完整项目清单、SDK 要求与运行命令见 [tests/README.md](../tests/README.md)（头像缓存迁移细节另见 [tests/PortraitCache/README.md](../tests/PortraitCache/README.md)）。
- **离线纹理缓存批量压缩**：
  ```powershell
  ./tools/Compress-TextureCache.ps1
  ```
  在游戏关闭后于 x86 Mono 中提前将已存在的 Schema 1 `*.texture` 转为 LZ4HC。**注意**：该离线脚本目前仅扫描缓存根目录顶层的 `*.texture`，不会递归处理 `portraits/` 子目录（游戏内启动扫描则会递归覆盖 `portraits/`）。
- **离线格式与性能探针**：
  - 网格格式探针：[tools/research/cache-formats/README.md](../tools/research/cache-formats/README.md)
  - 头像缓存探针：[tools/research/portrait-cache-formats/README.md](../tools/research/portrait-cache-formats/README.md)
  - 缓存与纹理压缩探针：`tools/research/chef-cache-probe/Run-Probe.ps1`、`tools/research/texture-compression/Run-Probe.ps1`
- [外观压缩与画质实验](../tools/research/appearance-quality/README.md)收录原始离线对照数据，另有 [DXT 编码器比较](../tools/research/appearance-quality/dxt/README.md)和[缩小层与 Unity 渲染验证](../tools/research/appearance-quality/dxt/mip-validation.md)。
- [Steam 通信探针](../tools/research/steam-probe/README.md)为独立测试插件。实机验证范围见[日志与回归清单](diagnostics.md)。

## 外部插件互操作契约

- **ModelTest（可选）**：[Compatibility/ModelTestCompatibility.cs](../Compatibility/ModelTestCompatibility.cs) 不引用 `OC2ModelTest` 程序集，仅在 `Start()` 扫描 `Chainloader.PluginInfos` 中键名包含 `modeltest`（忽略大小写）的插件，通过反射核验 `bool resourcesLoaded`、`particleReplacer` 实例字段以及无参 `void Execute()` 方法；接口不匹配或调用异常时仅告警一次并静默停用。
- **HostUtilities（零依赖）**：街机大厅的“切换厨师”菜单项由 [ChefGrid/Lobby/ChefGridPlayerMenu.cs](../ChefGrid/Lobby/ChefGridPlayerMenu.cs) 完全独立实现，不检测、不反射、不注册也不调用 HostUtilities。

## 第三方署名

内置的官方 LZ4 1.9.4 Windows x86 动态库下载源、SHA-256 校验和与 BSD 许可证归属详见 [THIRD_PARTY_NOTICES.md](../THIRD_PARTY_NOTICES.md) 与 [third_party/lz4/LICENSE](../third_party/lz4/LICENSE)。更新 LZ4 版本时须同步更新 `tools/Fetch-Lz4.ps1`、`AssetPipeline/Native/Lz4Codec.cs` 与 `THIRD_PARTY_NOTICES.md`。
