param(
    [string]$GameRoot,
    [string]$UnityEditorData
)
$ErrorActionPreference = 'Stop'
function Find-GameRoot {
    $steamRoots = @((Get-ItemProperty -LiteralPath 'HKCU:\Software\Valve\Steam' -ErrorAction SilentlyContinue).SteamPath)
    if (${env:ProgramFiles(x86)}) { $steamRoots += Join-Path ${env:ProgramFiles(x86)} 'Steam' }
    if ($env:ProgramFiles) { $steamRoots += Join-Path $env:ProgramFiles 'Steam' }
    $libraries = @()
    foreach ($steam in ($steamRoots | Where-Object { $_ } | Select-Object -Unique)) {
        $libraries += $steam
        $vdf = Join-Path $steam 'steamapps\libraryfolders.vdf'
        if (Test-Path -LiteralPath $vdf) {
            foreach ($match in [regex]::Matches((Get-Content -LiteralPath $vdf -Raw), '"path"\s+"([^"]+)"')) {
                $libraries += $match.Groups[1].Value.Replace('\\','\')
            }
        }
    }
    foreach ($library in ($libraries | Select-Object -Unique)) {
        $candidate = Join-Path $library 'steamapps\common\Nuclear Option' -ErrorAction SilentlyContinue
        if ($candidate -and (Test-Path -LiteralPath (Join-Path $candidate 'NuclearOption_Data\Managed\Assembly-CSharp.dll'))) {
            return $candidate
        }
    }
    throw 'Nuclear Option was not found in Steam libraries. Pass -GameRoot with the installed game folder.'
}
function Find-UnityEditorData {
    if (!$env:ProgramFiles) { return }
    $root = Join-Path $env:ProgramFiles 'Unity\Hub\Editor'
    foreach ($editor in (Get-ChildItem -LiteralPath $root -Directory -ErrorAction SilentlyContinue | Sort-Object Name -Descending)) {
        $data = Join-Path $editor.FullName 'Editor\Data'
        if (Test-Path -LiteralPath (Join-Path $data 'DotNetSdk\dotnet.exe')) { return $data }
    }
}
if (!$GameRoot) { $GameRoot = Find-GameRoot }
$GameRoot = (Resolve-Path -LiteralPath $GameRoot).Path
$m = Join-Path $GameRoot 'NuclearOption_Data\Managed'
$b = Join-Path $GameRoot 'BepInEx\core'
$csc = $null
$dotnet = $null
# Use the local Unity toolchain when present; otherwise use an installed .NET SDK.
if (!$UnityEditorData) { $UnityEditorData = Find-UnityEditorData }
if ($UnityEditorData) {
    $UnityEditorData = (Resolve-Path -LiteralPath $UnityEditorData).Path
    $csc = Get-Item "$UnityEditorData\DotNetSdk\sdk\*\Roslyn\bincore\csc.dll" -ErrorAction SilentlyContinue | Sort-Object FullName | Select-Object -Last 1
    $dotnet = Join-Path $UnityEditorData 'DotNetSdk\dotnet.exe'
}
if (!$csc) {
    $sdk = Get-Command dotnet.exe -ErrorAction SilentlyContinue
    if ($sdk) {
        $dotnet = $sdk.Source
        foreach ($line in (& $dotnet --list-sdks)) {
            if ($line -match '^([^ ]+)\s+\[(.+)\]$') {
                $candidate = Join-Path $Matches[2] "$($Matches[1])\Roslyn\bincore\csc.dll"
                if (Test-Path -LiteralPath $candidate) { $csc = Get-Item -LiteralPath $candidate }
            }
        }
    }
}
if (!$csc) { throw 'No Roslyn compiler found. Install a .NET SDK or use -UnityEditorData for an existing Unity Hub editor.' }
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
