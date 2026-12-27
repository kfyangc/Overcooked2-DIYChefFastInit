# 厨房暖暖离线回归

在仓库根目录用 PowerShell 运行 [Run-Tests.ps1](Run-Tests.ps1)。默认运行只需要 .NET 10 SDK 的项目。加 `-Full` 后，同一组也会运行需要游戏程序集、原生库或资源样本的项目。脚本只启动离线测试进程。

```powershell
./tests/Run-Tests.ps1
./tests/Run-Tests.ps1 -Group ChefGrid,Selection
./tests/Run-Tests.ps1 -Group Networking -Full
./tests/Run-Tests.ps1 -Project ChefLoadingRegression
./tests/Run-Tests.ps1 -Full
```

`-Project` 接受不带扩展名的项目名，直接运行该项目，包括下表标有 † 的项目。测试失败时脚本会停止并报出项目名。同一个工作区同时运行两套包含相同项目的测试可能遇到 MSBuild 文件占用。一次运行多个功能组时，用 `-Group` 传入组名列表即可。

## 按功能查找

### 选人与换帽 · Selection

- [ChefDefaultsRegression](Selection/ChefDefaultsRegression.csproj) 检查厨师登记、重复或省略旧编号、默认与替代厨师、随机抽选和初始派发。
- [ChefPreferenceRegression](Selection/ChefPreferenceRegression.csproj) 检查列表解析、私有标记、文件锁、内容变化与热刷新。
- [ChefMigrationRegression](Selection/ChefMigrationRegression.csproj) 在临时目录检查改名或缺少 DLL 的旧版、多个候选、无厨师的偏好、重名模型和帽子、备份、失败恢复与重复启动。使用对话框替身验证确认、取消和切换来源，DLL 身份由测试数据提供。
- [ChefSelectionRegression](Selection/ChefSelectionRegression.csproj) 检查取消选人、分屏玩家重排、恢复顺序及大厅切换厨师时输入缺失和重新绑定的行为。
- [PlayerHatRegression](Selection/PlayerHatRegression.csproj) 检查独立换帽、确认与回滚、缺少帽子时的回退、模拟 Steam 房间和分享许可。

### 网格与预览 · ChefGrid

- [ChefGridRegression](ChefGrid/ChefGridRegression.csproj) 覆盖三档单人密度与切换后的选中位置、多人并行选人、滚动与鼠标命中、锁定项、确认状态和分享弹窗。用例分别放在 [Panel](ChefGrid/Panel/)、[Input](ChefGrid/Input/) 和 [Portraits](ChefGrid/Portraits/)。
  - [编辑列表用例](ChefGrid/Panel/ChefGridEditorRegression.cs) 覆盖双栏布局与末页命中、未启用厨师的头像和帽子来源、悬停切换与等待帧、拖动跨页与取消、排序与启停后的选中项、缩略图复用和默认列表。模型实际渲染仍需在游戏中核对。
- [ChefGridLoadingRegression](ChefGrid/ChefGridLoadingRegression.csproj) 检查加载图标、动画与图标缺失时的绘制。
- [ChefGridPreviewRegression](ChefGrid/ChefGridPreviewRegression.csproj) 检查预览场景、头部朝向与透明通道设置。

### 大厅与地图 · Lobby

- [ChefGridLobbyRegression](Lobby/ChefGridLobbyRegression.csproj) 检查大厅入口、玩家绑定、世界地图和暂停菜单。
- [ChefGridPlayerMenuRegression](Lobby/ChefGridPlayerMenuRegression.csproj) 检查名字栏按钮、导航、焦点和主菜单更新恢复。

### 联机与外观 · Networking

- [AppearanceRegression](Networking/AppearanceRegression.csproj) 检查资源指纹、索引、快照、传输、断线重连和缓存淘汰。
- [LegacyMessageCompatRegression](Networking/LegacyMessageCompatRegression.csproj) 检查跳过旧消息 67、68 时只读取类型，并保留同批次后续消息。
- [LiveChefAppearanceRegression](Networking/LiveChefAppearanceRegression.csproj) 检查关卡内远端外观挂载、延后与撤销。
- [AppearanceMonoRegression](Networking/AppearanceMonoRegression.csproj) † 在 x86 Mono 下依次运行单贴图和整包测试，覆盖 WebP、DXT 缩小层、RGBA32 回退、模型量化、取消、损坏重建和模拟第三人转发。

### 加载与资源 · Assets

- [ChefLoadingRegression](Assets/ChefLoadingRegression.csproj) 检查本地首次显示、预热复用、跨型号缓存回收、兼容骨骼的网格共享、换人、失败回退和远端异步加载。网格绑定测试使用模拟渲染器。
- [ResourceUseRegression](Assets/ResourceUseRegression.csproj) 检查材质所有权、引用计数及销毁清理。
- [ObjImportRegression](Assets/ObjImportRegression.csproj) † 从 Git 提交 `a7245bbf` 提取原始解析器，逐项比较 OBJ 几何数据，并检查蒙皮权重。
- [DiskCacheRegression](Assets/DiskCacheRegression.csproj) † 和 [DiskCacheMonoRegression](Assets/DiskCacheMonoRegression.csproj) † 分别用 .NET 与 x86 Mono 检查网格和贴图读写、压缩、校验、队列与取消。
- [PortraitCacheRegression](Assets/PortraitCacheRegression.csproj) † 和 [PortraitCacheMonoRegression](Assets/PortraitCacheMonoRegression.csproj) † 检查[头像缓存迁移](Assets/PortraitCache/README.md)、尺寸、像素和错误恢复。

### 本地化与兼容 · Infrastructure

- [I18nRegression](Infrastructure/I18nRegression.csproj) 检查 12 种语言的词条、占位符、字体、配置值和语言切换。
- [ModelTestCompatibilityRegression](Infrastructure/ModelTestCompatibilityRegression.csproj) 检查第三方插件识别、反射调用、延迟加载与异常降级。

## 完整回归的前置条件

- 在 Windows 上按[开发指南](../docs/development.md)准备游戏程序集、LZ4 和 ChefCodec。使用包含 `a7245bbf` 的 Git 历史运行 OBJ 基线对照。
- `-GameDir` 默认读取 `OC2_GAME_DIR`，未设置时使用 `D:/Games/Steam Games/steamapps/common/Overcooked! 2`。资源样本默认取游戏目录下的 `BepInEx/plugins/OC2DIYChef-FastInit/Resources`，可用 `-Resources` 指定包含有效厨师、OBJ 和贴图的目录。
- [Mono.props](Mono.props) 统一设置游戏的 .NET Framework 3.5 引用。脚本用 Windows 自带的 32 位 C# 编译器构建 [Mono 宿主](../tools/research/chef-cache-probe/MonoCacheHost.cs)，由宿主加载游戏的 `mono.dll`。

[Directory.Build.props](Directory.Build.props) 将构建和中间文件按项目名隔离到 `tests/bin/` 和 `tests/obj/`。测试夹具及运行结果位于 `artifacts/` 或系统临时目录。

## 单独预生成网格缓存

以下命令会写入指定的缓存目录，常规回归不会调用它。

```powershell
dotnet run --project tests/Assets/DiskCacheRegression.csproj -c Release -- --warm "<资源目录>" "<缓存目录>"
```

## 验证边界

测试直接编译相关生产文件，使用替身模拟 Unity、游戏界面和 Steam。实机渲染、真实设备输入及多机联机另见[实机回归清单](../docs/diagnostics.md)。
