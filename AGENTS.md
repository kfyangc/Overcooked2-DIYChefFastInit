# AGENTS.md

面向 *Overcooked! 2*（Windows Steam x86）的 BepInEx 5 插件（`.NET Framework 3.5` / `C# 7.3`），基于 [Overcooked2-DIYChef](https://github.com/gua248/Overcooked2-DIYChef) 提供厨师/帽子按需加载、持久化 LZ4HC 磁盘缓存、多人并行厨师网格、实时预览与每玩家帽子联机同步。

## 文档路由（按需查阅）

先判断当前任务涉及的分支，再读取对应文档，避免凭记忆猜测不变量：

- **构建、源码目录、离线工具或外部插件兼容契约** → [docs/development.md](docs/development.md)
- **修改任意子系统行为**（配置登记与 `prefer.txt` 热刷新、默认厨师与联机替代、按需加载与材质隔离、`DHCF` 磁盘缓存与 LZ4HC 压缩、厨师网格与实时预览/静态小图、输入保护与街机/地图入口、每玩家帽子与 `67`/`68` 联机协议、`ModelTest` 兼容） → [docs/architecture.md](docs/architecture.md)
- **排查加载耗时/卡顿/32 位内存/取消链日志，或整理实机回归项** → [docs/diagnostics.md](docs/diagnostics.md)
- **回归测试项目与 x86 Mono 测试脚本入口及覆盖边界** → [tests/README.md](tests/README.md)
- **DIY 厨师与帽子资源格式规范（模型/贴图/材质/`INFO`）** → [docs/authoring_CN.md](docs/authoring_CN.md)
- **历史 2.5.0 全仓代码审查基线与已知待改进项** → [docs/CODE_REVIEW.md](docs/CODE_REVIEW.md)

## 快速命令

```powershell
# 首次构建前拉取并校验固定版本 x86 LZ4 库（缓存于被忽略的 lib/）
./tools/Fetch-Lz4.ps1
# 使用 Visual Studio 2022 C++ 和 CMake 构建 x86 外观编解码器
./tools/Build-ChefCodec.ps1

# 构建插件（输出 bin/Release/DIYChefFastInit.dll）
dotnet build -c Release "-p:GameDir=<Overcooked! 2 安装目录>"

# 运行纯托管回归示例（不启动游戏、不改写游戏目录；完整清单见 tests/README.md）
dotnet run --project tests/ChefGridRegression.csproj -c Release
powershell -NoProfile -ExecutionPolicy Bypass -File tests/Run-PlayerHatRegression.ps1
```

## 全局硬约束

1. **版本号唯一来源**：只在 [Plugin/Version.cs](Plugin/Version.cs) 修改 `PluginVersion.Value`（`[BepInPlugin]`、`Properties/AssemblyInfo.cs` 与 `OC2DIYChef.csproj` 自动同步）；文档中不硬编码版本号。
2. **插件与联机身份兼容**：保持 GUID `dev.gua.overcooked.diychef`、命名空间 `OC2DIYChef` 与 `partial class Patch` 类型身份不变。旧消息 `67` 和 `68` 只读类型并交由原版按长度跳过。更改联机协议时同步核对版本兼容说明与双端测试。
3. **材质与网格所有权**：运行期实例材质必须通过 `Renderer.materials` 获取并排除 `ResourceCache.OwnsMaterial()`（不使用 `sharedMaterials` 或 `"(Instance)"` 名称猜测）；预制体绑定网格保持 `mesh.isReadable == true`（不在克隆前调用 `UploadMeshData(true)`）；`bindposes` 与 `boneWeights`（降序）须在 `mesh.triangles` 之前设置。
4. **外部插件零耦合**：街机大厅入口（`ChefGridPlayerMenu`）保持零 `HostUtilities` 依赖且不修改原版 `m_menuOptions`；`ModelTestCompatibility` 保持零程序集引用并在反射/调用异常时静默降级。
5. **内嵌资源与第三方署名**：更新 LZ4 版本时同步修改 `tools/Fetch-Lz4.ps1`、`AssetPipeline/Native/Lz4Codec.cs` 与 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)；升级原生编解码器 `ChefCodec-x86.dll` 后须同步重跑 `tools/Build-ChefCodec.ps1` 并保留对应第三方许可证嵌入项。
6. **多语言与编码规范**：所有玩家可见文案统一收敛至 [Infrastructure/I18n.cs](Infrastructure/I18n.cs)（`TextKey` + `I18n.Get/Format`，覆盖全部 12 种游戏语言，禁止在业务代码中硬编码或做 `if (chinese)` 分支）；含非 ASCII 字符的 `.cs` 文件必须保留 UTF-8 BOM；不修改游戏本体 DLL。
7. **诚实汇报验证边界**：构建通过或离线测试通过（亦不可用原始断言总数衡量覆盖率）均不等于 Unity 渲染、原生 UI、真实手柄或双人 Steam 联机已验证；汇报时明确区分已测路径与待实机验证项。

