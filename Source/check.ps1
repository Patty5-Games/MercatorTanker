param(
    [string]$GameRoot,
    [string]$UnityEditorData
)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\build.ps1" -GameRoot $GameRoot -UnityEditorData $UnityEditorData
$testDir = Join-Path (Split-Path $PSScriptRoot) 'test-output'
New-Item -ItemType Directory -Path $testDir -Force | Out-Null
$test = Join-Path $testDir 'Test.exe'
& $dotnet $csc.FullName /nologo /nostdlib /target:exe "/out:$test" @refs "/r:$out" "$PSScriptRoot\Test.cs"
if ($LASTEXITCODE -ne 0) { throw "Test compile failed (exit $LASTEXITCODE)." }
$previousMonoPath = $env:MONO_PATH
$mono = if ($UnityEditorData) { Join-Path $UnityEditorData 'MonoBleedingEdge\bin\mono.exe' }
if (!$mono -or !(Test-Path -LiteralPath $mono)) {
    $monoCommand = Get-Command mono.exe -ErrorAction SilentlyContinue
    if ($monoCommand) { $mono = $monoCommand.Source }
}
if (!$mono -or !(Test-Path -LiteralPath $mono)) { throw 'Tests need a Mono runtime (Unity Editor or Mono on PATH). The plugin DLL was built successfully.' }
try {
    $env:MONO_PATH = "$m;$b;$(Split-Path $out)"
    & $mono $test
    if ($LASTEXITCODE -ne 0) { throw "Tests failed (exit $LASTEXITCODE)." }
} finally { $env:MONO_PATH = $previousMonoPath }
