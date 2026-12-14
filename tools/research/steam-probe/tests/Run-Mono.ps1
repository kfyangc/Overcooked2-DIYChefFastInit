param([string]$GameDir = 'D:/Games/Steam Games/steamapps/common/Overcooked! 2')
$ErrorActionPreference = 'Stop'
$managed = Join-Path $GameDir 'Overcooked2_Data/Managed'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework/v4.0.30319/csc.exe'
$output = Join-Path $PSScriptRoot 'bin/mono'
New-Item -ItemType Directory -Force -Path $output | Out-Null
$runner = Join-Path $output 'MonoHost.exe'
$suite = Join-Path $output 'TransferTests.dll'
& $compiler /nologo /target:exe /platform:x86 "/out:$runner" (Join-Path $PSScriptRoot '../../chef-cache-probe/MonoCacheHost.cs')
if ($LASTEXITCODE -ne 0) { throw 'Mono host build failed' }
& $compiler /nologo /target:library /noconfig /nostdlib "/out:$suite" "/r:$managed/mscorlib.dll" "/r:$managed/System.dll" "/r:$managed/System.Core.dll" (Join-Path $PSScriptRoot '../Transfer.cs') (Join-Path $PSScriptRoot 'Tests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Transfer build failed' }
& $runner $GameDir $suite
if ($LASTEXITCODE -ne 0) { throw 'Mono tests failed' }
