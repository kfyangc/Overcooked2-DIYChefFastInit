# 厨房暖暖 快速载入 / DIYChef FastInit

[English](README.md)

**当前版本：2.5.0** · [发布说明](docs/releases/2.5.0.md)

网格高清区显示透明背景的实时动画厨师，主体朝向固定为 −21.64°，头部水平朝向跟随身体。小图按 `prefer.txt` 中的默认帽子显示；文件每 5 秒检查一次，修改厨师顺序或默认帽子后自动刷新网格和相应小图。小图生成期间显示加载动画。

按一次当前玩家的“切菜／交互”键即可顺序换帽，具体按键显示在面板中；也可用帽子左右按钮切换，点击帽子名称恢复 `prefer.txt` 默认值。同一厨师可按玩家分别戴不同帽子，确认后保留，取消恢复原选择。

帽子选择保存在 BepInEx 配置的 `[PlayerHats]` 中，不修改 `prefer.txt`。联网同步帽子需要房主和客户端使用相同版本。每个客户端还会上报 `prefer.txt` 对其当前渲染厨师和默认厨师的帽子解析结果：对方选择的额外厨师本机没有时，会渲染对方的默认厨师，并按对方 prefer.txt 中默认厨师的帽子显示；同步来的帽子本机缺少资源时显示游戏默认帽子状态。角度设置和 `UnselectedDimOpacity` 已移除，旧值不再生效；未选中头像保持原亮度。

网格菜单通过 BepInEx 配置项 `[ChefSelection] GridEnabled` 开关，默认开启；2.5.0 起移除了主菜单“厨师”页的“网格菜单：开／关”按钮。设为 `false` 后使用原版厨师选择方式，并隐藏大厅的网格入口。

