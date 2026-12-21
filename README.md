# Mercator Tanker

**Patty5 Games** | Nuclear Option | v0.5.1 | BepInEx 5

Mercator Tanker converts the C-75 Mercator into an aerial-refueling platform. Equip an Aerial Refueling Pod in the dorsal mount, extend a trailing hose, and refuel friendly human-piloted aircraft using an assisted drogue connection.

This is an unofficial community mod, not an official Shockfront Studios product. It is MIT-licensed; its original source is available here. Development used substantial generative and agentic AI assistance, including code and build support.

## Compatibility

- Nuclear Option 0.35 (the v0.5.0 flight-test target); built against the local game's managed references.
- BepInEx 5 (build checked using 5.4.23.4). No other mod is required.
- Single-player and coordinated modded multiplayer. Host and all participating clients must install the same mod version. Do **not** join vanilla or non-consenting servers with the mod active.
- A guest-piloted tanker cannot dispense fuel yet ***(this feature is still under development)***. Human receivers can receive from AI and host-piloted tankers. AI aircraft cannot receive fuel.

## Install and enable

The preferred distribution is NOMNOM's registry, which is used by NOMM (Nuclear Option Mod Manager). Until the submission is accepted, install locally in NOMM using its file-install option, or manually:

1. Close Nuclear Option. Install BepInEx 5 if it is not already installed.
2. Copy the release asset `MercatorTanker.dll` into `BepInEx/plugins/MercatorTanker/`. Replace an older Mercator Tanker DLL rather than keeping duplicate versions in the plugins tree.
3. Launch the game once to let BepInEx generate the configuration, then close the game.
4. On the **host or single-player PC only**, edit `BepInEx/config/patty5.mercator.tanker.cfg` and set:

   ```ini
   [Host]
   EnableTankerGameplay = true
   ```

5. Start the game again. The flag defaults to false. A client cannot authorize refueling by setting its own flag; fuel transfers and crash effects require the host's explicit consent. Leave the flag false to keep those effects disabled. Only install the plugin in coordinated modded sessions. ***(This is only temporary until I can work out the kinks with sync between two human players.)***

Uninstall by closing the game and removing the mod's folder under BepInEx/plugins (or using NOMM). Preserve the configuration separately if desired.

## Fly the tanker

- Equip **Aerial Refueling Pod** on the C-75's dorsal mount.
- Select **FUEL HOSE** and tap Fire to extend or retract the 40 m hose. Full extension takes about eight seconds.
- AI tankers deploy automatically when airborne at the operating conditions.
- Friendly human pilots approach behind the tanker; no probe or dedicated receiving control is required. The basket aligns to the receiver's invisible nose point. Pilots remain fully in control.
- Close gently, maintain alignment, and wait for the automatic connection. The forgiving engagement envelope accommodates minor corrections; leaving it temporarily pauses flow, then disconnects.
- Each tanker carries an independent 20,000 kg transfer reservoir. One receiver per basket, at up to 25 kg/s. Fuel transferred is deducted from the tanker reservoir and mass.
- Fuel remaining after a qualifying downed tanker land impact produces a fuel-scaled visual fireball; it does not introduce new damage or projectiles.

The aircraft, mount and effect templates are obtained from the installed game at runtime. No game DLLs, ripped models, textures, audio, or other proprietary assets are distributed here.

## Build from source

You need your own installed copy of Nuclear Option, BepInEx 5, and a Unity Hub Editor installation containing its Roslyn SDK and Mono runtime. Build scripts never modify or copy files into the game installation.

From the repository root, replace the example paths with your own:

```powershell
.\Source\build.ps1 -GameRoot 'D:\SteamLibrary\steamapps\common\Nuclear Option' -UnityEditorData 'C:\Program Files\Unity\Hub\Editor\6000.7.1f1\Editor\Data'
.\Source\check.ps1 -GameRoot 'D:\SteamLibrary\steamapps\common\Nuclear Option' -UnityEditorData 'C:\Program Files\Unity\Hub\Editor\6000.7.1f1\Editor\Data'
```

The output is `release/MercatorTanker.dll`. The tests check the host-authority truth table, capture and holding envelope, reservoir accounting, eligibility, reel timing, icons, and four network payload round trips. They are not a live-flight or multiplayer integration test. ***(I will be cleaning this up as well in future updates... no one should have to do all that for a mod. -_-)***

## Source and credits

Copyright 2026 Patty5 Games. See [LICENSE](LICENSE). Source code consists of `Source/*.cs` and the accompanying build and test scripts. The GitHub project is intended to be maintained at https://github.com/Patty5-Games/MercatorTanker. The NOMNOM submission file is in `nomnom/`.

Nuclear Option and its assets are property of their respective rights holders. BepInEx, Harmony and game-provided libraries are build/runtime references only, and are not distributed in this project.