## 游戏自带 Mono / Unity 2017 坑点

以下问题在现代 .NET 或编译期通常不报错，但在游戏内 x86 Mono（CLR 2.0）/ Unity 2017.4 运行期会直接崩溃、失效或产生严重性能退化：

- **`net35` / `C# 7.3` 限制**：项目配置 `FrameworkPathOverride=$(ManagedDir)` 与 `DisableImplicitFrameworkReferences=true`，生产代码禁止使用 C# 8+ 语法（如 `using var`、范围运算符、可空引用注解、`switch` 表达式）。
- **旧 32 位 Mono 托管堆与 LOH 压力**：大贴图缓存读写必须经 `NativePixelBuffer`（`Marshal.AllocHGlobal` + 64 KiB 分块）配合 `Texture2D.LoadRawTextureData(IntPtr, int)` 并在上载/取消/异常后立即释放，避免 22 MiB 托管数组压垮旧 Mono GC；网格解码采用 `unsafe` 固定指针 + `Buffer.BlockCopy` 避开 `BinaryReader` 逐标量开销。
- **`Process.PrivateMemorySize64` 返回 `0`**：游戏 Mono 下托管进程内存属性失效，统一使用 [Diagnostics/ProcessMemory.cs](Diagnostics/ProcessMemory.cs)（`psapi.dll!GetProcessMemoryInfo`）。
- **托管 `SHA256Managed` 性能极差**：大文件与载荷校验走 [AssetPipeline/Native/AssetHash.cs](AssetPipeline/Native/AssetHash.cs)（Windows CryptoAPI + 线程局部批处理上下文复用，带托管回退）；短路径缓存名改用托管哈希避免重复初始化加密上下文。
- **32 位 x86 x87 浮点扩展精度**：网格布局与鼠标命中必须共享预计算好的浮点边界数组，防止 x87 寄存器精度差异导致边缘判定不一致。
- **Unity 2017.4 网格与 UI 特性**：
  - 超过 65,535 个展开顶点必须设置 `mesh.indexFormat = IndexFormat.UInt32`。
  - 原版 UI 厨师 Shader 只写 RGB 不写 Alpha：实时预览通过 `ChefGridAlphaMask` `CommandBuffer` 补写 Alpha，静态小图通过黑+白双底渲染反算透明通道。
  - 厨师网格画布必须是根级 `ScreenSpaceOverlay`（嵌套画布会继承父菜单缩放并破坏 `CanvasScaler`）。
- **原生生命周期、补丁与原生库**：
  - 关闭主菜单厨师界面后原版 `FrontendRootMenu.Update` 可能停调，由 `ChefGridFrontendUpdate` 在 `LateUpdate` 补偿调用。
  - `ChefMeshReplacer.ReplaceModel` transpiler 按方法与前置 `Ldstr "Body"` 匹配，不依赖固定 IL 下标。
  - `Lz4Codec` 加载原生 DLL 后在进程生命周期内保持不卸载，防止退出期后台压缩线程收尾崩溃。
