param(
    [Parameter(Mandatory=$true)][string]$GameRoot,
    [Parameter(Mandatory=$true)][string]$UnityEditorData
)
$ErrorActionPreference = 'Stop'
$GameRoot = (Resolve-Path -LiteralPath $GameRoot).Path
$UnityEditorData = (Resolve-Path -LiteralPath $UnityEditorData).Path
$m = Join-Path $GameRoot 'NuclearOption_Data\Managed'
$b = Join-Path $GameRoot 'BepInEx\core'
$csc = Get-Item "$UnityEditorData\DotNetSdk\sdk\*\Roslyn\bincore\csc.dll" | Sort-Object FullName | Select-Object -Last 1
if (-not $csc) { throw 'Unity Roslyn compiler not found.' }
$dotnet = Join-Path $UnityEditorData 'DotNetSdk\dotnet.exe'
$refs = @('mscorlib','System','System.Core','netstandard','Assembly-CSharp','UnityEngine','UnityEngine.TextRenderingModule','Unity.TextMeshPro','UnityEngine.ParticleSystemModule','UnityEngine.UI','UnityEngine.UIModule','UnityEngine.CoreModule','UnityEngine.IMGUIModule','UnityEngine.PhysicsModule','Mirage','Mirage.SocketLayer') | ForEach-Object {
    "/r:$(Join-Path $m "$_.dll")"
}
$refs += "/r:$(Join-Path $b 'BepInEx.dll')", "/r:$(Join-Path $b '0Harmony.dll')"
foreach($ref in $refs){ if (-not (Test-Path -LiteralPath $ref.Substring(3))) { throw "Missing reference: $ref" } }
$out = Join-Path (Split-Path $PSScriptRoot) 'release\MercatorTanker.dll'
New-Item -ItemType Directory -Path (Split-Path $out) -Force | Out-Null
$sources = @('AssemblyInfo.cs','Mercator.cs','PumpHud.cs','Tank.cs','Assist.cs') | ForEach-Object { Join-Path $PSScriptRoot $_ }
$license = Join-Path (Split-Path $PSScriptRoot) 'LICENSE'
& $dotnet $csc.FullName /nologo /nostdlib /target:library /deterministic+ "/out:$out" "/resource:$license,MercatorTanker.LICENSE" @refs @sources
if ($LASTEXITCODE -ne 0) { throw "Build failed (exit $LASTEXITCODE)." }
Write-Host "Built $out"
