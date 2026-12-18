<#
Runs the offline tests.
  powershell -ExecutionPolicy Bypass -File .\tests\run-tests.ps1
  powershell -ExecutionPolicy Bypass -File .\tests\run-tests.ps1 -GameDir "D:\Steam\steamapps\common\Overcooked! 2" [-Only tutu] [-Python path\to\python.exe]
1. C# naming unit tests (src/VariantNaming.cs, no game needed)
2. The same cases against the Python port in tools/simulate.py
3. With -GameDir: build the plugin, then simulate it against every installed DIY level (needs UnityPy)
#>
param([string]$GameDir = '', [string]$Python = 'python', [string]$Only = '')
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$obj = Join-Path $root 'obj\tests'
New-Item -ItemType Directory -Force -Path $obj | Out-Null
$cases = Join-Path $root 'tests\name_cases.txt'
$failed = @()

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
$exe = Join-Path $obj 'NamingTests.exe'
& $csc /nologo /target:exe "/out:$exe" (Join-Path $root 'src\VariantNaming.cs') (Join-Path $root 'src\FoodNames.cs') (Join-Path $root 'tests\NamingTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Failed to compile tests' }
& $exe $cases; if ($LASTEXITCODE -ne 0) { $failed += 'C# naming' }

& $Python -X utf8 (Join-Path $root 'tools\simulate.py') --names $cases
if ($LASTEXITCODE -ne 0) { $failed += 'Python naming' }

if ($GameDir) {
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root 'build.ps1') -GameDir $GameDir
    if ($LASTEXITCODE -ne 0) { $failed += 'build' }
    $core = Join-Path $GameDir 'BepInEx\core'
    Copy-Item -Path "$core\*.dll" -Destination $obj -Force
    $checks = Join-Path $obj 'AssemblyChecksTests.exe'
    & $csc /nologo /target:exe /platform:x86 "/out:$checks" "/reference:$core\0Harmony.dll" `
        (Join-Path $root 'src\AssemblyChecks.cs') (Join-Path $root 'src\FoodNames.cs') `
        (Join-Path $root 'src\SourceCheck.cs') (Join-Path $root 'tests\AssemblyChecksTests.cs')
    if ($LASTEXITCODE) { throw 'Failed to compile assembly checks' }
    & $checks
    if ($LASTEXITCODE) { $failed += 'assembly checks' }
    $simArgs = @('-X', 'utf8', (Join-Path $root 'tools\simulate.py'), '--game', $GameDir, '--out', (Join-Path $obj 'simulate-report.json'))
    if ($Only) { $simArgs += @('--only', $Only) }
    & $Python @simArgs
    if ($LASTEXITCODE -ne 0) { $failed += 'simulation' }
}

if ($failed.Count) { Write-Host "FAILED: $($failed -join ', ')"; exit 1 }
Write-Host 'All tests passed'
