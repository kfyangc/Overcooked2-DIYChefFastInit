# 全仓库代码审查（2.5.0）

- 审查对象：`HEAD = 5305464`（release: prepare 2.5.0），完整代码树，不是增量 diff。
- 审查日期：2026-12-06。
- 规模：85 个生产 `.cs`（约 9,600 行）、17 个测试工程与 4 个 Mono 运行脚本（测试与工具合计约 8,000 行）、`tools/` 下的研究探针与转换器、`docs/` 下约 1,600 行文档。

## 审查方法与局限

审查沿用 `$code-review` 的两条独立轴线，互不合并、互不重排：

- **规范（Standards）**：代码是否遵守仓库已文档化的约定，以及是否体现 Fowler《重构》第 3 章的代码坏味道。仓库没有 `CODING_STANDARDS.md`、`CONTRIBUTING.md`、`.editorconfig` 或 analyzer 配置，规范来源只有 `AGENTS.md`、`docs/CODE_STRUCTURE.md`、`docs/LOADING.md`、`docs/CACHE_FORMATS.md`、`docs/TEXTURE_CACHE_COMPRESSION.md`、`docs/THIRD_PARTY_NOTICES.md`。
- **规格（Spec）**：仓库没有提供 issue tracker 或起始需求，规格来源改为 `README.md`、`docs/releases/2.4.0.md`、`docs/releases/2.5.0.md` 以及其余文档中描述“现行行为”的句子。文档冲突时按 `README.md` → 2.5.0 → 2.4.0 → 其余文档判定现行行为。

两条轴线都由独立上下文的 sub-agent 按模块审查，返回后由主审逐条对照源码核实。级别定义：

| 级别 | 含义 |
| --- | --- |
| P0 | 崩溃、数据损坏、安全问题 |
| P1 | 功能性错误或与规格直接矛盾 |
| P2 | 设计缺陷、潜在缺陷、明显违背文档约定、部分实现 |
| P3 | 次要问题、文档漂移 |

每条发现都标注核实状态。“已核实”表示主审读过所引行号的源码并确认；“未核实”表示结论依赖原版游戏程序集的内部实现或需要游戏内验证。

本次审查没有构建、没有运行任何回归、没有启动游戏。游戏本体的 `Assembly-CSharp.dll` 不在仓库内，凡涉及原版 API 内部行为的推断都已标注。

## 结论摘要

**总体判断**：两条轴线都没有 P0 / P1。基础层（哈希、LZ4、磁盘容器、资源所有权、输入保护）经得起逐行核对；README 与发布说明里的行为声明绝大多数与代码一致。设计上的不足集中在三处：

1. **失败之后没有出路。** 登记入口、网格关闭、地图入口、插件主循环的 Harmony 后缀都没有异常隔离；`failed`、`ImportFailed`、`FailedModels` 只置位不复位；后台线程启动失败没有回滚；磁盘缓存没有任何回收。后果最严重的几条都属于这一类：一次瞬时故障会让整个 mod、某个厨师或网格菜单在本次进程内永久失效。
2. **同一套协议与身份逻辑多处手抄。** “发布一次选择”6 处、按键 `Claim` 4 处、“按玩家取 DIY 厨师”5 处、本地输入身份 5 种表示、联机收包的身份解析 3 处两两不同。细节已经出现漂移（消息顺序、判空、越界检查）。
3. **测试与文档给出的保证比实际强。** 85 个生产文件里有 31 个不被任何测试编译；约 64 万项断言跑在已退役的布局和死代码上；一个回归依赖从未入库的文件；没有 CI。文档方面 `docs/CHEF_GRID.md` 与 `docs/LOADING.md` 是追加式变更日志，现行行为与历史记录混在一起，已有多处互相矛盾。

**统计**

| 轴线 | 条目 | P2 | P3 | 该轴线内最严重的问题 |
| --- | ---: | ---: | ---: | --- |
| 规范（Standards） | 45 | 18 | 27 | S3.2 登记入口没有逐条目隔离：一个 `INFO` 文件读取失败，整个 mod 本会话失效 |
| 规格（Spec） | 14 | 1 | 13 | SP1 作者 `preview.png` 在生产中不可达，文档仍称其优先 |

另有 10 条代码结构已核实、后果需要游戏内确认的条目，见文末“待游戏内确认”，不计入统计。规范轴线里有 5 个条目（S1.9、S2.10、S3.9、S3.7、S4.7）各自合并了若干次要问题。

**建议的处理顺序**

1. 先补异常隔离与恢复路径（S3.2、S1.3、S1.4、S2.9、S4.1、S4.2、S0.9、S0.10）。改动都小，消除的是“一次瞬时故障永久生效”这类后果最严重的问题。
2. 再收拢协议与身份逻辑（S3.3、S3.4、S3.7、S1.5、S2.2）。这是以后改任何联机功能的前置条件。
3. 给磁盘缓存加回收（S4.3）。
4. 清理测试与仓库：删除死代码及其回归（S1.1、S2.6），入库基线导入器（S0.3），统一测试工程配置（S0.5），补最小 CI（S0.4）。
5. 最后整理文档：把 `docs/CHEF_GRID.md`、`docs/LOADING.md` 的现行行为与历史记录分开，修正 SP.3 列出的漂移。

**需要作者决定的两件事**

- `LOBBYSWITCHCHEF=TRUE` 在网格开启时是否应该生效（S3.1 / SP11）。提交 31ae563 特意恢复了它，但 `README.md` 与 `docs/CHEF_GRID.md` 都说它已停用。
- 作者 `preview.png` 是恢复支持，还是从文档里删掉（S2.1 / SP1）。

## Standards（规范轴线）

### S0. 横切面：构建、测试与仓库卫生

#### S0.1 [P2] 约三分之一的生产文件不被任何测试工程编译，核心状态机与联机收包逻辑完全没有离线回归
- 位置：`tests/*.csproj` 的 `Compile Include` 列表。
- 证据：逐个核对 17 个测试工程后，以下 31 个生产文件（约 36%）没有被任何一个工程编译：
  - `ChefGrid/ChefGridMenu.cs`、`ChefGrid/Layout/ChefGridTheme.cs`、`ChefGrid/Lobby/ChefGridLobby.cs`、`ChefGrid/Portraits/ChefGridLivePreview.cs`、`ChefGridPortraits.cs`、`ChefGridSnapshot.cs`
  - `Loading/ChefLoading.cs`、`Loading/ResourceCache.cs`
  - `AssetPipeline/Models/` 下除 `SkinWeights.cs` 外的 6 个文件（`RenderingPatches.cs`、`HatData.cs`、`DIYChefAvatarData.cs`、`MeshBinding.cs`、`BindPoses.cs`、`ChefMeshReplacerExtension.cs`）
  - `Customisation/` 下 `DIYChefCustomisation.cs`、`ChefPreferences.cs`、`SelectionPatches.cs`、`ClientEmoteWheelExtension.cs`、`FrontendChefCustomisationExtension.cs`、`UIPlayerMenuBehaviourExtension.cs`
  - `Networking/` 下除 `PlayerHatMessage.cs`、`PlayerHatNetwork.cs` 外的 6 个文件
  - `Diagnostics/` 两个文件、`Plugin/` 两个文件、`Properties/AssemblyInfo.cs`
- 问题：其中包含风险最高的逻辑——网格菜单的玩家状态机与退出分派、`Prepare` 的失败与取消回滚、`Trim` 的保护条件、全部 67 号报文处理与 `userDIYChefID` 的下标搬移、`LoadAllDIYChef` 的 ID 冲突登记、材质所有权补丁。大厅与世界地图回归使用的是替身 `ChefGridMenu`（`tests/ChefGridLobby/NativeStubs.cs:281-309`），替身自己重写了一份退出分派（只有 `Commit` 两个分支），与生产 `ChefGridMenu.FinishExit`（`ChefGrid/ChefGridMenu.cs:422-438`，另有 `hatEdits.Commit()`、弹窗等待、镜头过渡等待和 `owner.Hide()` 分支）并不一致，所以这些回归验证的是替身的行为。
- 依据：`docs/CACHE_FORMATS.md:69`、`docs/CHEF_GRID.md:11` 用“669,851 项”“773,894 项”作为回归证据，容易让人高估覆盖范围。
- 建议：把 `ChefGridMenu` 中不依赖 Unity 的部分（身份、确认状态、退出请求）抽成纯逻辑类并直接编译进测试；大厅与地图回归改用真实退出分派；为 `ChefLoading` / `ResourceCache` 补带 Unity 替身的回归，至少覆盖回滚、失败分类和 `Trim` 保护。
- 核实：已核实。

#### S0.2 [P2] 回归断言数量与实际覆盖不符：约六成断言运行在已退役的 10×5 布局和死代码上
- 位置：`tests/ChefGrid/ChefGridRegression.cs:60-91`。
- 证据：`ChefGridNavigation.Move(index, count, 10, delta[0], delta[1])`（64、79 行）、`new ChefGridLayout().Cell(...)`（86-87 行）、`ChefGridNavigation.Follow(...)`（72-80 行）。
- 问题：这两个嵌套循环按循环次数推算约 64 万项断言（文档称 77 万余项），是全部断言的绝大多数。它们使用的列数固定为 10、可见行数为 5，而生产布局 `ChefGridPanelLayout` 的列数是 15 / 7 / 4 / 3、可见行数是 4（`ChefGrid/Layout/ChefGridPanelLayout.cs:31,41`）。循环里调用的 `ChefGridNavigation.Follow`、`ChefGridLayout` 在生产中没有调用方（见 S1.1）。`ChefGridNavigation.Move` 是生产唯一还在用的成员，却只以 `columns = 10` 被测。
- 依据：`docs/CHEF_GRID.md:11` 把断言数当作“回归覆盖”的证明。
- 建议：删除死代码及其回归后重新统计；`Move` 的回归改用实际列数；对外只报告“覆盖了哪些行为”，不报告断言条数。
- 核实：已核实（断言数为按循环次数推算，未实际运行）。

#### S0.3 [P2] 文档中的解析回归依赖一个从未入库的文件
- 位置：`tests/ObjImportRegression.csproj`（`Compile Include="obj/BaselineObjImporter.cs"`）、`.gitignore:4`（`obj/`）。
- 证据：`git ls-files | grep -i baseline` 无输出；本机 `tests/obj/BaselineObjImporter.cs` 存在（10,871 字节）但被 `obj/` 规则忽略。
- 问题：`tests/Run-ParserRegression.ps1` 与 `docs/LOADING.md:139-147` 描述的“与原始导入器逐项一致”的回归，在任何新克隆上都因缺少基线导入器而无法构建。这份基线是对比正确性的唯一参照，却只存在于一台机器上。
- 依据：潜在的 Duplicated Code 与不可复现的验证。
- 建议：把基线导入器改名为 `BaselineObjImporter.cs` 放到 `tests/ObjImport/` 并入库，同时注明它来自原版 mod 的哪个提交。
- 核实：已核实。

#### S0.4 [P2] 没有任何持续集成
- 位置：仓库根目录（无 `.github/`、`.gitlab-ci.yml` 等）。
- 问题：17 个测试工程与 4 个 Mono 运行脚本只能手动逐个执行，`OC2DIYChef.sln` 也不包含任何测试工程。文档里反复出现的“Release 构建零警告零错误”“N 项断言通过”都无法由第三方复现，回归是否通过完全取决于最近一次本机运行。
- 建议：加一条最小流水线：`dotnet build -c Release` 加上全部 `dotnet run --project tests/*.csproj`。需要游戏程序集的工程可以用条件跳过，但至少纯逻辑回归应当每次提交都跑。
- 核实：已核实。

