param([string]$BuildDir = "artifacts/dxt-encoders")

$ErrorActionPreference = 'Stop'
$project = $PSScriptRoot
$lab = $BuildDir
$vendor = Join-Path $lab 'vendor'
New-Item -ItemType Directory -Force -Path $vendor | Out-Null
$rgbcx = 'richgel999/bc7enc_rdo/b9438627eef73a1157e84201b6fa6eb2ffd6d9f0'
$stb = 'nothings/stb/21866938dc8288aec83f31bb02e655a0d3847cd7'
$icbc = 'castano/icbc/f06e053377feaaa1fe6d433459f625622f8081d9'
$sources = @{
    "$rgbcx/rgbcx.h"        = '111BD4C0211ECA172BEC9D757E2E597A47C4E4731BB122C9E8761DCA85711BBA'
    "$rgbcx/rgbcx.cpp"      = '059243CE8E8E3EC634BC1E3DA3996115AAF36196A8D75A24D3DBB3C8BFE0CA98'
    "$rgbcx/rgbcx_table4.h" = '5051CF4CE17CB1F9D011EF788B7C8D174F2270532DA0514C9F394830BAB72F36'
    "$stb/stb_dxt.h"        = '8F1A6CC3AF7057679A36D32915AFF15894521170BCDF95F47C101FDBB1F90500'
    "$icbc/icbc.h"          = 'C93E0FE5431E5E940A9FAF3BD382918049847D14EF9872A92F9693377B1FB901'
}
foreach ($path in $sources.Keys) {
    $target = Join-Path $vendor ([IO.Path]::GetFileName($path))
    if (!(Test-Path -LiteralPath $target)) {
        Invoke-WebRequest -UseBasicParsing -Uri "https://raw.githubusercontent.com/$path" -OutFile $target -TimeoutSec 45
    }
    if ((Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -ne $sources[$path]) {
        throw "Checksum mismatch for $target"
    }
}

$vs = & "${env:ProgramFiles(x86)}/Microsoft Visual Studio/Installer/vswhere.exe" -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
$cmake = Join-Path $vs 'Common7/IDE/CommonExtensions/Microsoft/CMake/CMake/bin/cmake.exe'
$vendor=(Resolve-Path -LiteralPath $vendor).Path.Replace('\','/')
foreach($arch in 'x64','Win32'){
 & $cmake -G "Visual Studio 17 2022" -A $arch -S $project -B "$lab/$arch" "-DVENDOR=$vendor"
 if ($LASTEXITCODE) { throw 'configure failed' }
 & $cmake --build "$lab/$arch" --config Release --parallel 2
 if ($LASTEXITCODE) { throw 'native build failed' }
}
