$ErrorActionPreference = 'Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try {
[void](New-Item -ItemType Directory -Path lib -Force)
$lib=Join-Path (Get-Location) 'lib'
foreach($item in @(@('https://storage.googleapis.com/downloads.webmproject.org/releases/webp/libwebp-1.6.0.tar.gz','libwebp-1.6.0.tar.gz'),@('https://github.com/facebook/zstd/releases/download/v1.5.7/zstd-1.5.7.tar.gz','zstd-1.5.7.tar.gz'))){
 $target=Join-Path $lib $item[1]
 if (!(Test-Path -LiteralPath $target)) { Invoke-WebRequest -UseBasicParsing -Uri $item[0] -OutFile $target -TimeoutSec 45 }
 $expected = if ($item[1].StartsWith('libwebp')) { 'E4AB7009BF0629FD11982D4C2AA83964CF244CFFBA7347ECD39019A9E38C4564' } else { 'EB33E51F49A15E023950CD7825CA74A4A2B43DB8354825AC24FC1B7EE09E6FA3' }
 if ((Get-FileHash -LiteralPath $target).Hash -ne $expected) { throw "Source archive checksum mismatch: $target" }
}
$vs = & "${env:ProgramFiles(x86)}/Microsoft Visual Studio/Installer/vswhere.exe" -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
$cmake = Join-Path $vs 'Common7/IDE/CommonExtensions/Microsoft/CMake/CMake/bin/cmake.exe'
function Build-Codec([string]$Source,[string]$Target,[string]$Name,[string[]]$Options){
 & $cmake -G "Visual Studio 17 2022" -A Win32 -S $Source -B $Target -DCMAKE_POLICY_DEFAULT_CMP0091=NEW -DCMAKE_MSVC_RUNTIME_LIBRARY=MultiThreaded @Options
 if ($LASTEXITCODE) { throw 'configure failed' }
 & $cmake --build $Target --config Release --target $Name --parallel 4
 if ($LASTEXITCODE) { throw 'native build failed' }
}
tar -xf lib/libwebp-1.6.0.tar.gz -C lib
if ($LASTEXITCODE) { throw 'WebP extraction failed' }
tar -xf lib/zstd-1.5.7.tar.gz -C lib
if ($LASTEXITCODE) { throw 'Zstd extraction failed' }
Build-Codec 'lib/libwebp-1.6.0' 'lib/build-webp' 'webp' @('-DBUILD_SHARED_LIBS=OFF','-DWEBP_BUILD_ANIM_UTILS=OFF','-DWEBP_BUILD_CWEBP=OFF','-DWEBP_BUILD_DWEBP=OFF','-DWEBP_BUILD_GIF2WEBP=OFF','-DWEBP_BUILD_IMG2WEBP=OFF','-DWEBP_BUILD_VWEBP=OFF','-DWEBP_BUILD_WEBPINFO=OFF','-DWEBP_BUILD_WEBPMUX=OFF','-DWEBP_BUILD_EXTRAS=OFF','-DWEBP_BUILD_LIBWEBPMUX=OFF')
Build-Codec 'lib/zstd-1.5.7/build/cmake' 'lib/build-zstd' 'libzstd_static' @('-DZSTD_BUILD_PROGRAMS=OFF','-DZSTD_BUILD_SHARED=OFF','-DZSTD_BUILD_TESTS=OFF','-DZSTD_USE_STATIC_RUNTIME=ON')

Build-Codec 'tools/native' 'lib/build-codec' 'ChefCodec' @()
Copy-Item -LiteralPath 'lib/build-codec/Release/ChefCodec.dll' -Destination 'lib/ChefCodec-x86.dll'
Get-FileHash -LiteralPath lib/ChefCodec-x86.dll
} finally { Pop-Location }