#### S0.5 [P3] 17 个测试工程各自手写配置，目标框架与语言版本不一致
- 位置：`tests/*.csproj`、`tests/Directory.Build.props`（只设了中间输出路径）。
- 证据：`ChefGridLoadingRegression`、`ChefGridPreviewRegression`、`ChefPreferenceRegression`、`PlayerHatRegression`、`PortraitCacheRegression` 目标为 `net11.0`，9 个为 `net10.0`，3 个为 `net35`（在游戏自带 x86 Mono 下运行）；只有 10 个工程设置 `<LangVersion>7.3</LangVersion>`。
- 问题：`docs/CHEF_GRID.md:297` 写“仓库测试项目沿用 net10.0”。更重要的是，`ChefGridRegression`、`ChefDefaultsRegression`、`ChefSelectionRegression`、`DiskCacheRegression`、`ModelTestCompatibilityRegression`、`ObjImportRegression`、`ResourceUseRegression` 这 7 个工程编译了生产文件却不限制语言版本，测试可能用 C# 12–14 的语法通过，而生产工程（`OC2DIYChef.csproj:4`，7.3）无法编译，或者反过来掩盖生产代码的问题。
- 依据：坏味道 Duplicated Code（17 份近乎相同的 csproj）。
- 建议：把 `LangVersion`、`NoWarn`、公共 `Compile Include` 放进 `tests/Directory.Build.props`；目标框架统一，确有理由保留两个时在文档里写明。
- 核实：已核实。

#### S0.6 [P3] 原版类型替身按测试工程各抄一份
- 位置：`tests/ChefGridLoading/NativeStubs.cs`（77 行）、`tests/PlayerHats/NativeStubs.cs`（174 行）、`tests/ChefGridPreview/NativeStubs.cs`（261 行）、`tests/ChefGridLobby/NativeStubs.cs`（342 行）、`tests/ChefGridPlayerMenu/NativeStubs.cs`（466 行），另有 `tests/PortraitCache/TextureStubs.cs`（108 行）。
- 问题：BepInEx `ConfigFile`、Unity `GameObject` / `Component`、Harmony `AccessTools` 等替身有五份独立实现，约 1,300 行。同一个类型在不同工程里的替身形状可以不一样：`ChefGridLobby` 在 `tests/ChefGridLobby/NativeStubs.cs:265` 是实例类，在 `tests/ChefGridPlayerMenu/NativeStubs.cs:436-439` 是带可写 `Blocking` 字段的静态类，而生产里 `Blocking` 是只读静态属性（`ChefGrid/Lobby/ChefGridLobby.cs:28`）。`ChefGridMenu`、`DIYChefCustomisation`、`ChefLoading` 同样在多个工程里各有定义，修一处不会带到另一处。
- 依据：坏味道 Duplicated Code。
- 建议：抽一个共享的替身项目或共享源目录，各测试工程链接同一份；只有该工程确实需要不同行为的类型才本地覆盖。
- 核实：已核实（行数与文件数）。

#### S0.7 [P3] 测试是手写断言的控制台程序
- 位置：全部 `tests/*.csproj`（`OutputType=Exe`）。
- 问题：没有统一入口、没有逐项隔离；`DiskCacheRegression.Main` 把上百项断言串成一个顺序过程，靠手工保存和恢复进程级静态量，任一处失败后面的检查都不再运行；多处断言依赖 5–10 秒墙钟等待和 `!enteredPortrait.WaitOne(100)` 这类否定式时序断言，在游戏 x86 Mono 上有偶发失败风险。
- 建议：至少按主题拆成独立检查并各自 `try/finally` 恢复全局量；时序断言改为事件驱动。
- 核实：部分核实（控制台程序与串行 `Main` 已核实；时序断言来自 sub-agent 报告，未逐条复核）。

#### S0.8 [P3] 仓库卫生
- 位置：`Resources_ayce1.zip`（24,550,916 字节，已入库）、`.gitignore`、`AGENTS.md`。
- 问题：
  - 24.5 MB 的资源压缩包进了 git 历史，而 `README.md:93` 把资源指向百度网盘，仓库里没有任何文档引用这个压缩包。
  - `.gitignore` 里的 `todo*`、`BODY/`、`*.pdf` 含义不明，没有注释。
  - `AGENTS.md` 记录“GitHub 发版 token 位于项目根目录的 `.env`”。已确认 `.env` 从未入库（`git log --all -- .env` 为空）且被 `.gitignore:10` 忽略，风险受控；但把令牌位置写进入库文档，一旦有人清理忽略规则就会误提交。
- 建议：压缩包移到发布附件或网盘并从历史移除；给 `.gitignore` 补注释；令牌改用 `gh auth login` 或环境变量，`AGENTS.md` 只写“令牌通过环境变量 `GH_TOKEN` 提供”。
- 核实：已核实。

#### S0.9 [P3] Harmony 补丁分散，同一原版方法被多个类挂载，注册过程没有失败处理
- 位置：`Plugin/DIYChefPlugin.cs:21-33`；补丁分布在 10 个类中。
- 证据：`FrontendChefMenu.Hide` 被 `ChefGridPatches`（`ChefGrid/ChefGridMenu.cs:786`）、`Patch.ReleaseChefSelectionOnHide`（`Customisation/SelectionPatches.cs:83`）、`FrontendCancelTrace.ChefHiding` / `ChefHidden`（`Diagnostics/FrontendCancelTrace.cs:179-183`）共 4 个补丁挂载；`FrontendRootMenu.Update` 3 个；`FrontendChefMenu.Show`、`ClientEmoteWheel.Update`、`ChefMeshReplacer.SetChefData`、`ChefCustomiser.RevertAvatars`、`ServerUserSystem.ResetUsersToOfflineState`、`UIPlayerRootMenu.OnUsersChanged`、`FrontendRootMenu.OnDestroy` 各 2 个。
- 问题：`Awake()` 连续执行 12 次 `PatchAll` / `Patch`，没有任何 `try/catch`。游戏更新导致其中任何一个补丁目标找不到时，Harmony 抛出的异常会让后面的补丁全部不注册，插件停在半修补状态，而且没有任何日志说明停在哪一步。“打开厨师菜单时发生什么”这类横切关注点分散在 3 个目录里，改动时容易遗漏。
- 依据：坏味道 Shotgun Surgery。
- 建议：按补丁目标而不是按功能分组；每次 `PatchAll` 单独 `try/catch` 并记录失败的具体类型；补丁清单集中在一个入口里可读地列出。
- 核实：已核实。

#### S0.10 [P3] 插件主循环没有故障隔离
- 位置：`Plugin/DIYChefPlugin.cs:41-56`。
- 证据：`Update()` 依次调用 `DIYChefCustomisation.UpdatePreferences()`、`ChefLoading.Update()`、`PlayerHats.Update()`；`LateUpdate()` 依次调用六个入口；都没有 `try/catch`。`PlayerHats.Update()`（`Customisation/PlayerHats.cs:209-243`）第 218 行 `replacer.GetChefData().Character.HeadName` 没有判断 `Character` 为空，循环也没有异常保护。
- 问题：`LateUpdate` 里任何一个入口抛异常，其后的入口当帧都不执行（例如 `ChefGridLobby.UpdateFrame()` 抛异常会让 `RenderPreviews()` 不再绘制）。`PlayerHats.Update()` 中某个 owner 抛异常会中断其后的所有 owner，并且每帧重复。`Log` / `Warn` 依赖 `pluginInstance`，插件对象销毁后错误路径自己会再抛 `NullReferenceException`，掩盖原始异常。
- 建议：主循环每个入口各自 `try/catch` 并限流记录；`PlayerHats.Update()` 对每个 owner 单独保护并补 `Character` 判空。
- 核实：已核实。

### S1. ChefGrid 核心 / 输入 / 布局

#### S1.1 [P2] 上一代布局、滚动条与双击确认是无生产调用的死代码，却仍编进发布 DLL 并被回归覆盖
- 位置：`ChefGrid/Layout/ChefGridLayout.cs:11-54`、`ChefGrid/Layout/ChefGridScrollBar.cs:6-46`、`ChefGrid/Input/ChefGridDoubleClick.cs:3-26`、`ChefGrid/Layout/ChefGridNavigation.cs:19-45`。
- 证据：全仓搜索这些符号，生产侧只有 `ChefGrid/ChefGridMenu.cs:161,225`（`PlayerKey`）和 `:279`（`Move`）。`ChefGridLayout` 只被 `ChefGridNavigation` 和 `ChefGridScrollBar` 引用，`ShiftRows` 没有任何生产调用方。
- 问题：现役实现是 `ChefGridPanelLayout`（`Follow` / `LastFirstRow` / `ThumbTop` / `BeginScroll` / `DragScroll`）加 `ChefGridMenu.cs:283-284` 内联的 PgUp / PgDn。两套滚动跟随算法并存（5 行固定 10 列与 4 行可变列），死类里的常量（8 px 轨道、12 px 命中区）与现役值（6 px、`[-3,+11)`）不一致。`OC2DIYChef.csproj` 用 `ChefGrid/**/*.cs` 通配，所以它们仍在发布物里。生产引用在提交 fc76be3（2026-11-14）被移除时没有删除旧类。
- 依据：坏味道 Duplicated Code、Speculative Generality。
- 建议：删除三个死类、`ChefGridNavigation` 的四个无用成员及对应回归；若要保留可离线测试的滚动数学，把现役算法下沉到一处让测试只覆盖它。
- 核实：已核实。

#### S1.2 [P2] `ChefGridMenu.cs` 因多种互不相关的原因被修改
- 位置：`ChefGrid/ChefGridMenu.cs:13-763`（810 行的 `MonoBehaviour`）。
- 证据：同一个类里——输入采样与键盘回退规则（`PollControls`，324-352；PgUp / PgDn，281-285）、鼠标命中与拖动（`Mouse`，440-488）、uGUI 控件工厂（490-727）、每帧文本刷新（`Refresh`，586-634）、玩家身份与确认状态机（`SyncPlayers`，152-237）、偏好热刷新（`RefreshPreferences`，298-322）、帽子文案（649-660）、三种宿主菜单的退出分派（`FinishExit`，422-438，用 `owner is FrontendChefMenu` / `as ChefGridLobbyMenu` / `is InGameCustomisation` 区分）。
- 问题：该文件 30 次提交的标题横跨美术、预览、帽子、偏好热刷新、原版更新恢复、大厅入口。`docs/CODE_STRUCTURE.md:15-17` 把“输入规则”划给 `ChefGrid/Input/`、“网格几何、导航、滚动条”划给 `ChefGrid/Layout/`，但滚动条的绘制常量在 `ChefGridMenu.cs:576-578,625-627`，身份键 `PlayerKey` 却在“导航”类里。这也是 S0.1 中“核心文件无法离线测试”的直接原因：状态机与 Unity 对象绑在同一个类里。
- 依据：坏味道 Divergent Change。
- 建议：拆出不依赖 Unity 的会话状态机（身份、确认、退出请求）；输入采样并入 `Input/`；用宿主适配接口（`Commit` / `Cancel` / `CanExit`）替代对 `owner` 的类型分派。
- 核实：已核实。

