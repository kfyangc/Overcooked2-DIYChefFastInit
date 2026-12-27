# 厨房暖暖文档

[玩家介绍](../README.md#简体中文) · [发布记录](releases/) · [制作厨师与帽子](authoring_CN.md) · [Authoring guide](authoring.md)

## 手动安装与升级

使用 MOD 管理器的玩家可以直接在侧栏「厨房暖暖」里整理厨师。手动安装适用于 Windows Steam 版《胡闹厨房 2》。

1. 退出游戏，安装 [BepInEx 5 x86](https://github.com/BepInEx/BepInEx/releases)。将图中选中的三项复制到游戏根目录。
2. 从 [最新正式版](https://github.com/kfyangc/Overcooked2-DIYChefFastInit/releases/latest) 下载 `DIYChefFastInit.zip`，把其中的 `OC2DIYChef-FastInit` 文件夹放入 `BepInEx/plugins/`。
3. 首次使用可以将插件目录里的 `prefer.example.txt` 复制为 `prefer.txt`。已有偏好时保留原文件。如果要从另一个目录迁移旧版厨师，先不要复制示例名单。

![](<../assets/bepinex.png>)
[查看原图](<../assets/bepinex.png>)

**在原目录升级时只需替换插件 DLL。** 退出游戏，将旧的 `OC2DIYChef.dll` 或 `DIYChefFastInit.dll` 备份到 `BepInEx/plugins/` 之外，再把新版 `DIYChefFastInit.dll` 放回原目录。保留 `Resources/` 与 `prefer.txt`，确保插件目录中只有一份暖暖。回退时关闭游戏并换回备份。

## 从另一个目录迁移旧版厨师

如果新版和旧版分开放在 `BepInEx/plugins/` 下，进入主菜单时会提示 **迁移旧版厨师**。先核对弹窗中的路径。找到多份旧数据时，用 **下一个** 切换，只对想导入的那份点 **迁移**。点 **稍后** 或取消会保留原状，下次启动再提示。

- 新版 `prefer.txt` 或 `prefer.txt.txt` 里已有一名启用的厨师，就跳过整次迁移。空文件、注释、停用记录、帽子隐私设置和大厅开关都不算启用的厨师。
- 旧目录可以改名。即使管理器已经移除了旧 DLL，插件仍能根据厨师名单或模型文件识别旧目录。只迁移所选目录里实际存在的文件。
- 厨师、帽子和偏好会导入新版目录，列表立即刷新。相同的模型只保留一份。遇到同名但内容不同的资源，会给迁入的副本加上 `_legacy` 等后缀，同时更新名单里的搭配。
- 原文件保存在 `BepInEx/plugin-backups/OC2DIYChef-…/`。若替换了新版没有启用厨师的 `prefer.txt`，其原件会保存在同一备份目录旁，文件名以 `.prefer.txt` 结尾。其他安装目录和无关文件留在原处。

## 调整单人选人网格

在 **单人网格密度** 中选择头像大小，或修改配置文件中 `[ChefSelection]` 下的 `SinglePlayerDensity`。默认使用标准档。

| 档位 | 列 × 行 | 同屏厨师数 | 配置值 |
| --- | --- | --- | --- |
| 宽松 | 6 × 4 | 24 | `Spacious` |
| 舒适 | 7 × 5 | 35 | `Cozy` |
| 标准 | 9 × 6 | 54 | `Standard` |

旧配置 `Comfortable` 和 `Compact` 会自动转为标准档。此设置只影响单人选人网格。多人布局保持不变，编辑列表的两栏各固定为 5 列 × 6 行。

## 在游戏里编辑厨师列表

在选厨师网格顶部点击 **编辑列表**。左栏是已启用的厨师，中栏是未启用的厨师。两栏都能独立滚动或翻页。鼠标停在头像上可临时预览，点击头像后，右侧会固定显示这位厨师。浏览和预览不会改变玩家选角。

- 在右侧点击 **启用厨师** 或 **停用厨师**。停用时原行会变成 `# DIYChef-OFF` 注释，重新启用时恢复帽子和私有标记。列表会保留最后一位已启用的已解锁官方厨师。
- 在 **已启用** 栏按住头像拖动，橙色格子里的数字表示新位置，松开左键保存。拖到头像区顶部或底部停留可自动滚动，也可以滚动滚轮。按 Esc、点右键或在头像区外松手可取消并回到原来的滚动位置。
- 也可以用 **前移**、**后移** 调整顺序，或点 **设为首位**。星标标出关闭随机模式时的默认厨师。
- 用帽子两侧的箭头切换默认搭配，点击帽子名称可清除指定的帽子。编辑器预览显示厨师的默认搭配，返回选人网格后仍优先使用玩家单独指定的帽子。
- 顶部 **大厅快捷切换** 控制街机大厅的上下键切人，开关变绿表示开启。

每次修改都会写入偏好文件并立即刷新。若提示文件已更改，请核对刷新后的列表再操作。点击返回或按 Esc 回到选人网格。

## 手动整理厨师和帽子

以下路径均相对于 `DIYChefFastInit.dll` 所在目录。自制厨师放在 `Resources/`，帽子放在 `Resources/HATS/`。在 `prefer.txt` 里每行填写一个官方厨师名或自制厨师目录名。官方名称见 [official-all.txt](../official-all.txt)。

- 关闭随机模式时，第一位可用厨师是默认厨师。建议保留一位已解锁的官方厨师，供队友无法显示自制外观时使用。
- 在厨师名后加空格和 `HAT=帽子名` 指定默认帽子。内置选项有 `Fancy`、`Santa`、`Baseballcap` 和 `None`。游戏里点击帽子名称可恢复默认搭配。
- 在厨师行末追加 `PRIVATE` 可将厨师设为私有。在单独一行填写 `PRIVATE_HAT=帽子名` 可将帽子设为私有。联机分享默认关闭，已安装同款的队友仍能看到。
- 以 `#` 或 `//` 开头的行会被忽略。游戏每 5 秒检查一次列表变动。替换模型或贴图后重启游戏。
- 添加 `LOBBYSWITCHCHEF=TRUE` 可在街机大厅用上下键切换厨师。选人网格打开时，该快捷键暂停。

官方厨师名称对照表由糯米糍整理。

![](<../assets/chef_name.png>)
[查看原图](<../assets/chef_name.png>)

## 开发与排查

- [构建和源码目录](development.md) · [架构与运行机制](architecture.md) · [第三方组件及许可](../THIRD_PARTY_NOTICES.md)
- [离线回归](../tests/README.md) · [日志、性能与实机检查](diagnostics.md)

本项目基于 [gua248 的 Overcooked2-DIYChef](https://github.com/gua248/Overcooked2-DIYChef) 开发，属于社区模组，与 Team17 无关。
