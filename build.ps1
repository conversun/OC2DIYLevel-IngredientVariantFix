<#
Builds OC2DIYLevel-IngredientVariantFix.dll against your own game install.
Uses the C# compiler bundled with Windows (.NET Framework 4.x); no SDK needed.
  powershell -ExecutionPolicy Bypass -File .\build.ps1 -GameDir "D:\Steam\steamapps\common\Overcooked! 2"
#>
param(
    [Parameter(Mandatory = $true)][string]$GameDir,
    [string]$OutDir = ''
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
if (-not $OutDir) { $OutDir = Join-Path $root 'bin\Release' }
$managed = Join-Path $GameDir 'Overcooked2_Data\Managed'
$core = Join-Path $GameDir 'BepInEx\core'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
foreach ($p in $managed, $core, $csc) { if (-not (Test-Path -LiteralPath $p)) { throw "Missing: $p" } }

$refs = @(
    "$managed\mscorlib.dll", "$managed\System.dll", "$managed\System.Core.dll",
    "$managed\UnityEngine.dll", "$managed\UnityEngine.CoreModule.dll", "$managed\Assembly-CSharp.dll",
    "$core\BepInEx.dll", "$core\0Harmony.dll"
) | Where-Object { Test-Path -LiteralPath $_ }

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$out = Join-Path $OutDir 'OC2DIYLevel-IngredientVariantFix.dll'
$sources = Get-ChildItem -Path (Join-Path $root 'src') -Recurse -Filter *.cs | ForEach-Object FullName
$args = @('/nologo', '/target:library', '/optimize+', '/nostdlib+', '/noconfig', '/platform:anycpu', "/out:$out") +
        ($refs | ForEach-Object { "/reference:$_" }) + $sources
& $csc @args
if ($LASTEXITCODE -ne 0) { throw "csc failed ($LASTEXITCODE)" }
Write-Host "Built $out"
