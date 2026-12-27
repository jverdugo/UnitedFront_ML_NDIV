# Changelog

## 0.9.0-alpha.5 — Lobby synchronization prerelease

- Automatic following and optional manual codes both use a live lobby handshake.
- Configurable 90-minute mission timeout with discard or failed settlement. Upgrade all clients and the director together.

The Windows package includes the .NET runtime and both launchers. Two isolated Godot processes verified automatic following and manual code checks. Real NDIV direct and relay sessions still need validation.

## 0.9.0-alpha.4 — Team preview

- Optional guest access on the hosted HTTPS listener, disabled by default.
- Shared missions through F7 team codes with one leader claim and one settlement.
- English and Spanish team controls. Live NDIV team flights still need verification.

## 0.9.0-alpha.3 — Client and naming update

- Standardized the client, director, launchers and state directory on UnitedFront.
- Moved the connection menu to F7 to avoid TechTree's F8 binding.
- Added a shared language selector to F7 and F9. It works before the first board arrives.

- Added [contributor credits](CONTRIBUTORS.md) to the Windows preview package and published a [technical record](docs/TECHNICAL_RECORD.md) of the campaign implementation. GPLv3 remains unchanged.

### Upgrading from alpha.2

Back up your director state and game profile. Follow the [upgrade steps](docs/INSTALLATION.md#upgrading-and-disabling) to replace the previous autoloads and preserve your campaign.

## 0.9.0-alpha.2 — Hosting preview

- Local web setup, editable scenario rules, HTTPS player endpoint and individual access management.
- Local and hosted connection switching in English and Spanish.
- Automated two-player HTTPS and save compatibility checks.
- Added a per-player request limit and a Windows x64 preview artifact in GitHub Actions.

### Upgrading from alpha.1

Update the client and director together for browser setup. Existing file defaults apply until the first web save. Back up the state directory and use a new campaign ID for altered rules.

Automated tests cover simulated settlement and two HTTPS accounts on one host. Live solo settlement, remote multiplayer and reconnect recovery remain open.

## 0.9.0-alpha.1 — Initial source preview

**Early prototype.** This is the first versioned source snapshot.

- Added a standalone .NET 10 campaign service with timed days, saved world state, operation reservations and result settlement.
- Added configurable Moji and Kyoto scenarios with allied reinforcements, BETA advances, ammunition and regional NPC TSF support.
- Connected Attack, Defense and Escort offers to NDIV's native mission board.
- Added a headquarters atlas with zoom, sector inspection, scrollable reports, English and Spanish.
- Added optional Research marker detection and a local integration signal.

- Consolidated client scripts under `UnitedFront` and named the starting scenario and chart `Japan1998`.

### Compatibility

The service starts a new campaign and does not import earlier local progress. Earlier generated operations must be archived separately before upgrading. Back up the previous profile before upgrading. Shared hosting is experimental and assumes trusted clients.
