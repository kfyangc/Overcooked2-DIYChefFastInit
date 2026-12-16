# 第三方组件

OC2DIYChef 嵌入 LZ4 1.9.4 官方 Windows x86 动态库，用于纹理缓存的无损 LZ4HC 编码与 LZ4 解码。库的许可证完整保存在 [third_party/lz4/LICENSE](third_party/lz4/LICENSE)，同时嵌入发布 DLL，并在释放原生库时写入缓存 native 目录的 LZ4-LICENSE.txt。

- 官方源码：https://github.com/lz4/lz4/tree/v1.9.4
- 官方发布包：https://github.com/lz4/lz4/releases/download/v1.9.4/lz4_win32_v1_9_4.zip
- 发布包 SHA-256：C0321A555F522DF4FAD8D24FA6C53B4A8B65EAEBC00D40FB913803BC5D646282
- 原生 DLL SHA-256：803075F5021D5A1EB0B7FA75C6BB1675DDB01F1F4FC99F6E118A62F2B594C6C2

下载脚本为 tools/Fetch-Lz4.ps1。原生二进制作为构建依赖缓存在 lib 中，未提交到源码仓库。

## 外观编解码

[构建脚本](tools/Build-ChefCodec.ps1)校验源包 SHA-256，使用 MSVC Win32 将以下组件静态链接至 ChefCodec。完整许可随原生模块嵌入并释放至同一目录。

- [libwebp 1.6.0](https://storage.googleapis.com/downloads.webmproject.org/releases/webp/libwebp-1.6.0.tar.gz) 使用源码包的 COPYING，版权归 Google Inc. 所有。
- [Zstandard 1.5.7](https://github.com/facebook/zstd/releases/download/v1.5.7/zstd-1.5.7.tar.gz) 使用源码包的 BSD LICENSE，版权归 Meta Platforms, Inc. 及其关联方所有。
- [rgbcx 1.13](https://github.com/richgel999/bc7enc_rdo/tree/b9438627eef73a1157e84201b6fa6eb2ffd6d9f0) 使用 [MIT 许可](third_party/rgbcx/LICENSE)，版权归 Richard Geldreich, Jr. 所有。