本项目基于 [gua248 的 Overcooked2-DIYChef](https://github.com/gua248/Overcooked2-DIYChef)（《胡闹厨房 2》厨师外观模组，厨房暖暖），优化额外厨师和帽子的加载流程，减少安装大量资源时的启动等待，并加快已缓存资源的再次载入。原有厨师资源、`prefer.txt` 和 BepInEx 配置可以继续使用。

## 优化内容

- **按需加载**：启动时登记资源信息，实际使用厨师或帽子时再加载模型与纹理。
- **内存复用**：缓存最近使用的资源，按预算回收闲置资源，减少重复创建。
- **磁盘缓存**：保存处理后的网格和纹理，重启游戏或资源被内存缓存回收后也能复用；源文件变化时自动重建。
- **无损纹理压缩**：使用 LZ4HC 在后台压缩纹理缓存，保持像素、画质和 mipmap 不变，减少缓存占用。
- **ModelTest 粒子兼容**：切换厨师后自动补挂粒子特效；无需修改 ModelTest DLL，未安装时不启用。
- **自定义默认厨师**：允许将自定义厨师排在首位，进入游戏或添加本地玩家时自动选用；联机替代外观单独选择。此功能未经游戏内测试，联机表现尚未验证。
- **厨师网格选择**：最多四位本地玩家在同一横排独立操作，各自拥有四行滚动网格、下方动态预览和信息、右下确认按钮。未选中头像保持原亮度，选中项使用玩家围巾色背景及外延边框；单人显示 15 列。悬停选中，单击确认，再按自己的确认键可重新编辑；左下返回仅 P1 可用。键盘与 Xbox／PS／Switch 提示跟随实际映射。采用铺满宽度的蓝色餐具背景，玩家状态文字为黑色并纵向居中。详见 [厨师网格说明](docs/CHEF_GRID.md)。

## 安装与升级

当前版本按 Windows Steam x86 环境构建和验证，需要安装 BepInEx 5 x86。

退出游戏后，将原插件 DLL 备份到 `BepInEx/plugins` 目录之外，再把 **`DIYChefFastInit.dll`** 放入原插件目录，保留旁边的 `Resources`、`prefer.txt` 等文件。插件 ID 和配置文件名保持不变。

磁盘缓存保存在 **`BepInEx/cache/DIYChefFastInit`**。首次使用仍需生成缓存，后续载入可复用；删除缓存后会自动重新生成。原始厨师资源仍需保留。

2.2.0.21 将头像改为二进制像素缓存并后台无损压缩，旧 PNG 首次使用时自动迁移。源码已按功能分目录；格式说明、实测和取舍见 [缓存格式调研](docs/CACHE_FORMATS.md)。

构建方法、缓存配置和诊断方式见 [加载与构建说明](docs/LOADING.md)，第三方组件见 [第三方声明](docs/THIRD_PARTY_NOTICES.md)。

---

# 胡闹厨房2 - 厨师外观模组

## 安装

1. 为 Windows Steam x86 版游戏安装 BepInEx 5 x86：

   Steam 端安装 x86 版本（[GitHub](https://github.com/BepInEx/BepInEx/releases) 或 [百度网盘链接](https://pan.baidu.com/s/1G81rpJNwVsJplJi6fD2jPA?pwd=lobe)）

   解压后拷贝到游戏根目录下（下图中选中的三项）

   ![BepInEx 解压后选中的三项](assets/bepinex.png)

2. 从本仓库的 [Releases](../../releases) 下载 `DIYChefFastInit.dll`，在游戏目录下创建 `BepInEx/plugins/OC2DIYChef` 文件夹，将 DLL 放入其中。升级时，将旧的 `OC2DIYChef.dll` 或 `DIYChefFastInit.dll` 备份到 `BepInEx/plugins` 目录之外，再安装新 DLL，保留原有的 `Resources` 和 `prefer.txt`。

> ### 编译
>
> 安装 .NET SDK，先运行 `./tools/Fetch-Lz4.ps1`，再运行 `dotnet build -c Release "-p:GameDir=<游戏安装目录>"`。项目直接引用游戏的 Managed 和 BepInEx 程序集，生成 `bin/Release/DIYChefFastInit.dll`。
>
> 当前构建面向 Steam x86 版游戏，目标框架为 .NET Framework 3.5。配置、缓存与验证方式见 [加载与构建说明](docs/LOADING.md)。


## 使用

### 隐藏部分厨师

- 将 `OC2DIYChef/official-all.txt` 原地复制一份并重命名为 `prefer.txt`，然后编辑 `prefer.txt`，删去不想使用的厨师的名字。厨师名对应见下图。

  ![厨师名对照表](assets/chef_name.png)

  <div align="right" style="font-size:14pt;font-weight:bold">由糯米糍整理</div>
  
- 可以在 `prefer.txt` 中对厨师排序，其中第一个有效且可用的厨师是默认厨师，可以是额外厨师。每次进入游戏或添加本地玩家时会自动选用默认厨师。
- 联机时，无法显示你所选额外厨师的玩家会看到 `prefer.txt` 中第一个已解锁的官方厨师；如果列表没有可用的官方厨师，会弹出“默认厨师不可用”，并使用 `Chef_Snowman` 作为联机替代外观。

- 此 MOD 不会修改厨师的解锁状态，包括需要通过关卡或 DLC 解锁的厨师。
- `prefer.txt` 中未解锁的官方厨师保留原有网格位置，仅显示“未解锁”，不能选择，也不加载缩略图。

- 其他玩家仍会正常显示其选择的厨师，即使你隐藏了该厨师。

### 添加额外厨师

- 将厨师资源文件夹拷贝到 `OC2DIYChef/Resources` 文件夹中，并将厨师资源文件夹名添加到 `prefer.txt` 中即可。
- 在资源文件夹中但未添加到 `prefer.txt` 的额外厨师不会被加载。
- 额外厨师可以作为默认厨师，将其放在 `prefer.txt` 的首位即可。纯额外厨师列表不会因为联机替代外观而自动加入雪人供切换。
- 额外厨师的联机互相显示规则为：当主机安装了此 MOD 且两个玩家都添加了某一个额外厨师时，互相显示该额外厨师；否则显示上述官方联机替代外观。
- 部分三代厨师资源：[链接](https://pan.baidu.com/s/1EWneQ8k8-P0v49UKs5UpRg?pwd=iu9i)。


### 替换帽子

在 `prefer.txt` 的每个厨师后面可以（用空格隔开）添加 `HAT=xxx` 用来指定该厨师的帽子样式，可选的有 `None`（不戴）, `Santa`（圣诞）, `Fancy`（厨师帽）, `Baseballcap`（篝火）。

### 添加额外帽子

- 将帽子资源文件夹拷贝到 `OC2DIYChef/Resources/HATS` 文件夹中即可，帽子名为帽子资源文件夹名。

### 街机大厅／世界地图换厨师

街机大厅选图／匹配界面中，点击任一本地玩家名字栏，再选“切换厨师”，一起显示全部本地玩家；确认后收起菜单并恢复名字栏导航，取消恢复各人原选择。世界地图暂停界面通过原版“更换厨师”按钮打开相同面板；全部确认返回地图，取消保留暂停界面。远端玩家不受编辑影响。

厨师选择功能由本 mod 独立完成，统一使用原版菜单模板、事件和导航。没有 HostUtilities 硬依赖或软依赖，也不检测、注册或调用它；是否安装该插件不改变本功能的实现。无需修改 `prefer.txt`；`[ChefSelection] GridEnabled=false` 会关闭网格。

原有上下键切换仍可通过 `prefer.txt` 中的 `LOBBYSWITCHCHEF=TRUE` 开启，网格打开时暂停。名字菜单的实际显示、鼠标及手柄操作和联机同步仍待游戏内复测。

### 提示消息

- 默认厨师不可用：`prefer.txt` 第一行的厨师必须是已解锁的非额外厨师，否则将设置 Male_Asian 为默认厨师。
- 缺失 INFO 文件：每个额外厨师资源文件夹中必须包含名为 `INFO` 的信息文件。
- 缺失主贴图：每个额外厨师资源文件夹中必须包含名为 `t_Head.png` 的主贴图文件和名为 `m_Head.txt` 的主材质文件。
- ID 冲突：两个额外厨师的 ID 冲突，或 `INFO` 文件中缺少 ID 值定义。



## 自制厨师指南

- 你可以自制厨师外观。每个自制厨师包括其模型、贴图和材质。

- 参考示例资源格式，你至少需要提供：

  - 头部模型 `Head.obj`，主贴图 `t_Head.png` 以及主材质 `m_Head.txt`；
  - 手部张开和抓握模型 `Hand_{Grip/Open}_{L/R}.obj`；
  - `INFO` 文件，其中包含值 `ID=xxx`。额外厨师的 ID 是一个 0 ~ 254 的整数，用作联机消息传递。ID 值 0 ~ 63 预留给三代厨师资源，请选择从 64 开始的值，且最好避开已发布的额外厨师的 ID 值。

  此外还可以提供：

  - 尾巴模型 `Tail.obj`；

  - 固定在头部的部件模型 `Head{1/2}.obj`；

  - 眼部模型 `Eyes.obj`（睁眼），`Eyes2_Blinks.obj`（闭眼），`Eyebrows.obj`（眉毛）；

  - 身体各部分模型 `Body_Body.obj`, `Body_Top.obj`, `Body_NeckTie.obj`, `Body_Tail.obj`, `Body_Bottom.obj`，以及身体贴图和材质 `t_Body.png`, `m_Body.txt`；

    > - Body_Body 会根据顶点高度按不同权重绑定骨骼，动画效果类似弹簧；其余身体部分绑定单个骨骼。
    > - 身体贴图中全透明的部分会替换为厨师颜色（蓝 / 红 / 绿 / 黄）。
    > - 当且仅当提供 Body_Body 时会删除原本的身体。有需要时你可以提供一个空的 Body_Body。
    > - Tail 在厨师背上背包时会隐藏，Body_Tail 不会。
    > - 所有 Body_xxx 在厨师进入大炮时会隐藏。

  - 载具模型 `Wheelchair.obj`；

  - 刀模型 `Knife.obj`；

  - 各模型的单独贴图 / 材质文件（文件名前缀 `t_` / `m_`，无单独贴图 / 材质的模型使用主贴图 / 材质）；

    > - 例如 Body_Top 会依次尝试寻找贴图文件 t_Body_Top，t_Body，t_Head。
    >
    > - 材质参数说明：
    >   `_Brightness_Intensity`：身体部分可用，总光照强度；
    >   `_Metallic`：金属度；
    >   `_RimIntensity`：边缘光强度；
    >   `_RimPower`：边缘光衰减；
    >   `_Roughness`：平滑度，值越大代表越平滑。

  - `INFO` 文件中可以添加 `BODY=xxx` 来使用不同的身体模型，例如 `BODY=Chef_Snowman`。

- 你可以自制帽子。需要提供帽子模型、贴图和材质 `HatName.obj`, `t_HatName.png`, `m_HatName.txt`，放在文件夹 `HatName` 中。不要使用以下帽子名：`None, Santa, Festive, Baseballcap, Baseball, Fancy`。

  

## 更新

#### v2.2.0

**测试状态：新增的自定义默认厨师功能未经游戏内测试，联机表现尚未验证。**

- 允许额外厨师作为默认厨师，启动和添加本地玩家时同步设置额外厨师 ID。
- 联机替代外观取 `prefer.txt` 中第一个已解锁的官方厨师；没有可用的官方厨师时提示“默认厨师不可用”，并使用 `Chef_Snowman`。

#### v2.1.0

- 自动补挂 ModelTest 粒子特效，覆盖首次载入和切换回已缓存厨师。
- 检测插件 ID 中的 `modeltest` 字符串，忽略大小写；接口不兼容时停用补挂并提示一次。
- 修复厨师实例销毁时误回收外部共享粒子材质的问题，保留预制体及其他厨师仍在使用的材质。
- 无需修改 ModelTest DLL，可继续沿用现有资源、配置和缓存。

#### v2.0.0

- 按需加载额外厨师，使用有预算限制的内存缓存及持久化网格、纹理缓存。
- 在后台使用 LZ4HC 无损压缩纹理缓存。
- 插件构建产物改为 `DIYChefFastInit.dll`，沿用原有插件 ID、资源目录结构和配置。

#### v1.3

- 支持 Steam Beta 版和 Epic 版。

#### v1.2

- 支持替换刀模型。
- 修复了默认厨师使用自制帽子时第一次不显示的 bug。
- 降低了关卡结算界面的光照。
- 修复了 Body_Body 加载过慢的问题。

#### v1.1

- 支持自制厨师身体等更多部分。

- 支持自制帽子，支持在 UI 界面使用各种帽子。

- 增加模型加载进度显示。

- 修复了厨师被车撞后的淡出效果。

- 修复了原始厨师模型上的一个顶点权重错误。

  ![顶点权重错误示例](assets/meshbug.png)

- 兼容配置文件名 `prefer.txt.txt`。
