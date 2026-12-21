# Build Mercator Tanker from source (optional)

This guide is for developers who want to change or audit the code. **Players should install the precompiled DLL from [Releases](https://github.com/Patty5-Games/MercatorTanker/releases) or NOMM.**

## Requirements

- Windows with PowerShell.
- Your own installed copy of Nuclear Option with BepInEx 5.
- A .NET SDK or Unity Hub Editor that contains a Roslyn SDK. Running the optional tests additionally requires Mono (included with Unity Editor).

## Build

Open PowerShell in the repository folder:

```powershell
.\Source\build.ps1
```

The script discovers the game's Steam library and an available compiler. It creates `release/MercatorTanker.dll` without modifying the installed game. No game libraries are redistributed.

If your game/editor is in a nonstandard location, override the discovered paths:

```powershell
.\Source\build.ps1 -GameRoot 'D:\SteamLibrary\steamapps\common\Nuclear Option' -UnityEditorData 'C:\Program Files\Unity\Hub\Editor\6000.7.1f1\Editor\Data'
```

## Optional tests

```powershell
.\Source\check.ps1
```

Use the same optional path overrides if needed. The checks compile the exact plugin source and test donor authority, defaults, envelope timing, reservoir accounting, duplicate/stale balance updates, receiver eligibility, reeling, icons, and five network payload round trips. They are not live-flight or multiplayer integration tests. The publish checklist includes the required live verification cases.
