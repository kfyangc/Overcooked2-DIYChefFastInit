# 厨房暖暖 快速载入 / DIYChef FastInit

面向《胡闹厨房 2》[Overcooked2-DIYChef](https://github.com/gua248/Overcooked2-DIYChef) 的按需加载、缓存与厨师选择优化版。

[English README](README.md) · [发布说明](docs/releases/) · [自制厨师指南](docs/authoring_CN.md) · [开发文档](docs/development.md)

## 前置要求

- 《胡闹厨房 2》（Windows Steam x86 版）与 **BepInEx 5 x86**
- 以下可选模组安装后自动适配：**ModelTest**（任意插件 ID 包含 `modeltest`，忽略大小写——更换厨师后自动补挂粒子特效，无需修改 ModelTest DLL）

原有 `Resources`、`prefer.txt` 与 BepInEx 配置文件（`dev.gua.overcooked.diychef.cfg`）均可直接沿用。

## 核心功能

- **按需加载与内存预算**：读档后仅登记 `INFO`、`BODY`、排序、帽子与资源路径，实际使用厨师或帽子时才解析 OBJ 与贴图。正在显示、排队中及被引用的资源自动固定，闲置资源按内置内存预算与常驻上限自动回收。
- **外观缓存**保存在 BepInEx/cache/DIYChefFastInit。厨师和帽子分别打包。首次本地加载先显示原图，后台转换好后自动切换贴图。标准包使用最长边 2048 的 WebP Q95，小图不放大。本机优先使用 DXT1 或 DXT5，不支持时保留相同尺寸的 RGBA32。网格按部件尝试 16 位量化，异常部件保留浮点。原始资源不回写。
- **多人并行厨师网格与实时预览**：基于 `1920×1080` 半透明暗底悬浮纯矢量圆角浮雕画板，顶部左侧放置返回胶囊按钮与倾斜厨师帽横幅，最多支持 4 位本地玩家同屏独立操作（单人采用“左卡墙 + 右浮雕详情卡”双栏布局，可在 9×6 宽松 / 10×7 紧凑间配置；2 / 3 / 4 人并排显示等宽浮雕玩家卡，4 行滚动网格分别为 6 / 4 / 3 列，1–4 人统一 `124×124` 头像格），静态缩略图采用 256×256 高清渲染，每位玩家拥有独立 512×512 透明背景实时动画预览（主体朝向固定 −21.64°，头部水平朝向跟随身体）、围巾色立体渐变顶栏与选中高亮、以及独立确认按钮。未选中头像保持原亮度；`prefer.txt` 中未解锁的官方厨师保留网格占位并显示深青锁定遮罩与“未解锁”，不加载头像且不可选择。
- **每玩家独立换帽与联机同步**：同一厨师可按本地玩家分别佩戴不同帽子（按切菜/交互键或面板按钮切换），选择保存在 `[PlayerHats]` 中且不改写 `prefer.txt`。联机时（双方协议和资源格式兼容）会同步玩家的帽子覆盖以及当前厨师与联机替代官方厨师的 `prefer.txt` 解析结果。
- **自定义默认厨师与 `prefer.txt` 热刷新**：支持将额外厨师排在 `prefer.txt` 首位作为默认厨师，联机替代官方厨师单独解析。每 5 秒自动检测 `prefer.txt` 变更，即时更新网格顺序并仅重绘受影响的小图。
- **街机大厅与世界地图换厨师**：在街机大厅点击任意本地玩家名字栏选择 **切换厨师** 即可唤出同一网格（独立实现，不依赖 HostUtilities）；在世界地图暂停界面通过原版 **更换厨师** 按钮进入。
- **ModelTest 粒子兼容**：切换厨师后自动补挂 ModelTest 粒子，并通过每渲染器独立材质隔离防止误毁共享预制体材质。
- **12 语种界面**：警告弹窗、厨师网格与街机大厅按钮实时跟随游戏当前语言，完整支持《胡闹厨房 2》全部 12 种内置语言。

## 安装、升级与回退

### 安装

1. 为 Windows Steam x86 版《胡闹厨房 2》安装 **BepInEx 5 x86**：从 [GitHub](https://github.com/BepInEx/BepInEx/releases) 或 [百度网盘](https://pan.baidu.com/s/1G81rpJNwVsJplJi6fD2jPA?pwd=lobe) 下载 x86 版本，解压并将下图选中的三项拷贝至游戏根目录。

   ![](assets/bepinex.png)
   [查看原图](assets/bepinex.png)

2. 从本仓库 [Releases](../../releases) 下载 `DIYChefFastInit.dll`，在游戏目录下创建 `BepInEx/plugins/OC2DIYChef/` 并将 DLL 放入其中。

### 升级

1. 关闭游戏。
2. 将现有的 `OC2DIYChef.dll` 或 `DIYChefFastInit.dll` 备份到 `BepInEx/plugins/` **目录之外**（切勿在 `BepInEx/plugins/` 中同时保留两个相同 GUID 的 DLL）。
3. 将新的 `DIYChefFastInit.dll` 放入 `BepInEx/plugins/OC2DIYChef/`，保留旁边的 `Resources/`、`prefer.txt` 与 `official-all.txt`。

### 回退与清理缓存

关闭游戏并恢复此前备份的 DLL（或删除 `DIYChefFastInit.dll`）即可回退。磁盘缓存位于 `BepInEx/cache/DIYChefFastInit/`，关闭游戏后可随时删除该目录以清理旧缓存，下次使用时会自动重建。请始终保留 `Resources/` 中的原始厨师资源。

## 使用指南

### 隐藏、排序与默认厨师（`prefer.txt`）

- 将 `OC2DIYChef/official-all.txt` 原地复制为 `OC2DIYChef/prefer.txt`（也兼容 `prefer.txt.txt`），删除不想使用的厨师名并按喜好排序即可。以 `#` 或 `//` 开头的行会被忽略。

  ![](assets/chef_name.png)
  [查看原图](assets/chef_name.png)

  *官方厨师名对照表由糯米糍整理。*

- **默认厨师与联机替代外观**：
  - `prefer.txt` 中**第一个有效且可用的厨师**是你的**默认厨师**（可以是额外厨师），进入游戏或添加本地玩家时会自动选用。
  - **联机替代官方厨师**（用于对方未安装该额外厨师时显示）取 `prefer.txt` 中**第一个已解锁的官方厨师**；若列表中没有任何可用官方厨师，会弹出“默认厨师不可用”并使用 `Chef_Snowman` 作为联机替代外观（不会把它强行插入有效的纯额外厨师可选列表）。
- **未解锁厨师**：本模组不会修改关卡或 DLC 厨师的解锁状态。`prefer.txt` 中未解锁的官方厨师会保留在原网格位置并显示“未解锁”（不可选、不加载头像）。即使你隐藏了某个官方厨师，其他玩家选用它时仍会正常显示。
- **自动热刷新**：每 5 秒检查一次 `prefer.txt`，修改顺序或默认帽子后自动刷新网格，仅重新生成受影响的小图。

### 添加额外厨师与帽子

- **额外厨师**：将厨师资源文件夹拷贝到 `OC2DIYChef/Resources/`，并把文件夹名写入 `prefer.txt`；未写入 `prefer.txt` 的额外厨师不会被加载。部分三代厨师资源见 [百度网盘](https://pan.baidu.com/s/1EWneQ8k8-P0v49UKs5UpRg?pwd=iu9i)。
- **默认帽子（`HAT=xxx`）**：在 `prefer.txt` 的厨师名后以空格或制表符分隔添加 `HAT=<帽子名>`。内置帽子包括 `None`（不戴）、`Santa`（圣诞帽，别名 `Festive`）、`Fancy`（厨师帽）与 `Baseballcap`（篝火帽，别名 `Baseball`）。
- **额外帽子**：将帽子文件夹拷贝到 `OC2DIYChef/Resources/HATS/`，帽子名即文件夹名。
- **联机互相显示规则**：
  - **测试分支默认自动分享**。进入 Steam 房间和确认选人后，支持相同协议的玩家会尝试匹配和获取外观。浏览和取消不发布预览。没有可用来源时继续显示官方替代。真实多机互通仍待测试。
  - **首次更新许可引导与隐私控制**：首次升级进入主菜单后会弹出原生风格的「联机外观共享协议与指引」弹窗（默认关闭上传开关），供玩家主动选择是否默认向同房玩家共享公开外观并说明私有用法；完成确认前绝不会上传任何外观包。之后仍可随时在设置面板或厨师网格顶部一键开关全局 `[Network] ShareAppearances`，或在厨师网格详情区一键将特定 DIY 厨师或 DIY 帽子设为**私有**（自动原位写入 `prefer.txt` 的厨师行尾 `PRIVATE` 或独立行 `PRIVATE_HAT=<帽子名>`，支持手动编辑热刷新）。设为私有或关闭全局分享后，本机绝不向他人上传或中继转发对应文件包（若对方本地原本就装了同款则仍可按指纹匹配显示）。
  - **建议全员升级**。使用旧 1024 资源格式的测试版与当前版本无法同步 DIY 厨师和帽子，即使安装了相同资源也一样。
  - 联机包和本机 DXT 缓存共用 2 GiB，优先清理最久未使用的 DXT 贴图。配置 [Network] MaxUploadKiBps 默认 1024，范围 32 到 8192，所有上传共享限额。
  - 帽子同步规则（收到对方兼容的已确认外观后）：其他玩家按对方上报的帽子与 `prefer.txt` 解析结果显示，不再套用本机 `prefer.txt`。若对方所选额外厨师在本机缺失，则渲染对方的联机替代官方厨师并佩戴对方 `prefer.txt` 为该替代厨师配置的帽子（忽略其槽位换帽覆盖）。若同步来的槽位帽子在本机缺失，先尝试回退到对方上报的该厨师 `prefer.txt` 默认帽，仍不可用时显示游戏默认帽子状态。

### 厨师网格、换帽与大厅/地图入口

- **选人与确认**：鼠标悬停即可切换选中、单击确认；键盘/手柄各玩家独立移动并按确认键（再次按确认可重新编辑自己的选择）。仅 **P1** 可通过左上角返回键或松开 `Esc` / 手柄返回键取消，取消后恢复所有参与本地玩家的初始厨师与帽子。手柄与分屏键盘提示跟随实际键位映射；非分屏键盘确认/返回固定显示 `Enter` / `Esc`，换帽键提示始终跟随实际映射。
- **独立换帽**：按面板显示的切菜/交互键或点击帽子左右箭头循环换帽，点击帽子名恢复 `prefer.txt` 默认值；确认后保存至 `[PlayerHats]`，取消则还原。
- **街机大厅与世界地图**：在街机大厅准备/选图/匹配界面点击任意本地玩家名字栏并选择 **切换厨师**，可一起编辑所有本地玩家；在世界地图暂停界面直接点击原版 **更换厨师** 按钮。远端玩家不受影响。
- **大厅上下键快捷切人**：在 `prefer.txt` 中加入 `LOBBYSWITCHCHEF=TRUE` 后，在大厅中只要厨师网格处于关闭状态即可用上下方向快捷切换厨师（网格打开或关闭过渡期间自动暂停）。

### 提示消息

| 弹窗提示 | 原因 |
| --- | --- |
| `默认厨师不可用` | `prefer.txt` 中没有已解锁的官方厨师可作联机替代外观，将改用 `Chef_Snowman`。 |
| `缺失 INFO 文件: <目录>` | `Resources/` 下对应额外厨师文件夹缺少 `INFO` 文件。 |
| `缺失主贴图: <目录>` | 对应额外厨师文件夹缺少 `t_Head.png` 或 `m_Head.txt`。 |
| 名称冲突 | 自定义目录与官方厨师同名。给目录改名并同步更新偏好。 |
| `帽子不可用: <帽子名>` | `prefer.txt` 中的 `HAT=` 值不匹配任何内置或已安装的额外帽子（已清空回默认）。 |

## 配置说明

配置文件位于 `BepInEx/config/dev.gua.overcooked.diychef.cfg`，公开配置项支持 **OC2ModSettings** 与 **BepInEx ConfigurationManager (F1)** 的 12 语种显示。

| 节 / 配置项 | 默认值 | 说明 |
| --- | --- | --- |
| `[ChefSelection] GridEnabled` | `true` | 开关横排并行厨师网格（同时控制街机大厅与世界地图入口）；设为 `false` 恢复原版轮播选择。 |
| `[ChefSelection] SinglePlayerDensity` | `Comfortable` | 单人厨师网格密度：`Comfortable`（宽松 9×6，124px 统一格）或 `Compact`（紧凑 10×7，同屏显示更多厨师）。 |
| `[Network] ShareAppearances` | `false` | 全局开关（首次进主菜单弹窗确认后生效）：开启时向同房间玩家共享公开的 DIY 厨师与帽子文件包；关闭后不向他人上传或中继（`PRIVATE` 项始终不上传；对方本地已装同款时仍可匹配显示）。也可在厨师网格顶部一键切换。 |
| `[Network] MaxUploadKiBps` | `1024`（`32–8192`） | 联机共享外观时的总上传限速（KiB/s），所有上传共用此上限，下次进入房间时生效。 |
| `[Loading] Diagnostics` | `false` | （设置面板中隐藏，需直接编辑 `.cfg`）开启后记录帧耗时 P95/最大值、Windows 进程内存、缓存统计与首个相机渲染延迟。 |
| `[PlayerHats] Player<N>Split<S>` | `@default` | （设置面板中隐藏，由界面自动维护）各本地输入槽位保存的帽子选择（`@default` 遵循 `prefer.txt`，`None` 不戴帽，或任意内置/额外帽子名）。 |

## 已知边界与排障

- **首次缓存生成与手动清理**：首次使用某个额外厨师、帽子或小图时会生成磁盘缓存，随后在后台执行 LZ4HC 无损压缩。已删除或改名资源遗留的旧缓存不会自动清理；关闭游戏后删除 `BepInEx/cache/DIYChefFastInit/` 即可安全释放空间。
- **测试分支**支持超过 255 名 DIY 厨师。新版通过 Steam 房间按内容匹配已安装资源，包含未启用目录。旧版和原版玩家看到官方替代。第三方管理器仍可能限制重复 ID。
- **会话级失败锁存**：若某个厨师/帽子加载失败，或网格因异常退回原版菜单，请修复对应资源后重启游戏重试。
- **反馈问题**：请附上 `BepInEx/LogOutput.log`；排查卡顿或内存问题时，请先临时开启 `[Loading] Diagnostics = true` 复现。

## 相关文档与声明

- [自制厨师与帽子指南](docs/authoring_CN.md) — 制作额外厨师与额外帽子的模型、贴图、材质与 `INFO` 规范
- [发布说明](docs/releases/) — 各版本 12 语种发布说明
- [第三方声明](THIRD_PARTY_NOTICES.md) — 内置 LZ4 1.9.4 动态库署名与校验和
- 开发者文档：[开发与构建](docs/development.md) · [子系统架构](docs/architecture.md) · [日志与排查](docs/diagnostics.md) · [回归测试](tests/README.md)

基于 [gua248 的 Overcooked2-DIYChef](https://github.com/gua248/Overcooked2-DIYChef) 开发。社区第三方模组，与 Team17 无关。