#### S1.3 [P2] `CloseGrid()` 没有失败隔离，最可能抛异常的步骤排在所有状态复位之前
- 位置：`ChefGrid/ChefGridMenu.cs:737-754`；`Customisation/PlayerHatTransaction.cs:19-28`；`Customisation/PlayerHats.cs:64-71`。
- 证据：`CloseGrid()` 第一步就是 `hatEdits.Dispose()`，未提交时它会调用 `PlayerHats.Set`——写 BepInEx 配置并发送帽子网络消息；之后才依次 `open = false`、`ChefGridEngagementGuard.Close()`、销毁预览与画布。各步之间没有 `try/finally`。
- 问题：一旦 `PlayerHats.Set` 抛异常：`open` 仍为 `true`；屏蔽令牌不释放，手动加入 / 退出的保护要等到下一次开关网格或插件卸载才解除；预览和顶层覆盖画布不销毁。`CloseGrid()` 有 7 条调用路径（`Show` / `Tick` 的 catch、`OnDisable` / `OnDestroy`、`FrontendChefMenu.Hide` 后缀、大厅与地图关闭、插件 `OnDestroy`），其中 `OnDisable` 这条没有第二次机会。
- 依据：`docs/CHEF_GRID.md:181`“全部松开后单独释放本令牌……插件卸载时也会释放”隐含“关闭必释放”。潜在缺陷。
- 建议：先做不会抛异常的状态复位（`open = false`、`Active = null`、`Guard.Close`、`DestroyUI`），再逐项尽力释放并各自记录日志。
- 核实：结构与顺序已核实；`PlayerHats.Set` 是否真的会抛异常取决于 BepInEx 配置保存与原版网络实现，未核实。

#### S1.4 [P2] 一次异常会在该宿主对象的生命周期内永久禁用网格，且没有恢复路径
- 位置：`ChefGrid/ChefGridMenu.cs:110,114,245`。
- 证据：`failed` 只在两处 `catch` 里被置为 `true`，全类没有任何地方把它复位；`Show()` 开头 `if (grid.failed) return;` 静默返回。
- 问题：`Tick()` 中任何一次瞬时异常（例如某个 `User` 字段在一帧内为空）都会让组件永久进入失败态。组件挂在宿主菜单的 `gameObject` 上，对主菜单而言就是整个会话。此后用户只会看到原版轮播，除了一条一次性警告日志之外没有任何提示，也没有重试。
- 建议：`failed` 只在一个短时间内生效（例如按打开次数或时间冷却自动复位）；回退到原版菜单时至少记录一条明确的警告。
- 核实：已核实。

#### S1.5 [P2] 本地玩家身份有五种表示，状态按稳定键保存、副作用却全部按易变的列表下标寻址
- 位置：`ChefGrid/Layout/ChefGridNavigation.cs:47-50` 与 `Customisation/ChefSelectionSnapshot.cs:11-14`（两份完全相同的 `long` 打包公式）；`Customisation/PlayerHats.cs:43-45`（字符串键 `machine:slot:split`）；`PlayerHats.cs:48`（配置键 `"Player" + slot + "Split" + split`）；`ChefGrid/ChefGridMenu.cs:21-36`（`Cursor` 同时持有 `Key` 与 `Player` 下标）。
- 证据：`Cursor.Key` 是稳定身份，但所有副作用都用 `ClientUserSystem.m_Users._items[cursor.Player]`：`ChefGridMenu.cs:375,387,471,621,638` 以及 `ChefGridRoster.Select`（`ChefGrid/ChefGridRoster.cs:83-107`）。每帧靠 `SyncPlayers` 重新对齐下标（`:171`），一旦某一帧没对齐就会写到别的玩家。
- 依据：坏味道 Primitive Obsession、Duplicated Code。`PlayerKey` 放在“导航”类里，也与 `docs/CODE_STRUCTURE.md:17` 的职责描述不符。
- 建议：引入单一的 `LocalInputId` 类型（一处生成、一处比较），让快照、帽子事务、光标、大厅选择共用；需要 `User` 对象时由身份反查，不在 `Cursor` 上缓存下标。
- 核实：已核实（下标与键并存、公式重复）。sub-agent 另报告“玩家重排后再换绑设备时预览可能落到同一坐标”，该部分依赖原版用户列表的时序，未核实，见文末“待游戏内确认”。

#### S1.6 [P3] `assets/` 的目录约定与代码相反
- 位置：`docs/CODE_STRUCTURE.md:23`；`OC2DIYChef.csproj`（`<EmbeddedResource Include="assets/UI/grid-background-flat.png" …>`）。
- 问题：文档写“项目根目录的 `assets/` 仍只存文档图片”，实际上 `assets/UI/grid-background-flat.png` 是嵌入插件 DLL 的运行时资源（`docs/CHEF_GRID.md:61` 也是这样描述的）。按约定整理 `assets/` 会让背景图加载失败并落入回退色。
- 依据：`docs/CODE_STRUCTURE.md:23`。
- 建议：运行时资源移到独立目录（例如 `Resources/UI/`），或更新 `CODE_STRUCTURE.md`。
- 核实：已核实。

#### S1.7 [P3] 热路径每帧分配与重复计算，没有脏标记
- 位置：`ChefGrid/ChefGridMenu.cs:163,205-206,361,586-631`；`ChefGrid/Input/ChefGridButtonPrompts.cs:92-96,105,120,156-161`。
- 证据：`TickCore` 每帧调用 `SyncPlayers`、`PreparePortraits`、`Refresh`。`Refresh` 为每个玩家拼接约 8 个新字符串，并无节流地调用 `ChefGridButtonPrompts.Describe`（内含反射 `Invoke`、`GetType().GetField`、`ToLowerInvariant` 与字符串拼接）；同一帧第 629 行的 `Prompts.Refresh` 已经有 0.5 秒节流，`Describe` 没有复用它。`SyncPlayers` 每帧为每个用户分配捕获闭包（163 行）并拼接签名串（206 行）；`PreparePortraits` 每帧 `new List`（361 行）。
- 问题：菜单打开期间在 32 位 x86 Mono 下持续产生 Gen0 垃圾，单次影响小，但完全没有必要。
- 建议：`Refresh` 改为脏标记驱动；`Describe` 走同一个节流缓存；`SyncPlayers` 只在用户列表或输入变化时重算签名。
- 核实：已核实。

#### S1.8 [P3] 绘制与鼠标命中的几何常量各写一遍
- 位置：绘制 `ChefGrid/ChefGridMenu.cs:662-670`（帽子控件 8 / 22 / 28）、`:576-578,625-627`（滚动条 6 / 3）；命中 `ChefGrid/Layout/ChefGridPanelLayout.cs:81-90`（`HatAction`）、`:67-73`（`BeginScroll`）。
- 问题：确认 / 返回按钮共用 `ChefGridActionRect`，格子共用 `Cell()` / `HitTest()`，但帽子控件和滚动条的常量在绘制与命中里各写一遍，改任何一处都会让点击区与画面错位。`docs/CHEF_GRID.md:21,73` 声称“绘制与帽子点击、与鼠标命中共用几何”，对这两处不完全成立。
- 依据：坏味道 Duplicated Code、Data Clumps（`Rect` / `Box` / `Label` 仍接收松散的 `x,y,w,h`）。
- 建议：让 `ChefGridPanelLayout` 直接给出帽子三个按钮和滚动条轨道、滑块的矩形，绘制与命中都从这些矩形取值。
- 核实：已核实。

#### S1.9 [P3] 次要问题
- `ChefGrid/ChefGridMenu.cs:178-185`：`ids` 数组里的 `UIUp` / `UIDown` / `UISelect` / `UICancel` 取出后在 184、185、190、191 行立刻被覆盖，是无效赋值。
- `ChefGrid/ChefGridMenu.cs:342-343`：每个光标每帧都计算 `cancel` 边沿（含 `Input.GetKey`），但 `Cursor.Events.Cancel` 从不被消费，只有 P1 的 `back.Cancel` 被用到。
- `ChefGrid/ChefGridMenu.cs:649-660`：`HatLabel` 把内置帽子名再写一遍，与 `Customisation/PlayerHats.cs:98,109` 重复。
- `ChefGrid/ChefGridMenu.cs:492`：每次 `BuildUI()` 都调用 `ChefGridLoadingIndicator.FindArtwork()`，即一次 `Resources.FindObjectsOfTypeAll<Sprite>()` 全量扫描（`ChefGrid/Portraits/ChefGridLoadingIndicator.cs:12`）；玩家加入 / 离开导致重建时会重复扫描。

### S2. ChefGrid 大厅入口 / 离屏预览与头像缓存

> 总体评价：这个范围的 24 个文件所有权边界清楚。`ChefGridPreviewScene` 集中持有场景、相机和 RenderTexture；其余预览类各自 `IDisposable` 且失败路径有回滚；屏蔽令牌与事件订阅在 Hide、Shutdown、OnDestroy 上成对释放，与 `docs/CHEF_GRID.md` 2.3.1.7 的分工基本吻合。以下多为重复与边界问题。

#### S2.1 [P2] 文档约定的头像读取顺序里“作者 `preview.png`”一层在生产中不可达，对应的参数与分支只被测试使用
- 位置：`ChefGrid/Portraits/ChefGridPortraits.cs:214-221`；`ChefGrid/Portraits/ChefGridPortraitCache.cs:16-29,55-92`。
- 证据：`ChefGridPortraits.cs:217` 写死 `string supplied = null;`，上一行注释是 `// Render our own composition so it always matches the current prefer.txt hat.`；`ChefGridPortraitCache.Load` 的生产调用点只有 `ChefGridPortraits.cs:221` 一处。
- 问题：
  - `Load` 里的 `supplied == null ? null : LoadPng(supplied, …)` 分支永远不走。额外厨师作者按 `docs/CHEF_GRID.md:260` 提供的 `preview.png` 永远不会被读取，`ChefGridPortraitCache.cs:9` 的注释描述了一个不可达的行为。
  - `LoadPng` 的下采样回调和 `size == 512` 路径同样只在 `tests/PortraitCache/PortraitCacheRegression.cs` 中可达（生产里 `const int Size = 128`，`ChefGridPortraits.cs:15`）。`tests/PortraitCache/README.md:12` 仍声称覆盖“作者预览优先级”和“128 与 512 独立”，这些回归验证的是生产不会执行的代码。
  - 文档自相矛盾：`docs/CACHE_FORMATS.md:57`、`docs/CHEF_GRID.md:260` 说作者预览图优先，`docs/CHEF_GRID.md:97`（2.3.1.3）又说“不复用可能带帽的作者 preview.png”。代码与后一条一致。
- 依据：坏味道 Speculative Generality；与 `docs/CACHE_FORMATS.md:57` 声明的读取顺序不符。
- 建议：二选一。要么在 `TryLoad` 里真正传入作者预览路径；要么删除 `supplied` 参数、512 分支和对应测试，并修正 `docs/CACHE_FORMATS.md:57` 与 `docs/CHEF_GRID.md:260`。
- 核实：已核实。

