# Changelog

## v0.5.2 - Multiplayer and installation update (2026-12-20)

- Enable refueling from guest-piloted tankers to friendly host or guest human aircraft; host and AI donors retain their existing behavior.
- The host validates contact and receiver ownership, authorizes grants, debits the donor, and synchronizes reservoir mass, remaining fuel and transfer status to remote tanker pilots.
- Enable tanker gameplay by default on fresh installations. Retain the host-only disable switch and respect existing saved configuration.
- Simplify player installation: install the precompiled DLL through NOMM or manually. Source compilation is optional, with an auto-discovery build script and separate developer guide.
- All participating players and the host must update to this version. Automated checks passed, and the developer confirmed the live flight test passed.

## v0.5.1 — NOMNOM release (2026-12-20)

- Added an opt-in host setting for fuel transfers and tanker crash effects; users must explicitly enable it on the host or single-player machine. Clients cannot independently authorize fuel delivery.
- Retained the existing v0.5.0 hose, refueling envelope, nose-point detection, reservoir limits, icons, and pilot control.
- Added assembly version metadata, portable source compilation and test scripts, MIT license, AI-assistance declaration, and NOMNOM manifest.
- Compiled and passed the bundled automated checks. The developer reported the final v0.5.1 live-flight test passed.

## v0.5.0 — user-approved private flight test

- Assisted drogue capture, invisible nose receiver points, settling time and forgiving hold envelope.
- Host and AI tanker fuel delivery to friendly human receivers, including guest aircraft.
- Independent 20,000 kg reservoir, 40 m retractable hose, cockpit/legacy HUD indicators, fuel-scaled land-impact visual effect.
