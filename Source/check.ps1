param(
    [Parameter(Mandatory=$true)][string]$GameRoot,
    [Parameter(Mandatory=$true)][string]$UnityEditorData
)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\build.ps1" -GameRoot $GameRoot -UnityEditorData $UnityEditorData
$testDir = Join-Path (Split-Path $PSScriptRoot) 'test-output'
New-Item -ItemType Directory -Path $testDir -Force | Out-Null
$test = Join-Path $testDir 'Test.exe'
& $dotnet $csc.FullName /nologo /nostdlib /target:exe "/out:$test" @refs "/r:$out" "$PSScriptRoot\Test.cs"
if ($LASTEXITCODE -ne 0) { throw "Test compile failed (exit $LASTEXITCODE)." }
$previousMonoPath = $env:MONO_PATH
try {
    $env:MONO_PATH = "$m;$b;$(Split-Path $out)"
    & "$UnityEditorData\MonoBleedingEdge\bin\mono.exe" $test
    if ($LASTEXITCODE -ne 0) { throw "Tests failed (exit $LASTEXITCODE)." }
} finally { $env:MONO_PATH = $previousMonoPath }