#### S2.2 [P3] 按键 `Claim` 序列在 4 处重复，且已经出现变体
- 位置：`ChefGrid/ChefGridMenu.cs:390-395`；`ChefGrid/Lobby/ChefGridLobby.cs:167-172`；`ChefGrid/Lobby/ChefGridPauseGuard.cs:28-35`；`ChefGrid/Input/ChefGridEngagementGuard.cs:40-43`。
- 证据：后三处是 `HasUnclaimedPressEvent(); ClaimPressEvent(); HasUnclaimedReleaseEvent(); ClaimReleaseEvent();`，`ChefGridMenu` 的版本只有两个 `Claim…` 调用。
- 问题：“先读 `Has…` 再 `Claim` 以保留按键历史”的理由只写在 `ChefGridPauseGuard.cs:31-32` 的注释里。如果这两个调用确实是为了避免按住的键在菜单关闭后看起来像一次新按下，`ChefGridMenu` 的版本已经和其余三处不一致；如果不是，另外三处多写了两个调用。
- 依据：坏味道 Duplicated Code。
- 建议：抽一个共享的 `Claim(ILogicalButton)`，四处调用，把注释放在它上面。
- 核实：四处调用点已核实；`Has…` 是否必要取决于原版 `ILogicalButton` 的实现，未核实。

#### S2.3 [P3] 缩略图与动态预览各自重写“可见渲染器过滤、Stage 空间测量、相机放置”
- 位置：`ChefGrid/Portraits/ChefGridPortraits.cs:275,294,356`；`ChefGrid/Portraits/ChefGridLivePreview.cs:130,137,162`；`ChefGrid/Portraits/ChefGridAlphaMask.cs:39`。
- 证据：`if (!renderer.enabled || !renderer.gameObject.activeInHierarchy || renderer is ParticleSystemRenderer) continue;` 出现三次；`scene.Stage.transform.worldToLocalMatrix * renderer.localToWorldMatrix` 出现两次；`scene.Camera.transform.localRotation = Quaternion.Euler(0, 180, 0);` 出现两次。
- 问题：两个调用方各自伸手读 `scene.Stage.transform`、写 `scene.Camera.transform`。相机朝向、“排除粒子和隐藏对象”这两条舞台约定分散在三个文件里，调整可见性规则时 Alpha 遮罩和取景可能漏改一处，造成轮廓与取景不一致。
- 依据：坏味道 Duplicated Code、Feature Envy。`docs/CHEF_GRID.md:79` 约定 `ChefGridPreviewScene` 统一拥有相机；它认可的“保留各自的取景方式”指缩放和中心公式，不包括相机朝向和渲染器过滤。
- 建议：在 `ChefGridPreviewScene` 内提供“可见渲染器枚举与 Stage 空间矩阵”和 `AimCamera(...)` 两个辅助，静态与动态两处共用。
- 核实：调用点已核实。

#### S2.4 [P3] 头像缓存键用受区域性影响的浮点拼接，绕过 `FixedYaw`，取的还是游戏程序集而不是插件
- 位置：`ChefGrid/Portraits/ChefGridPortraits.cs:73-92`。
- 证据：`"…" + scene.Actor.transform.localEulerAngles.y + "|" + colour.name`；`new FileInfo(typeof(ChefAvatarData).Assembly.Location)`；随后用 `new SHA256Managed()` 而不是 `AssetHash` 计算键的摘要；缓存根目录字面量 `"DIYChefFastInit/portraits"` 与 `Loading/ChefLoading.cs:53` 各写一份。
- 问题：
  - `"…" + float` 隐式使用当前区域性格式。小数分隔符为逗号的系统上键片段会变成 `338,3638`；更换系统区域设置后旧缓存整体失效并重新生成（不损坏数据）。
  - 取值来自运行时欧拉角而不是常量 `FixedYaw`，并且穿过 `scene.Actor.transform` 三级去读，与 `docs/CHEF_GRID.md:79`“固定原版角度由 `ChefGridPreviewScene` 拥有”不符。
  - 键里的“程序集时间 / 大小”取的是游戏的 `Assembly-CSharp.dll`，不是插件 DLL。插件构图代码变化后旧缓存是否失效，完全依靠手工提升 `portrait-v10`。
- 依据：坏味道 Primitive Obsession、Message Chains。
- 建议：由 `ChefGridPreviewScene` 暴露键片段（`FixedYaw.ToString("R", CultureInfo.InvariantCulture)`）；把插件 DLL 的时间 / 大小加入键；复用 `AssetDiskCache.Root`。
- 核实：已核实。

#### S2.5 [P3] `ChefGridPortraits.Measure` 有 10 个参数，4 个 `ref` 输出总是结伴传递
- 位置：`ChefGrid/Portraits/ChefGridPortraits.cs:344-346`（调用点 `:281-282`）。
- 证据：`Measure(Renderer renderer, ChefGridVertexRole[] roles, bool headPart, bool eyePart, bool fallbackPart, ChefPortraitAnchors anchors, ref ChefPortraitBounds head, ref ChefPortraitBounds eyes, ref ChefPortraitBounds upper, ref float front)`。
- 问题：`head`、`eyes`、`upper`、`front` 在声明和调用处总是成组出现，测量结果的累积状态没有自己的类型；新增一个测量量要同时改签名和调用点，三个相邻的 `bool` 也容易在调用处传错顺序。
- 依据：坏味道 Data Clumps。
- 建议：引入 `PortraitMeasure { Head; Eyes; Upper; Front; }`，一次传入。
- 核实：签名与调用点已核实。

#### S2.6 [P3] 只被测试调用的重载与参数
- 位置：`ChefGrid/Portraits/ChefGridFraming.cs:56,61,73`；`ChefGrid/Portraits/ChefGridPreviewScene.cs:30`。
- 证据：`ChefGridFraming.Calculate` 有 3 个重载，生产唯一调用是 5 参数版本且固定传 `true`（`ChefGridPortraits.cs:292`）；`thumbnail == false` 分支没有生产调用方，动态预览在 `ChefGridLivePreview` 里另写了一套公式。`ChefGridPreviewScene` 构造函数的 `Color background` 参数，生产两处都传 `Color.clear`，只有测试传别的颜色。
- 问题：`tests/ChefGrid/ChefGridFramingRegression.cs:26` 对“detail 取景”的断言验证的是没有生产调用方的代码。
- 依据：坏味道 Speculative Generality。
- 建议：删除两个短重载和 `thumbnail` 分支，测试直接调用 5 参数版本并断言动态预览的真实公式；`background` 改为常量。
- 核实：调用点已核实。

#### S2.7 [P3] 纯转发函数
- 位置：`ChefGrid/Portraits/ChefGridPose.cs:11`（`IsOpenEye` 转发给 `ChefGridVisibility.IsOpenEye`）；`ChefGrid/Portraits/ChefGridPortraits.cs:194`（`LoadThumbnail` 转发给 `TryLoad`）。
- 问题：读者要跳两次才找到真实定义，“睁眼判定属于谁”也显得含糊。
- 依据：坏味道 Middle Man。
- 建议：调用方直接使用真实目标。
- 核实：定义与调用点已核实。

#### S2.8 [P3] 文件与目录的职责边界和文档不符
- 位置：`ChefGrid/Lobby/ChefGridPlayerMenu.cs:13,62`；`ChefGrid/Lobby/ChefGridFrontendUpdate.cs`。
- 证据：`ChefGridPlayerMenu.cs` 在同一个文件里放了两个类型——`ChefGridReturnFocus`（关闭后焦点恢复）与 `ChefGridPlayerMenu`（入口按钮克隆、布局、导航重写、悬停保护，15 个 Harmony 补丁方法）。`ChefGridFrontendUpdate` 是主菜单 `FrontendRootMenu.Update` 的缺失补偿，由 `ChefGrid/ChefGridMenu.cs:782` 触发、由插件 `LateUpdate` 驱动，却放在 `ChefGrid/Lobby/`。
- 依据：`docs/CODE_STRUCTURE.md:18`“`ChefGrid/Lobby/` | 街机名字菜单、原版地图入口、输入所有权”。坏味道 Divergent Change。
- 建议：`ChefGridReturnFocus` 拆到独立文件；`ChefGridFrontendUpdate` 移到 `ChefGrid/` 根下与 `ChefGridMenu.cs` 相邻，或在 `CODE_STRUCTURE.md` 里为它补充职责说明（需保留补丁类型身份）。
- 核实：类型位置已核实。

#### S2.9 [P3] 世界地图入口的 Harmony 后缀没有失败隔离
- 位置：`ChefGrid/Lobby/ChefGridWorldMap.cs:14-25`。
- 证据：后缀里依次执行 `ChefGridMenu.Show(...)`、`ChefGridLobby.Attach(...)`、`owners[__instance] = owner`、`owner.BeginInput(...)`，没有 `try/catch`。
- 问题：`ChefGridMenu.Show` 自己有 catch，但后面的 `Attach` 或 `BeginInput` 抛异常时：网格已经打开并持有屏蔽令牌，`owners` 却可能没有登记，于是 `Update` 前缀放行原版轮播的 `Update`，两套界面同时响应输入；异常还会从 Harmony 后缀抛进原版 `InGameCustomisation.Show` 的调用点。状态要到原版 `Hide` 或 `OnDestroy` 触发 `Release` 才恢复。该文件没有任何离线覆盖。
- 建议：后缀整体包一层 `try/catch`，失败时调用 `grid.CloseGrid()` 并回退到原版轮播。
- 核实：结构已核实；触发条件未复现。

#### S2.10 [P3] 次要问题
- `FrontendChefCustomisation.m_chef` 的反射查找有三处：`Customisation/ChefSelectionMenu.cs:14`、`ChefGrid/Lobby/ChefGridLobbySelection.cs:10` 各缓存一次，`ChefGrid/Portraits/ChefGridPreviewScene.cs:36` 在构造函数里每次重新查找。
- `ChefGrid/Lobby/ChefGridPlayerMenu.cs:153-285`：菜单打开期间 `UpdateFrame` 每帧重复执行可见性判断、`ForceRebuildLayoutImmediate`（`:266`）并通过反射重跑原版 `UpdateNavigation`（`:68,336`）。调用点已核实；每帧开销的细节来自 sub-agent 报告，未逐行复核。
- 本地输入身份 (engagement, split) 在 `ChefGridLobbySelection`、`ChefGridReturnFocus`、`ChefGridPlayerMenu.Focus` 三个类型里各存一对 `int` 并手写比较，是 S1.5 所述问题在 Lobby 目录的延伸。

### S3. 定制 / 联机 / 插件入口 / 诊断

#### S3.1 [P2] 旧的上下换厨路径在网格开启时重新生效，与两份文档相反
- 位置：`Customisation/SelectionPatches.cs:34-35`。
- 证据：`if (ChefGridMenu.Active != null || ChefGridLobby.Blocking) return;`。`Blocking` 只在网格打开期间及其关闭按键未松开时为真（`ChefGrid/Lobby/ChefGridLobbySession.cs:10,20`）。`git blame` 显示这一行来自提交 31ae563（2026-11-15，“fix: restore lobby up/down chef switching with grid enabled”）。
- 问题：默认配置（网格开启）加 `LOBBYSWITCHCHEF=TRUE` 时，街机大厅里上下键仍会走旧的切换路径。这条路径绕过网格选择的本地 / 活动校验，而且消息顺序与其他路径不同（见 S3.3）。`docs/CHEF_GRID.md:191` 记录过“名字菜单的上下导航仍可进入旧切换消息路径”这个已修复的问题，现在可能重现。
- 依据：`README.md:114`“The older `LOBBYSWITCHCHEF=TRUE` up/down shortcut is available only with `GridEnabled=false`. With the grid enabled it is retired”；`docs/CHEF_GRID.md:197`“网格模式完全停用旧上下切换”。`README-zh.md:102` 却与代码一致（“网格打开时暂停”）。
- 建议：先确认意图。保留现状就同步 `README.md` 与 `CHEF_GRID.md` 并补一条守卫回归；否则恢复对 `ChefGridMenu.Enabled` 的判断。测试中没有覆盖这个守卫。
- 核实：已核实（代码与文档）；“名字菜单上下导航会误触发”需要游戏内确认。

