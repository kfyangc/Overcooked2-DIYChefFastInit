# 自制厨师与帽子指南

[English Guide](authoring.md) · [返回 README](../README_CN.md)

每个自制厨师或自制帽子均由 Wavefront `.obj` 模型、`.png` 贴图与 `.txt` 材质参数文件组成。

## 制作自制厨师

将厨师文件夹放到 `BepInEx/plugins/OC2DIYChef/Resources/<目录名>/`，并把 `<目录名>` 写入 `prefer.txt` 即可加载。若 `<目录名>` 不以 `Chef_` 开头，内部会自动加上 `Chef_` 前缀。

### 必需文件

- **头部模型**：`Head.obj`
- **主贴图与主材质**：`t_Head.png`、`m_Head.txt`
- **手部模型**：`Hand_Grip_L.obj`、`Hand_Grip_R.obj`、`Hand_Open_L.obj`、`Hand_Open_R.obj`（仅在所选身体模板存在对应 `Hand*` 子节点时应用）
- **`INFO` 文件**：纯文本键值对，至少包含 `ID=<0..254>`：
  - `ID` 为 `0`～`254` 的整数，用于联机消息传递（`255` 为非法值）。
  - `0`～`63` 预留给三代（AYCE）厨师资源；自制厨师请从 `64` 开始取值，并尽量避开已发布厨师的 ID。
  - 可选：`BODY=<官方厨师名>` 指定使用的官方身体模板，例如 `BODY=Chef_Snowman`。

### 可选部件模型

全部 18 个受支持的 `.obj` 部件名及其骨骼绑定：

| 部件 `.obj` | 绑定骨骼 | 说明 |
| --- | --- | --- |
| `Head`、`Head1`、`Head2` | `Head` | `Head1` / `Head2` 为固定在头部的附加部件。 |
| `Eyes`、`Eyes2_Blinks`、`Eyebrows` | `Eyes`、`Eyes2_Blinks`、`Eyebrows` | 睁眼、闭眼与眉毛；静态缩略图会自动剔除 `Eyes2_Blinks`。 |
| `Hand_Grip_L`、`Hand_Grip_R`、`Hand_Open_L`、`Hand_Open_R` | `LeftHand` / `RightHand` | 抓握与张开手部姿势。 |
| `Tail` | `Jnt_Tail` | 背上背包时自动隐藏。 |
| `Body_Body` | `Body_Top` + `Jnt_Body` | 按顶点高度分配双骨骼权重，动画呈弹性弯曲。**当且仅当**提供 `Body_Body.obj` 时会移除原版身体（允许空 `.obj` 用于隐藏原身体）。 |
| `Body_Top`、`Body_NeckTie`、`Body_Tail`、`Body_Bottom` | `Body_Top`、`NeckTie`、`Jnt_Tail`、`Jnt_Body` | 单骨骼身体部件。`Body_Tail` 背背包时不隐藏；所有 `Body_*` 部件进入大炮时都会隐藏。 |
| `Wheelchair` | `Jnt_Wheelchair` | 载具模型。 |
| `Knife` | `HeldItem` | 前端替换 `Knife`，关卡内替换 `Knife` / `Cleaver` / `Hatchet` / `Hammer`（UI 型号不应用）。 |

> - 支持空 `.obj` 文件，可用于隐藏模板的原有部件。
> - 展开顶点数超过 65,535 的网格会自动启用 32 位索引（`IndexFormat.UInt32`）。
> - 身体贴图中完全透明的区域会自动替换为玩家厨师颜色（蓝 / 红 / 绿 / 黄）。

### 贴图与材质回退规则

每个部件均可提供单独的 `t_<部件名>.png` 与 `m_<部件名>.txt`，缺失时按以下顺序回退：

- 非身体部件：`t_<部件名>.png` → `t_Head.png`（`m_` 同理）
- `Body_*` 部件：`t_<部件名>.png` → `t_Body.png` → `t_Head.png`（`m_` 同理）

材质文件每行写 `参数名=浮点值`（英文小数点），通过 `Material.SetFloat` 动态写入：

| 参数 | 说明 |
| --- | --- |
| `_Brightness_Intensity` | 总光照强度（身体部分可用） |
| `_Metallic` | 金属度 |
| `_RimIntensity` | 边缘光强度 |
| `_RimPower` | 边缘光衰减 |
| `_Roughness` | 平滑度（数值越大越平滑） |

## 制作自制帽子

将帽子文件夹放到 `BepInEx/plugins/OC2DIYChef/Resources/HATS/<帽子名>/`，启动与 `prefer.txt` 热刷新时会自动发现。

### 必需文件

- `<帽子名>.obj`（绑定至 `HatBase` 骨骼）
- `t_<帽子名>.png`
- `m_<帽子名>.txt`

### 保留帽子名

自制帽子文件夹请勿使用以下保留名：`None`、`Santa`、`Festive`、`Baseballcap`、`Baseball`、`Fancy`、`@default`。
