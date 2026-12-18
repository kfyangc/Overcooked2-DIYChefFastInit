param(
    [ValidateSet('Assets', 'ChefGrid', 'Infrastructure', 'Lobby', 'Networking', 'Selection')]
    [string[]]$Group,
    [string]$Project,
    [switch]$Full,
    [string]$GameDir = $env:OC2_GAME_DIR,
    [string]$Resources
)
$ErrorActionPreference = 'Stop'

# With no options, run the suites that need only the .NET SDK.
$external = @('DiskCacheRegression', 'PortraitCacheRegression', 'ObjImportRegression')
$projects = @(Get-ChildItem -Path "$PSScriptRoot/*/*Regression.csproj" -File |
    Where-Object {
        (!$Group -or $_.Directory.Name -in $Group) -and
        (!$Project -or $_.BaseName -eq $Project) -and
        ($Full -or $Project -or ($_.BaseName -notin $external -and $_.BaseName -notlike '*MonoRegression'))
    } | Sort-Object FullName)
if (!$projects.Count) { throw 'No matching regression projects.' }

if (!$GameDir) { $GameDir = 'D:/Games/Steam Games/steamapps/common/Overcooked! 2' }
$GameDir = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($GameDir)
if ($projects.BaseName -contains 'ObjImportRegression' -or $projects.BaseName -contains 'AppearanceMonoRegression') {
    if (!$Resources) { $Resources = Join-Path $GameDir 'BepInEx/plugins/OC2DIYChef-FastInit/Resources' }
    $Resources = (Resolve-Path -LiteralPath $Resources).Path
}

function Export-ObjBaseline {
    $baseline = git show a7245bbf97828969fe87e198fd54003ae83c40f5:ObjImporter.cs
    if ($LASTEXITCODE) { throw 'Cannot read the original OBJ importer from Git history.' }
    $dir = Join-Path $PSScriptRoot 'obj/ObjImportRegression'
    [void](New-Item -ItemType Directory -Force -Path $dir)
    ($baseline -join "`n").Replace('public static class ObjImporter', 'public static class BaselineObjImporter') |
        Set-Content -LiteralPath (Join-Path $dir 'BaselineObjImporter.cs') -Encoding UTF8
}

function Invoke-MonoRegression($suite) {
    dotnet build $suite.FullName -c Release "-p:GameDir=$GameDir" --nologo -v:q
    if ($LASTEXITCODE) { throw "Build failed: $($suite.Name)" }
    $dll = Join-Path $PSScriptRoot "bin/$($suite.BaseName)/Release/$($suite.BaseName).dll"
    if ($suite.BaseName -eq 'AppearanceMonoRegression') {
        $env:CHEF_SAMPLES = $Resources
        foreach ($mode in '0', '1') {
            $env:CHEF_PACKAGES = $mode
            & $hostExe $GameDir $dll
            if ($LASTEXITCODE) { throw "Appearance regression failed (CHEF_PACKAGES=$mode)" }
        }
    } else {
        & $hostExe $GameDir $dll
        if ($LASTEXITCODE) { throw "Mono regression failed: $($suite.Name)" }
    }
}

$previousSamples = $env:CHEF_SAMPLES
$previousMode = $env:CHEF_PACKAGES
Push-Location -LiteralPath (Split-Path -Parent $PSScriptRoot)
try {
    if ($projects.BaseName -like '*MonoRegression') {
        [void](New-Item -ItemType Directory -Force -Path artifacts)
        $hostExe = Join-Path $PWD.Path 'artifacts/MonoRegressionHost.exe'
        $compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework/v4.0.30319/csc.exe'
        $source = (Resolve-Path -LiteralPath 'tools/research/chef-cache-probe/MonoCacheHost.cs').Path
        & $compiler /nologo /target:exe /platform:x86 "/out:$hostExe" $source
        if ($LASTEXITCODE) { throw 'Could not compile the x86 Mono host.' }
    }
    foreach ($suite in $projects) {
        Write-Host "[$($suite.Directory.Name)] $($suite.BaseName)"
        if ($suite.BaseName -like '*MonoRegression') {
            Invoke-MonoRegression $suite
            continue
        }
        $arguments = @()
        if ($suite.BaseName -eq 'ObjImportRegression') {
            Export-ObjBaseline
            $arguments = @('--', $Resources)
        }
        dotnet run --project $suite.FullName -c Release "-p:GameDir=$GameDir" @arguments
        if ($LASTEXITCODE) { throw "Regression failed: $($suite.Name)" }
    }
    Write-Host "PASS: $($projects.Count) projects"
} finally {
    Pop-Location
    $env:CHEF_SAMPLES = $previousSamples
    $env:CHEF_PACKAGES = $previousMode
}