#### S3.2 [P2] 登记入口没有逐条目隔离：一个 `INFO` 文件读不了，整个 mod 本会话失效
- 位置：`Customisation/DIYChefCustomisation.cs:179`（`File.ReadAllLines(path + "/INFO")`，不在 `try` 内）；`Customisation/SelectionPatches.cs:139-144`（`MetaGameProgress.ByteLoad` 后缀里直接调用 `OnAwake`，无 `try/catch`）；`Customisation/ChefPreferences.cs:28`（只捕获 `IOException`）。
- 问题：
  - 单个 DIY 厨师目录的 `INFO` 被编辑器占用、是目录而不是文件、或 ACL 异常时，异常会中断整批登记并沿 Harmony 后缀冒泡到原版 `MetaGameProgress.ByteLoad` 的调用点。此时 `registered` 仍为 `false`、`defaultChefID` 仍是 127，`Enabled` 为假，整个 mod 在本次进程内失效，并且每次读档重复一次。异常是否会中断原版读档的后续逻辑取决于原版实现，未核实。
  - 首次读 `prefer.txt` 只捕获 `IOException`（`ChefPreferences.cs:28`），`UnauthorizedAccessException` 之类会直接抛进游戏。
  - 热刷新路径的回滚只恢复 `preferredChefs`、`enableLobbySwitchChef` 和三个 ID（`ChefPreferences.cs:55-61`），不撤销 `try` 内已经追加到 `diyChefs` 的条目，也不恢复 `defaultChefHead`（`ChefDefaults.cs:24` 先清空）。持续性失败会变成每 5 秒失败一次并刷一条警告，有效的修改永不生效。
- 依据：`docs/CHEF_GRID.md:69`“文件暂被编辑器占用时保留上一份配置，并于下次检查重试”只覆盖了瞬时 IO 失败。坏味道 Divergent Change：登记、对话框、切换、网络端点同在一个静态类，难以给单条目加隔离。
- 建议：把“读 `INFO` + 冲突检查 + `Create`”收成一个逐条 `try/catch` 的函数，失败计入 `conflictMessage`；两处 `catch` 统一；回滚补上 `defaultChefHead`；`MetaGameProgressByteLoadPatch` 加外层 `try/catch` 和日志。
- 核实：已核实（代码路径）；对原版 `ByteLoad` 的影响未核实。

#### S3.3 [P2] “发布一次选择”的序列在 6 处手抄，判空与消息顺序已经不一致
- 位置：`ChefGrid/ChefGridRoster.cs:92-105`；`Customisation/ChefDefaults.cs:78-81`；`Customisation/SelectionPatches.cs:50-59`、`:129-135`；`Customisation/ChefSelectionMenu.cs:56-63`；`Networking/UserSyncPatches.cs:63-71`。
- 证据：同样是“写 DIY ID → 发官方头像 → 发 DIY 消息 → 发帽子 → 触发 `usersChanged`”，六处的细节各不相同：
  - `ChefGridRoster.cs:92` 先写 DIY ID 再发官方头像（注释写明原因：“sending the official avatar can refresh the lobby immediately”），并在发 DIY 消息前判断 `localClient != null`。
  - `SelectionPatches.cs:53-58`（表情轮上下切换）先发官方头像消息、再写 DIY ID，并且不判断 `localClient`。
  - `SelectionPatches.cs:129-135`（左右轮播）不发官方头像，交给原方法体；顺序是 DIY ID → DIY 消息 → 帽子 → `usersChanged` → 官方头像。
  - `ChefDefaults.cs:78-81` 与 `ChefSelectionMenu.cs:56-63` 又各是一种组合。
  - `SendClientDIYChefMessage`（`Networking/DIYChefNetwork.cs:19-24`）内部直接使用 `localClient`，不判空。
- 问题：2.3.1.2 加入帽子同步时，为了给每个调用点补一行 `PlayerHatNetwork.Send` 改了 8 处。顺序不一致意味着“官方头像消息先到、旧 DIY ID 仍在”的瞬间状态在某些路径上存在，对端可能短暂渲染成错误的厨师。`localClient` 为空时，没有判空的调用点会从 Harmony 补丁里抛 `NullReferenceException`。
- 依据：`docs/LOADING.md:86`“先写入额外厨师 ID，再发送官方替代 ID 和额外厨师 ID”；`docs/CHEF_GRID.md:250`。坏味道 Shotgun Surgery、Feature Envy（多个模块直接按下标写 `userDIYChefID`）。两个 sub-agent 独立报告了同一条。
- 建议：抽一个唯一的发布入口（例如 `PublishSelection(user, officialId, customId)`），固定顺序与判空，六处都调用它。
- 核实：已核实（六处均已读源码）。

#### S3.4 [P2] 67 号与 68 号报文的收包处理不对称，`localClient` 从不清空
- 位置：`Networking/DIYChefNetwork.cs:34-48`；`Networking/PlayerHatNetwork.cs:54-74`；`Networking/OnlinePatch.cs:20-27`、`:63-78`。
- 证据：
  - 角色校验：67 号的“客户端 → 服务器”分支直接读 `ServerUserSystem.m_Users`，不判断本机是否为房主；68 号有 `localServer == null` / `!= null` 的判断（`PlayerHatNetwork.cs:57-58`）。
  - 身份解析：67 号在找不到精确匹配时回退到不带分屏状态的查找（`DIYChefNetwork.cs:65-66`、`UserSyncPatches.cs:94-95`），68 号没有（`PlayerHatNetwork.cs:68-70`）。
  - 失败返回值：68 号传播内层 `Deserialise` 的结果（`OnlinePatch.cs:68`）；67 号忽略它并固定 `__result = true`（`:75-76`，`DIYChefMessage.Deserialise` 永远返回 `true`）。
  - 生命周期：只挂了 `ServerMessenger:OnServerStopped` 来清空 `localServer`（`OnlinePatch.cs:26,53-56`），没有 `ClientMessenger:OnClientStopped`，`localClient` 一旦赋值就再也不会清空。
- 问题：纯客户端若收到 67 号的客户端方向报文，会按报文自报的身份改写 `userDIYChefID`（身份取自载荷而不是连接，可被伪造，只影响外观）。离开会话后各处 `localClient != null` 的守卫全部失效，用的是过期对象。同一玩家的分屏状态不一致时，67 号被接受而 68 号被丢弃。
- 依据：坏味道 Duplicated Code（三处身份解析两两不同）。`docs/CHEF_GRID.md:81`“网络接收传入原版 Machine／Engagement／Split”只对 68 号成立。
- 建议：收成一个共享的接收上下文（角色校验加唯一的身份解析函数）；67 号补角色判断并传播内层返回值；增加 `ClientMessenger:OnClientStopped` 后缀。
- 核实：代码不对称已核实；过期 `localClient` 是否会造成实际异常取决于原版 `Client` 对象的行为，未核实。

#### S3.5 [P2] `[CancelTrace]` 诊断在发布版常驻，每帧运行且没有开关
- 位置：`Plugin/DIYChefPlugin.cs:25,51`；`Diagnostics/FrontendCancelTrace.cs:9-12,98-133,168-174`。
- 证据：`patcher.PatchAll(typeof(FrontendCancelTrace));` 与每帧 `FrontendCancelTrace.Observe();`，没有任何配置判断。文件头注释写的是 `// Diagnostic build: observe IsDown and private state only.`
- 问题：它来自 2.3.1.4 的“返回键故障诊断版”，`docs/CHEF_GRID.md:95` 也称其为“诊断 DLL”。现在每个前端帧执行两次 `BeforeUpdate`（`FrontendRootMenu.Update` 的 `Priority.First` 前缀一次，`Observe()` 一次），每次有反射读字段、新建 `StringBuilder`、两次 `GetInputConfig()`、若干 `IsDown()`。量级很小，但它在发布版里常驻。第 173 行的 `__instance.gameObject.name` 在 `Snapshot` 的 `try/catch` 之外求值，对象已销毁时异常会从后缀抛进原版取消分发。另外它用反射读取自己程序集里 `ChefGridEngagementGuard` 的私有静态字段（`:64-65`）。
- 依据：`docs/CODE_STRUCTURE.md:21` 把 `Diagnostics/` 定义为“进程内存诊断”；同类性能诊断 `[Loading] Diagnostics` 默认关闭、按需开启（`docs/LOADING.md:72`）。
- 建议：加配置开关（默认关）或移出发布注册；`.name` 读取移入 `try`；目录职责表补一句说明。
- 核实：已核实。

#### S3.6 [P3] 68 号报文在 2.4.0 → 2.5.0 改了布局，但报文内没有版本标识
- 位置：`Networking/PlayerHatMessage.cs:12-18,40-69`。
- 问题：2.4.0 每个用户只有 1 个字符串，2.5.0 有 3 个（`Hats` / `ChefHats` / `DefaultHats`）。混版时接收方会把下一个用户的身份字节当成字符串长度，得到垃圾帽子名（会被 `Available` 过滤）并可能读越界；是否连带影响后续报文取决于原版 Mailbox 的分帧方式，未核实。代码里没有任何检测或提示，只靠 `docs/releases/2.5.0.md:15` 的一句约定。
- 建议：在 `ServerSnapshot` 位之后加 1–2 位布局版本，不匹配时丢弃并只记录一次日志。
- 核实：布局变化已核实（`git show ef8d745:Networking/PlayerHatMessage.cs` 由 sub-agent 核对）；越界后果未核实。

#### S3.7 [P3] 身份键、内置帽子集合、DIY ID 搬移逻辑多处重复
- 位置与证据：
  - “压缩本地玩家 DIY ID”在 `Networking/UserSyncPatches.cs:25-36` 与 `:38-50` 各写一份；“经 `UsersChangedMessage` 重排”在 `Networking/DIYChefNetwork.cs:53-77` 与 `UserSyncPatches.cs:75-105` 各写一份。
  - 内置帽子集合在 `Customisation/PlayerHats.cs:98`（`Choices()`）和 `:109`（`Available()`）各硬编码一次，`ChefGrid/ChefGridMenu.cs:649-660` 第三次；新增一顶内置帽子要改三处以上。
  - 帽子身份在 `"Santa"` 与 `"Hat_Santa"` 之间靠拼前缀和 `Substring(4)` 来回转换（`PlayerHats.cs:101,110,220`；`DIYChefCustomisation.cs:98,139,202`；`Loading/ChefLoading.cs:71`）。
  - `INFO` 里的 `ID=` 在 `DIYChefCustomisation.cs:183` 与 `AssetPipeline/Models/DIYChefAvatarData.cs:70` 各解析一遍。
  - `PlayerHatMessage` 用 4 个平行数组（`Users` / `Hats` / `ChefHats` / `DefaultHats`），`PlayerHats.Receive` 有 6 个参数的重载，而 `PeerHats` 正是它们想要成为的类型。
  - “按玩家取 DIY 厨师并替换 `SelectedChefData`”在 `AssetPipeline/Models/RenderingPatches.cs:175-183,207-215,237-246` 写了三遍，三处里只有第三处检查了 `userDIYChefID.Length`；`PlayerHats.cs:132-151` 还有两处同形查找。
