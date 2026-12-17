# 厨师贴图的 DXT 编码对照

2026-12-17 · 在 48 张 2048 × 2048 厨师原图上测量 WebP Q95 再压缩的误差。41 张不透明图用 DXT1，7 张含透明度的图用 DXT5。所有测试均离线进行。

后续的 [完整 Mipmap 与实机验证](mip-validation.md) 覆盖 Win32 编码、整名厨师热加载、Unity 上传和原生着色器渲染，另列两张手部贴图的缩小层透明度问题。

## 复现

在仓库根目录使用 Windows、Visual Studio 2022 C++ 工具链（含 CMake）、uv 和 Python 3.12。构建脚本把固定提交的编码器源码放入被忽略的 `artifacts/dxt-encoders/vendor`，按 SHA-256 核验后编译独立的 x64 和 Win32 程序。插件不依赖这些工具。

```powershell
$tools = "tools/research/appearance-quality/dxt"
& "$tools/Build-DxtBench.ps1"
uv run --python 3.12 "$tools/bench.py" "<Resources 目录>" --arch x64 --jobs 4
uv run --python 3.12 "$tools/bench.py" "<Resources 目录>" --arch Win32 --jobs 4
```

默认写入 `artifacts/dxt-encoders/x64.csv` 和 `Win32.csv`。每张图每个档位一行，`id` 对应有 INFO 的厨师目录下所有 `t_*.png` 路径排序后的下标，从 0 开始，在筛选分辨率前分配。两次运行间保持样本目录不变。用 `--jobs 1` 可减小并发对计时的影响。

## 口径

- 每张原图用 Pillow 13.0.0 编为 WebP Q95（method 4，alpha_quality 100）。检查解码前后 Alpha 一致，所有编码器共享同一份 RGBA 输入。
- [stb_dxt](https://github.com/nothings/stb/blob/21866938dc8288aec83f31bb02e655a0d3847cd7/stb_dxt.h) 使用普通和 HIGHQUAL 两档。[rgbcx](https://github.com/richgel999/bc7enc_rdo/tree/b9438627eef73a1157e84201b6fa6eb2ffd6d9f0) 使用 4、10、18 档，不允许把黑色映射为透明，DXT5 使用高质量 Alpha 搜索。
- [ICBC](https://github.com/castano/icbc/blob/f06e053377feaaa1fe6d433459f625622f8081d9/icbc.h) 使用 SSE2、等权 RGB、8 和 9 档。初测 9 档启用三色模式时有不透明图出现透明像素，正式对比关闭三色模式。该版 BC3 入口没有实现，透明图用 ICBC 编码颜色块，rgbcx 编码 BC4 透明通道。[ISPC](https://pypi.org/project/ispc-texcomp/1.0.1/) 沿用上一轮的 x64 Python 绑定。
- 输出均用 Pillow 的同一 BC 解码器读取。与原始 PNG 分别缩到 128、512、1024，使用 Lanczos，在黑白两种底色合成后计算 RGB 均方误差。各图等权，先平均误差再换算 PSNR，越高越接近原图。`worst` 取不重叠的 32 × 32 格子中最大的平均绝对误差，与阶段 0 的滑动窗口口径有差别。透明度误差在 2048 原尺寸上检查。
- 每张图每档计时一次，七个 C++ 档位按样本轮换先后顺序。表中为跨图片的中位数。仅计基础层编码，包含分块和输入转换，排除进程启动、管道传输、WebP、指标计算、Mipmap 和 Unity 上传。ISPC 单独计 Python 绑定调用。Win32 使用 32 位原生编码器和 64 位分析脚本。两者都没有启动游戏。

## 对比结果

Windows 上用 MSVC 19.44 Release 构建。4 个进程并行处理不同图片。每个架构的每个档位都有 48 条记录。共同的七个档位在两个架构上逐图核对了 512 视图的均方误差，结果一致。表中时间单位为毫秒，PSNR 单位为 dB。

| 编码器 | Win32 中位 | x64 中位 | 128 | 512 | 1024 | 512 最差局部 MAE | Alpha 变化像素数 |
|---|---:|---:|---:|---:|---:|---:|---:|
| ISPC | — | 27.19 | 43.87 | 42.68 | 41.87 | 3.55 | 16,512 |
| stb_dxt 普通 | 47.89 | 35.55 | 51.52 | 48.55 | 46.51 | 1.57 | 16,512 |
| stb_dxt HQ | 51.71 | 37.68 | 51.53 | 48.57 | 46.50 | 1.53 | 16,512 |
| rgbcx 4 | 93.44 | 67.85 | 51.53 | 48.61 | 46.55 | 1.54 | 192 |
| rgbcx 10 | 506.79 | 410.92 | 51.52 | 48.94 | 46.84 | 1.42 | 192 |
| rgbcx 18 | 3192.71 | 2309.95 | 51.55 | 49.00 | 46.87 | 1.41 | 192 |
| ICBC 8 + rgbcx Alpha | 340.15 | 311.90 | 50.02 | 47.43 | 45.66 | 1.54 | 192 |
| ICBC 9 + rgbcx Alpha | 1199.90 | 1042.32 | 50.31 | 47.95 | 46.09 | 1.51 | 192 |

所有档位都保持了 41 张不透明图的 Alpha。表中变化仅来自 7 张含透明度的贴图，最大绝对偏差均为 2/255。变化像素数说明误差范围，无法单独推断边缘在游戏中是否可见。

同一批贴图在上一轮 x64 实验中的 512 视图基准为 1024 WebP Q95 解码至 RGBA32 的 46.08 dB，以及 2048 WebP Q95 转 BC7 Fast 的 50.06 dB。上一轮 ISPC 的 48 个均方误差与本轮逐图一致。rgbcx 4 在这一视图下 48 张全部优于 ISPC，41 张优于 1024 基准。不同编码器对颜色和透明度的影响不同，实际着色器、GPU 解码和 Mipmap 效果仍待实机验证。

## 选型建议

- **单一编码库**　优先试验 rgbcx 4。比 10 档少约 413 ms 的 Win32 中位编码耗时，512 视图只差 0.33 dB。2048 含完整 Mipmap 的理论占用为 DXT1 约 2.67 MiB、DXT5 约 5.33 MiB，档位不改变体积。
- **首次转换速度优先**　不透明图用 stb_dxt HQ，含透明度的图用 rgbcx 4。按两组逐图结果合并，512 视图为 48.57 dB，Win32 中位编码时间约 52 ms。这是对两套已测结果的组合估计，尚未在插件中实现。
- **画质优先**　BC7 Fast 的 512 视图结果仍领先 rgbcx 18 约 1.06 dB。两者的高档编码开销都需要单独评估。当前插件和已确认的 2048 RGBA32 降级规则保持不变。
