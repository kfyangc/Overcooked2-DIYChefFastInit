param([switch]$Packages, [Parameter(Mandatory=$true)][string]$Resources,
    [string]$GameDir='D:/Games/Steam Games/steamapps/common/Overcooked! 2')
$ErrorActionPreference = 'Stop'
$previous = $env:CHEF_SAMPLES
$previousMode = $env:CHEF_PACKAGES
$env:CHEF_PACKAGES = if ($Packages) { "1" } else { "0" }
$env:CHEF_SAMPLES = (Resolve-Path -LiteralPath $Resources).Path
Push-Location (Join-Path $PSScriptRoot '..')
try {
    dotnet build tests/AppearanceMonoRegression.csproj -c Debug "-p:GameDir=$GameDir"
    if ($LASTEXITCODE) { throw 'Appearance test build failed' }
    [void](New-Item -ItemType Directory -Force -Path artifacts)
    $hostExe = Join-Path (Get-Location) 'artifacts/MonoHostAppearance.exe'
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework/v4.0.30319/csc.exe'
    & $compiler /nologo /target:exe /platform:x86 "/out:$hostExe" (Resolve-Path 'tools/research/chef-cache-probe/MonoCacheHost.cs').Path
    if ($LASTEXITCODE) { throw 'Mono host build failed' }
    & $hostExe $GameDir 'tests/bin/Debug/DIYChef.AppearanceMonoRegression.dll'
    if ($LASTEXITCODE) { throw 'Appearance probe failed' }
} finally {
    Pop-Location
    $env:CHEF_SAMPLES = $previous
    $env:CHEF_PACKAGES = $previousMode
}