- 依据：坏味道 Duplicated Code、Repeated Switches、Primitive Obsession、Data Clumps。公开类型和成员受 `docs/CODE_STRUCTURE.md:3`“保留原命名空间、公开类型……避免改变插件及联机接口”保护，所以只算判断题。
- 建议：抽 `SlotKey`、`HatCatalog.IsBuiltin`、`ChefInfo.Parse`、`LocalDiyIds.Compact/Remap`、`ResolveSelectedChefData(User, SelectedChefData)`；报文编解码内部以 `PeerHats` 为单位，线上格式不变。
- 核实：已核实。

#### S3.8 [P3] `DIYChefCustomisation` 与 `Patch` 两个 partial 类型边界不清
- 位置：`Customisation/DIYChefCustomisation.cs:17-269`；`Customisation/SelectionPatches.cs:139-152`。
- 证据：同一个静态类同时负责登记、`FixBodyMeshBug`（108-121）、本地化对话框（248-257）、`SwitchChef`（220-246）、网络端点（28-30）和事件订阅（69-81）。`SelectionPatches.cs` 里放着不属于“选择”的 `MetaGameProgressByteLoadPatch`（生命周期入口）和 `ChefAvatarDataIsAvailableOnThisPlatformPatch`（平台解锁）。
- 问题：
  - `Enabled` 的定义是 `defaultChefID != 127U`（`:259-262`），`defaultChefID` 同时充当“联机替代外观的官方厨师 ID”“已登记标志”和魔法值 127。
  - `userDIYChefID` 是 `public static byte[4]`（`:23`），按用户列表下标寻址，五个模块直接读写它。
  - `FixBodyMeshBug` 用魔法下标：`Avatars[15]`（`:58,110`，无越界检查）和骨骼索引 166 / 256 / 255（`:117-118`），直接改写游戏共享网格的 `boneWeights`。这是 v1.1 继承下来的行为，游戏更新后这些索引没有任何校验。
  - `LoadAllDIYHat` / `LoadAllDIYChef` 写成 `IEnumerator` 却只有 `yield break`，调用方要写 `while (x.MoveNext()) { }`（`:61-64`）。
  - `Shutdown()` 只把 `subscribed` 置回 `false`，`registered` 不复位；再次 `OnAwake` 会在第 56 行提前返回，事件不会被重新订阅。
- 依据：坏味道 Divergent Change、Speculative Generality、Primitive Obsession。
- 建议：`FixBodyMeshBug`、`ShowWarningDialog`、`SetHideFlagsRecursive` 下放为各自的工具类；两个生命周期标志合并成一个状态；去掉迭代器外壳；`Enabled` 用显式状态枚举。
- 核实：已核实。

#### S3.9 [P3] 次要问题
- `Customisation/PlayerHats.cs:68`：对本地用户写入的 `remote[Key(user)]` 从未被读取。
- `Customisation/PlayerHats.cs:87`：`Remove` 只挂在服务器事件上，纯客户端的 `remote` 只增不减。
- `Customisation/DIYChefCustomisation.cs:83-106`：`diyHats` 只增不减，热删除的帽子仍留在 `Choices()` 里可选。
- `Networking/BitStreamReaderExtension.cs:21`：`ReadByteAhead` 的边界检查比较的是缓冲区总长而不是剩余位数，继承自原版 mod，`:34` 的数组访问是否可能越界取决于原版 `EndOfStream` 的实现，未核实。

### S4. 资源管线 / 按需加载

> 总体评价：这一层的底层质量高。`AssetHash` 的 P/Invoke 常量与回退路径、`Lz4Codec` 的摘要校验与按绝对路径加载、磁盘容器在分配前的尺寸 / mipmap / 长度校验、`publishGate` 内的原子发布、线程静态的摘要上下文都经得起核对。以下问题集中在“失败之后的状态机”。

#### S4.1 [P2] 后台线程启动失败后，全局单例槽位永久“忙”，导致加载器停摆或主线程死循环
- 位置：`Loading/ResourceCache.cs:64-72`；`AssetPipeline/Import/ImportWorker.cs:74-80`；`AssetPipeline/Cache/TextureDiskCache.cs:111-121`；`AssetPipeline/Cache/TextureCacheCompression.cs:33-45`；`Loading/ChefLoading.cs:150-161`。
- 证据：`ResourceCache.Prepare` 第 69 行 `worker.Start();` 位于内层 `try/finally` 之外；`ImportWorker.Cancel()` 不置 `Completed`（`Completed` 只在线程函数的 `finally` 里置位）。`QueueTextureWrite` 先 `writer = request` 再 `new Thread(...).Start()`。`QueueTextureCompression` 先 `compressionThread = new Thread(...)` 再 `Start()`。同一故障在 `TextureCacheWriteQueue.cs:57-62` 已被处理（`try { worker.Start(); } catch { worker = null; throw; }`）。
- 问题：
  - `worker.Start()` 抛出时（线程创建失败或内存不足），`Worker` 指向一个永远不会 `Completed` 的对象，也没人调用 `Cancel()`。此后任何资源的 `Prepare` 都卡在第 66 行。`ChefLoading.EnsureImmediate` 第 151 行的 `while (... !Worker.Completed) Thread.Sleep(1);` 位于 `ChefMeshReplacer.SetChefData` 前缀里，会变成主线程死循环，游戏硬冻结。
  - `QueueTextureWrite` 的 `Start()` 抛出时 `WriterBusy` 永久为真，`Prepare` 第 101 行的等待永不退出：缓存写入失败反而阻断了所有冷纹理的加载，并且每帧空转 3 ms（见 S4.4）。
  - `QueueTextureCompression` 的 `Start()` 抛出时后台压缩静默失效。
- 依据：`docs/LOADING.md:167`“缓存写入失败不阻止原资源加载”。同类故障在第四处已被处理，说明这是遗漏。
- 建议：统一封装可失败的后台启动，失败时把槽位置回 `null` 或标记完成并记日志；`ImportWorker.Cancel()` 同时置 `Completed`；Worker 完成并消费后清空 `ResourceCache.Worker`。
- 核实：结构与后果路径已核实；触发条件（`Thread.Start()` 失败）概率低，未实际复现。

#### S4.2 [P2] 失败标记只置位不复位，一次瞬时失败会让厨师或帽子在本次进程内永久不可用
- 位置：`Loading/ChefLoading.cs:184-191`、`:284`；`Loading/ResourceCache.cs:51-54`、`:188-196`。
- 证据：`ImportFailed` / `FailedModels` 全仓库只有 `ChefLoading.cs:186-187` 两处写入，没有任何清除；`Evict()`（`ResourceCache.cs:188-196`）不触碰它们；`Trim()` 第 284 行跳过 `Bytes == 0` 的资源。
- 问题：导入线程上一次 `Marshal.AllocHGlobal` 失败（22 MiB 级缓冲，x86 地址空间紧张时现实）、源文件被杀毒或同步软件短暂占用、主线程建网格时一次内存不足——都会让该资源此后始终经 `Resolve()` 回退到模板厨师，直到重启游戏。失败资源 `Bytes == 0`，永远不会被 `Trim` 选中重建；`prefer.txt` 热刷新按路径复用已有条目（`Customisation/DIYChefCustomisation.cs:165-177`），同样不重试。
- 依据：潜在缺陷；`Failed` 读起来像当前状态，实际是不可逆闩锁（Mysterious Name）。
- 建议：给失败加重试语义——失败后超过冷却时间再次被请求时清除，或场景切换时统一清除。
- 核实：已核实。

#### S4.3 [P2] 磁盘缓存只增不减：失效键的文件与崩溃残留的 `.tmp` 永不清理
- 位置：`AssetPipeline/Cache/AssetDiskCache.cs:62-75`（键的来源）、`:155`；`AssetPipeline/Cache/TextureCacheCompression.cs:26-28`（启动扫描）、`:150`；`AssetPipeline/Native/Lz4Codec.cs:63`。
- 证据：缓存键取自源文件绝对路径的大写摘要。全仓库的删除只有三处（`AssetDiskCache.cs:155`、`TextureCacheCompression.cs:150`、`Lz4Codec.cs:63`），都只删本次写入的临时文件。启动扫描只枚举 `*.texture`。
- 问题：
  - 插件目录移动或资源改名后，旧的 `.mesh` / `.texture` 永久残留；按 `docs/TEXTURE_CACHE_COMPRESSION.md:3`，一批模型纹理压缩后约 90 MiB。
  - 头像缓存键包含构图版本、程序集时间 / 大小、资源文件时间戳（`docs/CHEF_GRID.md:258`），每次插件更新都会让上一版头像全部失效，留下约 26 MiB（`docs/CACHE_FORMATS.md:49`）。
  - 进程被强杀留下的 `<name>.<guid>.tmp`（压缩临时文件可达原始像素大小）因启动扫描不匹配而永久残留。
- 依据：`docs/CACHE_FORMATS.md:49,61` 只认可保留旧 PNG；对 `.texture` / `.mesh` / `.tmp` 既无回收约定也无实现。`docs/CHEF_GRID.md:97` 写明“旧头像缓存文件不自动删除”，属于已知但未处理的设计缺口。
- 建议：启动扫描顺带清理超龄 `*.tmp`；为未被引用的键加低优先级清理（按总量或年龄上限）。
- 核实：已核实（删除点与扫描范围）；占用数字引自文档。

#### S4.4 [P3] 调度循环在等待磁盘写入时每帧空转耗尽 3 ms 预算
- 位置：`Loading/ChefLoading.cs:226-232`；`Loading/ResourceCache.cs:100-102`；`Loading/ChefLoading.cs:155-160`。
- 证据：`while (work != null && slice.Elapsed.TotalMilliseconds < 3) { Advance(); if (ResourceCache.Worker != null && !ResourceCache.Worker.Completed) break; }`，而 `Prepare` 在 `WriterBusy` 时每次 `MoveNext()` 都立即 `yield return null`。
- 问题：协程停在等待磁盘写入时 `MoveNext()` 立即返回 `true`，而此时 `Worker` 早已 `Completed`（或为空），不会触发 `break`，循环空转到 3 ms 用尽。冷缓存导入时，第 2 张起每张 PNG 解码纹理都会让主线程在磁盘写入期间每帧白烧 3 ms；`workTicks` 还把这段时间累加进 `PrepareCost … mainThreadMs`，污染诊断数据。`EnsureImmediate` 的同类等待在 `Worker` 已完成时也不休眠，满核自旋。`docs/LOADING.md:60` 说的“单次 Unity API 调用不能被预算抢占”不适用于这里，这是纯轮询。
- 建议：`Advance()` 返回是否有进展，无进展立即 `break` 且不计入 `workTicks`；`EnsureImmediate` 在无进展时 `Thread.Sleep(1)` 或等待事件。
- 核实：已核实。

#### S4.5 [P3] 选择同步补丁放在“渲染补丁”里，三处重复且已漂移
- 位置：`AssetPipeline/Models/RenderingPatches.cs:175-183,207-215,237-246`。
- 问题：详见 S3.7 最后一条。此外这两个补丁（`FrontendChef` 的 `SetData`、`ChefMeshReplacer.SetChefData`）是按需加载的入口（调用 `ChefLoading.Submit` / `EnsureImmediate` / `Track`），却放在 `AssetPipeline/Models/`。`docs/CODE_STRUCTURE.md` 把“原版选择入口补丁”归 `Customisation/`、“按需调度”归 `Loading/`。
- 建议：抽出统一的 `ResolveSelectedChefData(User, SelectedChefData)`（内含越界检查）；把加载入口补丁移到 `Loading/`，保持 `Patch` 类型与 Harmony 方法名不变。
- 核实：已核实。

