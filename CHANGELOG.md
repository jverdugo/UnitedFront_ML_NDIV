# Changelog

## 0.9.0-alpha.2 — Hosting preview (unreleased)

- Local web setup, editable scenario rules, HTTPS player endpoint and individual access management.
- F8 connection switching in English and Spanish.
- Automated two-player HTTPS and save compatibility checks.
- Added a per-player request limit and a Windows x64 preview artifact in GitHub Actions.

### Upgrading from alpha.1

Update the client and director together for F8 and browser setup. The two autoload entries are unchanged. Existing file defaults apply until the first web save. Back up the state directory and use a new campaign ID for altered rules.

Automated tests cover simulated settlement and two HTTPS accounts on one host. Live solo settlement, remote multiplayer and reconnect recovery remain open.

## 0.9.0-alpha.1 — Initial source preview

**Early prototype.** This is the first versioned source snapshot.

- Added a standalone .NET 10 campaign service with timed days, saved world state, operation reservations and result settlement.
- Added configurable Moji and Kyoto scenarios with allied reinforcements, BETA advances, ammunition and regional NPC TSF support.
- Connected Attack, Defense and Escort offers to NDIV's native mission board.
- Added a headquarters atlas with zoom, sector inspection, scrollable reports, English and Spanish.
- Added optional Research marker detection and a local integration signal.

- Consolidated client scripts under `UnifiedFront` and named the starting scenario and chart `Japan1998`.

### Compatibility

The service starts a new campaign and does not import earlier local progress. Earlier generated operations must be archived separately before upgrading. Back up the previous profile before upgrading. Shared hosting is experimental and assumes trusted clients.
