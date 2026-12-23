# Mercator Tanker

**Patty5 Games** | Nuclear Option | v0.5.2 | BepInEx 5

<p align="center">
  <img src="MercatorTanker-poster.png" alt="C-75 Mercator aerial refueling — mod required" width="640">
</p>

Mercator Tanker converts the C-75 Mercator into an aerial-refueling platform. Equip an Aerial Refueling Pod in the dorsal mount, extend a trailing hose, and refuel friendly human-piloted aircraft using an assisted drogue connection.

This is an unofficial community mod, not an official Shockfront Studios product. It is MIT-licensed; its original source is available here. Development used substantial generative and agentic AI assistance, including code and build support.

## Install and play

**You do not need to build anything from source.** Use the precompiled DLL.

- **Nuclear Option Mod Manager (NOMM):** Search for **Mercator Tanker** by **Patty5 Games**, install it, and launch the game. If the listing is not available yet, install the release DLL locally in NOMM or use the manual option.
- **Manual install:** Close the game. With BepInEx 5 installed, download `MercatorTanker.dll` from [GitHub Releases](https://github.com/Patty5-Games/MercatorTanker/releases). Place it in `BepInEx/plugins/MercatorTanker/` inside your Nuclear Option installation and launch the game. Replace an older copy rather than keeping both.

Fuel transfers are enabled automatically on a fresh host or single-player installation. No configuration edit or second launch is required. All participants in a coordinated modded lobby must use the same version of the mod.

### Compatibility and host controls

- Nuclear Option 0.35 (the v0.5.0 flight-test target); built against the local game's managed references.
- BepInEx 5 (build checked using 5.4.23.4). No other mod is required.
- Single-player and coordinated modded multiplayer. Host and all participating clients must install the same mod version. Do **not** join vanilla or non-consenting servers with the mod active.
- AI, host-piloted and guest-piloted tankers can dispense to friendly human pilots. AI aircraft cannot receive fuel. The host authorizes contact and fuel delivery and synchronizes the guest tanker's reservoir and mass.
- The host can disable transfers and tanker crash effects by setting `[Host] EnableTankerGameplay = false` in `BepInEx/config/patty5.mercator.tanker.cfg`. A guest's configuration cannot override the host. Existing saved settings, including a previous false value, are preserved; set that value true if you want to re-enable the feature after upgrading.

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

## Developers only

Want to modify the source? See [BUILDING.md](BUILDING.md) for the optional one-command build and tests. Players can ignore this section.

## Source and credits

Copyright 2026 Patty5 Games. See [LICENSE](LICENSE). Source code consists of `Source/*.cs` and the accompanying build and test scripts. The GitHub project is intended to be maintained at https://github.com/Patty5-Games/MercatorTanker. The NOMNOM submission file is in `nomnom/`.

Nuclear Option and its assets are property of their respective rights holders. BepInEx, Harmony and game-provided libraries are build/runtime references only, and are not distributed in this project.