#### S4.6 [P3] `ChefLoading.cs` 因多种无关原因被修改，并每帧分配
- 位置：`Loading/ChefLoading.cs:43-60,204,233,275-290,292-315,317-324,328-359`。
- 证据：同一文件兼管调度（`Submit` / `Update` / `Trim`）、实例材质登记（`Capture`）、缓存子系统引导（`Configure` 设置 `AssetDiskCache.Root/Enabled/Log`、`AssetHash.Warning`、LZ4 初始化、启动压缩）、帧诊断（`Sample` 加一个 `MonoBehaviour` 探针 `ChefDrawProbe`），以及替别的模块收尾（`Shutdown` 第 321-322 行调用 `ChefSelectionMenu.Clear()` 与 `DIYChefCustomisation.Shutdown()`，所以 `Plugin/DIYChefPlugin.cs:58-68` 的卸载清单看不出这两个模块在哪里清理）。`Update()` 每帧两次 `pending.ToArray()`（204、233 行），`Trim()` 每帧执行 `Sum` / `Count` / `OrderBy`（277-281 行），空闲时也在给老 Mono 的 GC 加压。
- 依据：坏味道 Divergent Change。`docs/CODE_STRUCTURE.md:10` 把 `Loading/` 限定为“按需调度、Unity 资源所有权、引用计数与回收”，`:21` 的 `Diagnostics/` 是诊断目录。
- 建议：缓存引导移到 `AssetDiskCache.Configure(...)`；探针与 `Sample` 移到 `Diagnostics/`；关停顺序留在插件入口；`Trim()` 只在导入或应用完成后运行。
- 核实：已核实。

#### S4.7 [P3] 次要问题
- `Loading/ResourceCache.cs:133`：纹理字节估算固定按 4 字节 / 像素 × 4/3，而 `AssetPipeline/Cache/TextureDiskCache.cs:43-45` 知道 RGB24 是 3 通道，同一知识两处不一致，估算偏高。
- `Loading/ResourceCache.cs:46-54`：帽子 `Ready()` 忽略型号而 `Failed()` 按型号判断，构建失败的帽子每个型号各重试一次（最多 3 次）。
- `Loading/ChefLoading.cs:53` 与 `ChefGrid/Portraits/ChefGridPortraits.cs:89`：缓存根目录字面量各写一份。
- `tools/texture-cache-converter/TextureCacheConverter.cs:9,22`：离线转换器只枚举顶层目录（`Directory.GetFiles(root, "*.texture")`），漏掉 `portraits/` 子目录，所以 `docs/TEXTURE_CACHE_COMPRESSION.md:65` 说的“可在游戏退出后提前转换”对头像不成立；类名 `MonoCacheProbe` 实际做的是转换。
- `tests/DiskCacheRegression.cs:18-158`：见 S0.7。

## Spec（规格轴线）

sub-agent 以规格条文为线索逐条到代码里核对，共 75 条声明：`README.md:7-13` 17 条、`:25` 9 条、`:19-24` 6 条、`:63-98` 8 条、`:104-114` 4 条、`:125-168` 10 条、`:181-186` 2 条，`docs/releases/2.5.0.md` 与 `docs/releases/2.4.0.md` 中文段 17 条，头像读取顺序 2 条。其中 67 条与代码一致；其余 8 条就是下面的发现，以及文末只能核对到补丁层的条目。主审逐一核实了全部不一致的条目，没有复述那 67 条。

### SP.1 缺失或部分实现

#### SP1 [P2] 作者 `preview.png` 头像路径在生产中不可达，文档仍称其优先
- 规格：`docs/CACHE_FORMATS.md:57`“读取顺序为同名 `.texture` → 作者 `preview.png` → 旧 v8 PNG → 原有模型渲染。”；`docs/CHEF_GRID.md:260`“额外厨师目录可提供 `preview.png`，优先作为头像。……可用此方式为不适合统一构图的厨师指定头像。”
- 代码：`ChefGrid/Portraits/ChefGridPortraits.cs:216-221`、`ChefGrid/Portraits/ChefGridPortraitCache.cs:16-22`。
- 问题：缺失，且实现与描述不一致。实际顺序是 `.texture` → 同哈希的旧 PNG → 模型渲染，作者预览一层永不执行。提交 2ad0dda（2.3.1.3）以“作者预览可能带帽”为由把 `supplied` 固定为 `null`，`docs/CHEF_GRID.md:97` 记录了这件事，但 `:260` 与 `docs/CACHE_FORMATS.md:57` 没有同步。按指南提供 `preview.png` 的作者会得到自动渲染的头像，没有任何提示。代码层面的后果见 S2.1。
- 建议：二选一并保持一致。按文档恢复（可以只在厨师未指定 `HAT=` 时采用），或者删除两处文档说明并清理 `supplied`、512 分支及对应测试。
- 核实：已核实。

#### SP2 [P3] “不再套用本机 `prefer.txt`”只在收到对方第一个报文之后成立
- 规格：`docs/releases/2.5.0.md:7`“其他玩家按对方的解析结果显示帽子，不再套用本机 `prefer.txt` 的内容。”
- 代码：`Customisation/PlayerHats.cs:167`（`if (!remote.TryGetValue(Key(user), out peer)) return Prefer(fallbackHead);`，代码注释自己写着“Until the peer's first packet arrives, the local preference still stands”）。
- 问题：部分实现。未安装本 mod 的玩家、尚未收到 68 号报文的玩家，以及没有 `PlayerHatOwner` 的渲染路径，仍然按本机 `prefer.txt` 显示。同版本玩家入局时会由 `NetworkSystemConfiguratorClientPatch` 和 `OnUserAdded → Broadcast` 补包，所以实际只影响这些边界。
- 建议：文档注明“未安装 mod 的玩家除外”；如果要彻底，可以在没有 `remote` 条目时返回空。
- 核实：代码分支已核实；补包时序依赖原版流程，未核实。

### SP.2 实现与描述不一致

#### SP3 [P3] README 称“提示跟随实际绑定”，但未分屏键盘的确认 / 返回提示写死为 Enter / Esc
- 规格：`README.md:25`“Device prompts follow actual bindings.”；`README-zh.md:25`“键盘与 Xbox／PS／Switch 提示跟随实际映射。”
- 代码：`ChefGrid/Input/ChefGridButtonPrompts.cs:40-43`（`Accept = new ChefGridButtonPrompt { Key = "Enter" }; Back = new ChefGridButtonPrompt { Key = "Esc" };`）；`ChefGrid/ChefGridMenu.cs:340-342` 同时把 Return / Space / KeypadEnter / Escape 写死为兜底输入。
- 问题：手柄和分屏键盘读取实际映射；未分屏键盘即使重绑了确认 / 返回，也只显示 Enter / Esc。这两个键始终可用，所以提示不算假，但不“跟随实际绑定”。`docs/CHEF_GRID.md:234` 的描述与代码一致，README 两个版本都写成了全称肯定。换帽提示不受影响。
- 建议：README 改为“手柄与分屏键盘跟随实际映射；未分屏键盘固定显示 Enter / Esc”，或者让未分屏键盘也走 `KeyboardPrompt`。
- 核实：已核实。

#### SP4 [P3] 同步来的槽位帽子本机缺失时，先回退到对方对该厨师的默认帽，而不是直接用“游戏默认帽子状态”
- 规格：`README.md:11`“a synced hat missing locally shows the game's default hat state.”；`docs/releases/2.5.0.md:8`“同步来的帽子本机缺少资源时显示游戏默认帽子状态。”
- 代码：`Customisation/PlayerHats.cs:179-181`（槽位帽不可用时调用 `PeerHat(user, false, head)`）与 `:164-170`（`PeerHat` 返回对方对该厨师的解析，仍然不可用才返回空）。
- 问题：触发条件是对方的槽位覆盖是本机没有的 DIY 帽，且对方 `prefer.txt` 给当前厨师指定了本机有的帽子（例如 `Chef_X HAT=Santa`）。此时本机显示 Santa；只有对方解析为空或也不可用时，才落到游戏默认。行为本身合理，但与文档字面不一致。`tests/PlayerHats/PlayerHatRegression.cs:76-77` 只覆盖“槽位帽缺失且对方解析为空”这一种情形。
- 建议：文档补一句“先尝试对方对该厨师的默认帽，仍缺失才用游戏默认”，或者把回退直接改为空。
- 核实：已核实。

#### SP5 [P3] “默认厨师”在 README 里指代两个对象
- 规格：`README.md:11`“renders that peer's default chef wearing the peer's own default-chef hat”，同文件 `:73`“The first valid, available chef is the default chef and can be a DIY chef.”，`:75`“…uses `Chef_Snowman` as the online fallback.”。
- 代码：`Customisation/ChefDefaults.cs:46`（`defaultChefHead = all[defaultChefID].HeadName;`，`defaultChefID` 是联机后备的官方厨师）；`Customisation/PlayerHats.cs:128`（`Default` 取的是 `defaultChefHead` 的帽子）。
- 问题：上报的“默认厨师的帽子”是联机后备厨师的帽子。如果对方 `prefer.txt` 首位是 DIY 厨师，按 `:73` 它的默认厨师是该 DIY 厨师，按 `:11` 的字面却是后备官方厨师。代码与 `:75` 一致，只是 `:11` 的用词容易误解。
- 建议：`:11` 改为“对方的后备官方厨师”（the peer's online fallback chef）。
- 核实：已核实。

### SP.3 文档漂移

以下条目是文档之间互相矛盾或已经过时。判定现行行为时按 `README.md` → `docs/releases/2.5.0.md` → `docs/releases/2.4.0.md` → 其余文档的顺序。

#### SP6 [P3] `docs/CHEF_GRID.md`“操作与扩展”一节仍是顺序确认 / 双击 / 提亮遮罩 / 人人可取消的旧模型
- 文档：`docs/CHEF_GRID.md:239`“当前玩家确认前，其他玩家的移动和确认输入不生效。”；`:242`“双击同一厨师：直接确认当前玩家并交给下一位……只显示当前玩家的一套彩色外延粗框及提亮遮罩”；`:246`“原版取消键、Esc、返回按钮：恢复所有玩家进入菜单时的选择”。
- 现行规格与代码：`README.md:25`（多人同时选择、悬停即选中、单击即确认、仅 P1 可取消、未选中头像保持原亮度）；`ChefGrid/ChefGridMenu.cs:271-286`（对每个光标并行处理）、`:348-351`（只有 P1 的 `backControls` 产生返回）、`:415`（再次确认进入重新编辑）。
- 问题：这一节没有版本前缀，会被当成现行说明。`:149` 只声明了“固定 10×5、顺序确认及双击操作已由本版替代”，没有覆盖提亮遮罩和取消规则，并且与同文件 `:133`“返回统一由 P1 输入控制”自相矛盾。
- 建议：整节标注为“历版记录”，或者按现行交互重写。
- 核实：已核实。

#### SP7 [P3] 头像缓存文档仍描述 512 大图缓存、`.512.png` 与 v8 键
- 文档：`docs/CHEF_GRID.md:258`“右侧独立使用 512 × 512 完整模型 PNG……高清缓存使用 `.512.png` 后缀”；`docs/CACHE_FORMATS.md:56-57`“保留灰色衣服及 v8 视觉键”“128 与 512 单独缓存”。
- 代码：`ChefGrid/Portraits/ChefGridPortraits.cs:15,77`（`const int Size = 128`、键前缀 `portrait-v10-default-hat`）；`ChefGrid/Portraits/ChefGridLivePreview.cs:38`（右侧是 512 的 RenderTexture 实时渲染，不落盘）；`ChefGridPortraitCache.cs:18`（只查 `.texture` 一种扩展名）。
- 问题：与 `README.md:110`“不生成按玩家的图片缓存”及代码不一致。
- 建议：改为“128 缩略图二进制缓存，键前缀 `portrait-v10-default-hat`；右侧为实时预览，不落盘”。
- 核实：已核实。

