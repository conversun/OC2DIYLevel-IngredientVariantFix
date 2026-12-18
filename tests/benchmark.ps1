param([Parameter(Mandatory=$true)][string]$GameDir)
$ErrorActionPreference='Stop'
$root = Split-Path -Parent $PSScriptRoot
$dir = Join-Path $root 'obj\benchmark'
New-Item -ItemType Directory -Force -Path $dir | Out-Null
$core = Join-Path $GameDir 'BepInEx\core'
Copy-Item "$core\*.dll" -Destination $dir -Force
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
foreach ($version in 'v0.4.0','working') {
    $sources = $root
    if ($version -eq 'v0.4.0') {
        git -C $root archive --format=tar "--output=$dir\baseline.tar" $version src/AssemblyChecks.cs src/FoodNames.cs
        if ($LASTEXITCODE) { throw 'Fetch the v0.4.0 tag before benchmarking.' }
        tar.exe -xf "$dir\baseline.tar" -C $dir
        if ($LASTEXITCODE) { throw 'Cannot extract baseline.' }
        $sources = $dir
    }
    $exe = "$dir\$version.exe"
    $files = @("$sources\src\AssemblyChecks.cs","$sources\src\FoodNames.cs",
        "$root\tests\AssemblyChecksTests.cs","$root\tests\LookupBench.cs")
    & $csc /nologo /define:BENCHMARK /optimize+ /platform:x86 /main:LookupBench "/out:$exe" "/reference:$core\0Harmony.dll" @files
    if ($LASTEXITCODE) { throw 'Benchmark compilation failed.' }
    Write-Host $version
    & $exe
    if ($LASTEXITCODE) { throw 'Benchmark failed.' }
}