#### SP8 [P3] `README-zh.md` 仍写“使用原版菜单模板、事件和导航”，与英文版和代码不一致
- 文档：`README-zh.md:100`“厨师选择功能由本 mod 独立完成，统一使用原版菜单模板、事件和导航。”；`README.md:112`“an independent action with its own click, hover, focus and navigation handling. It does not modify the game's native option list.”
- 问题：中文版是 2.2.0.16 的旧说法，2.2.0.19 起入口已是独立动作（`ChefGrid/Lobby/ChefGridPlayerMenu.cs:225-230` 自己接管点击、悬停、焦点与导航）。中文版还缺英文版 `:108` 的末句和 `:110` 的整段。
- 建议：同步中文版措辞。
- 核实：两份 README 的差异已核实；补丁层代码由 sub-agent 核对。

#### SP9 [P3] 缓存键里的“程序集时间 / 大小”实际取的是游戏程序集
- 文档：`docs/CHEF_GRID.md:258`“缓存键包含构图版本、厨师、帽子、颜色、朝向、程序集时间/大小和额外资源文件的路径、大小、修改时间”。
- 代码：`ChefGrid/Portraits/ChefGridPortraits.cs:79-80`（`typeof(ChefAvatarData).Assembly.Location` 是游戏的 `Assembly-CSharp.dll`）。
- 问题：插件自身的构图代码变化不会让旧头像失效，只能靠手工提升 `portrait-vN`。文档没有说明是哪个程序集。规范轴线侧见 S2.4。
- 核实：已核实。

#### SP10 [P3] README 仍写 `Male_Asian` 是默认厨师不可用时的回退
- 文档：`README.md:118`、`README-zh.md:106`。
- 现行规格与代码：`README.md:73,75,179` 与 `Customisation/ChefDefaults.cs:37-43`（允许 DIY 厨师作默认；没有可用的官方厨师时提示并使用 `Chef_Snowman`）。
- 问题：同一份 README 内部互相矛盾，这两行是 2.2.0 之前的旧说明。
- 核实：已核实。

#### SP11 [P3] `LOBBYSWITCHCHEF=TRUE` 在网格开启时是否生效，三份文档两种说法
- 文档：`README.md:114`、`docs/CHEF_GRID.md:197` 说网格开启时旧上下切换已停用；`README-zh.md:102` 说“网格打开时暂停”。
- 代码：`Customisation/SelectionPatches.cs:34-35` 只在网格打开期间拦截（提交 31ae563）。
- 问题：代码与中文 README 一致，与英文 README 和 `docs/CHEF_GRID.md` 矛盾。哪一边是意图需要作者确认，见 S3.1。
- 核实：已核实。

#### SP12 [P3] `docs/CHEF_GRID.md` 的配置一节仍列出已删除的 `UnselectedDimOpacity`
- 文档：`docs/CHEF_GRID.md:262-270`（`UnselectedDimOpacity = 0.4` 及其说明段），而同文件 `:5` 与 `README.md:11` 都说它已在 2.4.0 删除。
- 代码：`ChefGrid/ChefGridMenu.cs:95-99` 只绑定 `GridEnabled`。
- 核实：已核实。

#### SP13 [P3] `docs/LOADING.md` 写死了已经过期的版本号
- 文档：`docs/LOADING.md:50`“当前版本为 2.2.0.25”，与同文件 `:3`“版本的唯一来源为 Plugin/Version.cs”矛盾。
- 代码：`Plugin/Version.cs:5`（2.5.0）。
- 建议：去掉字面量，改为指向 `Plugin/Version.cs`。
- 核实：已核实。

#### SP14 [P3] `docs/CODE_STRUCTURE.md` 对 `assets/` 的说明与代码相反
- 见 S1.6。

### SP.4 只能核对到 Harmony 补丁层

以下 README 声明在仓库内只能追到补丁，原版的内部行为无法确认，不计入统计。

- **不改变解锁状态**（`README.md:77`）。`Customisation/SelectionPatches.cs:146-152` 把 `ChefAvatarData.IsAvailableOnThisPlatform` 全局改成恒为 `true`。mod 自己的过滤没有被绕过；如果原版的解锁列表内部也调用这个方法，这句话就不成立。
- **进入游戏或添加本地玩家时自动选择默认厨师**（`README.md:24,73`）。这个行为只挂在 `NetworkUtils.SelectRandomAvatar` 的前缀上（`SelectionPatches.cs:20-28`），原版在“添加本地玩家”时是否一定调用它，无法确认。
- **DIY 厨师身体的三项行为**（`README.md:146,148-149`：透明像素替换为厨师颜色、背包时隐藏 `Tail` 而不隐藏 `Body_Tail`、进 cannon 时隐藏全部 `Body_xxx`）。`AssetPipeline/Models/RenderingPatches.cs:56-69` 往 `BodyMeshVisibility.m_meshes` 追加 `Body_*`，`AssignBodyColour` 只设置 `_MaskColor`；原版可见性组件与衣服 shader 的内部行为无法确认。
- **游戏内换帽**（`docs/releases/2.4.0.md:10`“进入游戏后继续使用”）。依赖 `entity.m_GameObject` 就是带 `ChefMeshReplacer` 的根节点（`RenderingPatches.cs:239-241`、`PlayerHats.cs:216-217`）。

## 待游戏内确认

以下条目的代码结构已核实，但后果依赖原版游戏程序集的内部实现或实际输入时序，本次审查无法判定是否真的发生。按可能的影响从大到小排列。

1. **后台写队列读取的像素数组是否为副本。** `ChefGrid/Portraits/ChefGridPortraitCache.cs:90` 把 `texture.GetRawTextureData()` 的返回值直接交给后台线程读取，生产代码没有显式拷贝；`tests/PortraitCache/PortraitCacheRegression.cs:216` 的“保存时持有副本”断言成立只是因为替身做了 `Clone()`。如果 Unity 2017.4 的 `byte[]` 重载返回的是纹理内存的视图而不是副本，后台线程会读到已释放的内存。主审倾向于认为该重载会分配新数组并拷贝，但本次没有核实。
2. **读档后缀里的异常是否影响原版读档。** 见 S3.2：`MetaGameProgress.ByteLoad` 的 Harmony 后缀没有 `try/catch`，登记异常会冒泡到原版调用点。原版读档在该调用点之后还有哪些逻辑，未核实。
3. **联机报文的三个未知后果。** 过期的 `localClient` 被继续使用时原版 `Client` 对象的行为（S3.4）；混版时 68 号报文读越界是否连带破坏后续报文的分帧（S3.6）；未安装本 mod 的对端收到未知的 68 号消息类型时原版 Mailbox 的行为（没有任何文档说明）。
4. **官方替身头像不在菜单的已解锁数组里时 `m_chefSelection` 被写成 −1。** `ChefGrid/ChefGridRoster.cs:98` 的 `Array.IndexOf` 在这种情况下返回 −1。`tests/ChefGrid/ChefGridRegression.cs:164-169` 明确覆盖了这种情形，但没有断言索引非负。原版 `FrontendChefCustomisation` 如何处理 −1，未核实。
5. **`T17FrontendFlow.Instance` 为空时退出请求永远挂起。** `ChefGrid/ChefGridMenu.cs:426-428` 在宿主是 `FrontendChefMenu` 且 `flow == null` 时直接返回，而退出请求挂起期间输入被禁用（`:258`），确认和取消都会卡住。前端菜单显示时该单例是否一定存在，未核实。
6. **玩家重排后预览的下标固化。** `ChefGrid/ChefGridMenu.cs:540-541` 用当时的 `cursor.Player` 创建 `ChefGridLivePreview`，后者把下标固化成场景坐标 `10000 + (slot + 1) * 100` 和动画槽（`ChefGrid/Portraits/ChefGridLivePreview.cs:30-38`）。玩家加入、离开或重排后下标变化，已存在的预览不会更新；`view.IsActive()` 只要有一帧为假，该光标就会被丢弃并重建（`ChefGridMenu.cs:160,194-199`）。原版用户列表的重排时序未核实。
7. **帽子解析可能用到过期的厨师名。** `Customisation/PlayerHats.cs:132-142` 对官方厨师取 `user.SelectedChefData.Character.HeadName`，而各选择路径写的是 `user.SelectedChefAvatar`（例如 `ChefGrid/ChefGridRoster.cs:95`）。如果前者要等服务器回包才更新，官方 → 官方切换后立即发出的帽子上报会带旧厨师的解析。
8. **帽子事务先于宿主的提交结果。** `ChefGrid/ChefGridMenu.cs:432` 在 `playerMenu.Commit()` / `owner.Hide()` 之前调用 `hatEdits.Commit()`。宿主提交失败且菜单随后被直接销毁时，帽子保留而厨师可能已被原版还原。
9. **`ReadByteAhead` 的边界检查。** `Networking/BitStreamReaderExtension.cs:21` 比较的是缓冲区总长而不是剩余位数，继承自原版 mod；`:34` 的数组访问是否可能越界取决于原版 `EndOfStream` 的实现。
10. **按键 `Claim` 前的 `Has…` 调用是否必要。** 见 S2.2。

## 已核对、未发现问题

- `AssetHash`：P/Invoke 常量正确（`PROV_RSA_AES=24`、`CRYPT_VERIFYCONTEXT`、`CALG_SHA_256=0x800c`、`HP_HASHVAL=2`）；原生实现创建失败时回退托管实现；流式中途失败回退源文件。
- `Lz4Codec`：DLL 摘要与 `docs/THIRD_PARTY_NOTICES.md`、`tools/Fetch-Lz4.ps1` 一致；按绝对路径加载；解压返回值、`CompressBound`、存储长度上界均有校验。
- 磁盘容器：`ReadTextureData` / `ReadMesh` 在分配前校验尺寸、mipmap、长度，`long` 加 `checked` 防溢出；压缩缓存在 `publishGate` 内复核指纹、校验和与格式；`WritePath` 失败只告警，不阻断加载。
- 资源管线与网格布局范围内的 Unity `Object` 空判断都用了重载的 `==` / `!=`；OBJ、材质参数解析使用 `InvariantCulture`；后台线程不调用 Unity 对象 API。
- 版本：代码侧 `Plugin/Version.cs`、`OC2DIYChef.csproj` 的正则、`Properties/AssemblyInfo.cs`、`BepInPlugin` 特性共用同一个值。
- 67 号 DIY 厨师报文的线上格式与原版 mod 一致（2.3.1.2 加入帽子同步时没有改动它）。
- `.env` 从未入库，且被 `.gitignore` 忽略。
- `tools/research/texture-compression/prepare_samples.py` 使用 PEP 723 内联依赖与 uv 锁文件，文档用 `uv run` 调用。

## 一行总结

规范轴线 45 条（P2 18 条、P3 27 条），最严重的是 S3.2——登记入口没有逐条目隔离，一个 `INFO` 文件读取失败就让整个 mod 在本会话内失效；规格轴线 14 条（P2 1 条、P3 13 条），最严重的是 SP1——文档承诺的作者 `preview.png` 头像在生产中不可达，而两份文档仍说它优先。
