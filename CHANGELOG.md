# Changelog

## 0.102.0 — release candidate

- Upgrade the War Director and client together. Both require exactly 0.102.0. Setup automatically applies this requirement to older settings. Back up your state and finish active sorties before switching.
- Windows Setup targets the matching 0.102.0 player ZIP for NDIV 0.8.x, including 0.8.1. Solo players also need the Windows director.
- Hosted guests exchange an existing identity once on the same director. F9 highlights the pilot identified by the server. Keep the saved guest profile during the update.
- Specialist encounters vary by approach. Four-Reaver ambushes roll once per mission at 5%, 10% and 15% for P3, P2 and P1.

- **F9 → Rei and Nina** now show the speaker’s name and dialogue in a dedicated panel below the portrait and controls. Longer reports wrap to fit. [Dialogue display checks](docs/ATLAS.md#dialogue-display-checks)

- **F9 → Rei** now reads [allied support](docs/ATLAS.md#allied-support) from the generated mission at every intelligence level. Tanks earned through a bonus objective appear separately as **Reserve tanks**.

- **F7** now groups [connection settings](docs/INSTALLATION.md#connect-to-a-war-director) into three columns. Smaller windows switch to two columns or one. The action buttons stay visible while you scroll.

- **F8** belongs to the companion Research Tree. Open **F9 → Nina → TSF Supply** for campaign equipment. The Director bridge leaves the research window on your personal account.

- The client starts offline by default. In **F7**, select **Test & connect** or enable [automatic connection on startup](docs/INSTALLATION.md#connect-to-a-war-director). Disconnect before changing **Use War Director stock**.

- Nina now uses a separate research and supply rate. With one of two human pilots on confirmed Director stock, orders earn 15% and war effort stays at 30%. Personal-only flights keep 1%. NPCs do not count. F7, F8 and F9 show the rates. Update the client and Director together. [Flight credit](docs/TSF-SUPPLY.md#flight-credit)

- Added two S-rank [Reaver culls](docs/INSTALLATION.md#reaver-culling). TSF losses raise campaign-wide Reaver odds. Successful culls lower them once per flight. Hosts can [tune the rates](docs/CONFIGURATION.md#reaver-rates).
- The director remembers each pilot’s F7 stock choice and uses the confirmed launch loadout for culling credit and loss penalties.

- **F7** now lets you set a nickname before connecting in every mode, including local and LAN games. The director remembers it when you reconnect as the same pilot during the same war.

- **F9 → Rei** now estimates regular BETA by class and counts special BETA, including Laser escorts, on confirmed missions. Fog of war hides the breakdown at lower intelligence levels. [Reading the projection](docs/ATLAS.md#reis-mission-briefing)
- **F9 → Nina** shows free TSFs and guns, research and supply locations, and order progress. Eligible orders link to Rei’s briefing.
- Artists can [replace the officer portraits and backgrounds](docs/OFFICER-ART.md).

### Hangar and flight credit

- **F7 → Use War Director stock** saves your equipment preference. Select a TSF in Nina’s supply dialog and confirm before launch. Flights using only personal equipment keep 1% credit. [Flight credit](docs/TSF-SUPPLY.md#flight-credit)
- After launch, guests now see **Reservation closed** when a hangar reservation ends. A delayed renewal cannot clear a newer reservation. The inventory warning is reserved for aircraft and gun shortages.
- If every TSF is in use, reserved or lost, Nina offers an unmodified Japanese F-4J with one base Type 87, even when gun stock is empty.

### Campaign board

- In player-supply campaigns, humans earn 35% of normal positive control gains. BETA advances at 1.5× its normal daily rate. Territory changes Nina’s slot count without changing flight credit.
- Clients verify mission files at launch and debrief. The Director checks claims and repeated results after restart. [Mission validation](docs/API.md#mission-file-validation)

- Hosted guests receive a director-issued credential. F7 remembers it per server. Existing guest pilots can exchange their previous credential once to keep their current campaign record. [Upgrade instructions](docs/HOSTING.md#guest-access)
- F9 identifies your pilot from the director’s roster. Renaming a pilot keeps their personal results and squadron membership. [Pilot records](docs/ATLAS.md#tsf-squadrons)
- Special BETA now wait along different approaches. Alpha and Brute escorts arrive in timed waves. Each mission rolls once for four Reavers at 5% on P3, 10% on P2 and 15% on P1. Regular P1 missions have a 40% Fort-Laser chance. Ultra Hard Laserjagd keeps the guarded final battery. [Encounter table](docs/INSTALLATION.md#specialist-encounters)

## 0.101.1 — client hotfix

- Fixed mission verification when NDIV adds a per-flight luck roll. Previously the mismatch could prevent contribution reporting and optional special BETA HP adjustments.
- The mission filter now shows how many orders are visible when only part of the board has loaded.
- Close NDIV and rerun **Install / update from GitHub** or reinstall the refreshed player package. Manager 0.5 users only need to refresh MM05_Scripts. No director update is required.

## 0.101.1 — Shorter missions and installer fixes

- Windows Setup uses short temporary filenames to prevent failures in deeply nested game folders. Download the updated helper for this fix.
- F7 shows the guest nickname before connecting. The director receives an edited nickname after connection.
- F7 adds **Special BETA without Stalinium armor**. The original HP setting remains the default. Hosts can edit all seven values in **06 Special BETA**. [HP comparison](docs/BETA-HEALTH.md)
- Manager 0.5.x users get separate Scripts and Companion packages. Only Companion goes into the manager. Manager 0.6.x users get a single Manager ZIP.

- New missions target 10 minutes of combat at P3, 12 at P2 and 15 at P1. Launch, recovery and extraction can add time. P2 and P1 have shorter gaps between waves. The final flank has time to approach before extraction.

## 0.101.0 — additional manager download

- Added a separate ZIP for NDIV Mod Manager 0.6.0 and later. Thanks to **Luna Ariadust** for flagging the `override.cfg` issue and providing the basis for the compatibility patch.

## After 0.101.0 — director save compatibility

- The source build recognizes the earlier radio catalog on both rotating fronts and supports a [one-time save upgrade](docs/INSTALLATION.md#ndiv-08). The original 0.101.0 archives remain unchanged.

## 0.101.0 — NDIV 0.8.x

- Required game version is NDIV 0.8.x. Windows setup verifies NDIV.exe before install and repair. Release checks enforce the same game target in the player manifest.

- F9 now shows personal campaign totals above the squadron list. Opening the panel requests a refresh at most once every 15 seconds. Guests also request an update after returning to base.
- Accepted results credit the host with a flight even if individual scores are missing. Only verified human rows supply kills or guest participation. The first confirmed debrief preserves seat assignments when players leave the results screen.

- Reintroduced Laserjagd with three independently activated batteries, a final Heavy Laser, supply rewards and timed fallback. P1 Ultra Hard adds a fortified final site. F9 distinguishes hunts from culling in English and Spanish.

- Updated the player manifest to target NDIV 0.8. Windows director saves now retry temporary access and sharing failures for up to five retries before reporting a persistent error.

- Added seven prototype BETA types. Easy, medium and hard missions roll once for a rear Tunneler (1%, 3%, 7%) and independently for one or two Artillery units (12%, 18%, 22%). Every mission gets one or two Spitters. Hard missions include one Fort-Laser and four proximity-triggered Reavers.
- Medium and hard missions pair Alpha and Brute leaders with timed ordinary BETA groups of 30–50 and 20–45 respectively. NDIV allows 12 big BETA per operation, so each strain gets one or two leaders. Only ordinary escorts can arrive on a timer. Big BETA placements prevent native mid-mission joining on otherwise eligible maps.

- Added native switches for the board filter and opt-in host sharing. Selecting a verified order can start team registration without entering a code. The manual path remains available.
- Rebalanced defenses into an opening screen, a lighter middle phase and a heavier final attack. Seawall now scales native pressure by priority. Standard holds skip the scripted Fort, higher tiers can earn a separate relay supply drop by destroying it. The Laser objective still rewards the wall post. Neither hunt ends the mission.
- Added optional standalone Xinba migration, shortcut modifier checks and an in-board UnitedFront filter.
- Wave sets now check the awake population before spawning and budget for the incoming group and 100 slots near pilots. Native herds and timed reserve releases can still exceed this threshold. Existing issued operations retain their original settings.

## 0.100.1 — Security patch

- Restricted ZIP extraction to approved player files and replaced the Explorer command with a folder dialog. Download the new installer separately. Updating the mod does not update Setup.
- Added local path and link checks for director state, saves and telemetry. Use an absolute, dedicated local state folder. Existing 0.100.0 campaigns need no reset.
- Hardened survey file writes and isolated test credentials. Added path regression tests and a separate Windows installer build with package checks.

## 0.100.0 — Squadrons and scenario rotation

- Added an optional [Windows player installer](Tools/Installer/README.md) as a separate release download. It checks folder layout, downloads the latest player build, backs up replaced files and repairs autoload entries offline. The original ZIPs are unchanged.
- F9 has an explicit Back to map button in the pilot view. Esc also returns to the map.
- Multiplayer hosts can alternate Northern Supply Front and Kyoto after each war. The active front survives director restarts. The 25-sector multiplayer preset enables rotation.
- Back up the previous state and use a fresh campaign ID when upgrading changed scenario rules. Use matching 0.100.0 builds for pilot scoring.

- Pilots start in Squadronless with an anonymous alias. F7 allows clearing a custom nickname. Squad totals now count only matched human kills, excluding NPC seats.

- F9 squadron members now show personal kills from matched multiplayer result rows. Only the host submits a campaign result.

- Added optional F7 nicknames, eight configurable F9 TSF squadrons, engagement records and last-flight crew markers. A fresh war clears memberships and records. Hosts can rename units in Setup under **05 Squadrons**.

- Shortened combat targets to 10, 15 and 20 minutes for P3, P2 and P1. Three phases now send progressively faster waves, with population limits to ease pressure on crowded battlefields.
- Alternated plain heavy flanks with escorted Laser-class groups. Some missions add one 6–8 Laser formation with a rear guard. The fixed optional battery has its own defenders. [Wave timing and probabilities](docs/TERRAIN.md#wave-pacing-and-laser-screens)
- Split F9 into six views. Sector shows the 50% control threshold, reconnaissance quality and what a formation needs to advance. The Guide explains map symbols and war rules.
- Replaced tank-only pushes with combined detachments. Expanded Kyoto to 25 permanent sectors, 15 possible temporary sites and a geographic atlas. Use a new campaign ID for Kyoto.
- Added F7 disconnect, automatic retry notices, local sign-in diagnostics and owner-only recovery of abandoned flights.
- Kept multiplayer orders available against smaller remaining groups and adjusted repeat sortie weighting. Solo still limits each sector to one attempt per day.
- Verified generated operations across 11 zones. The Mission Kit accepted representative six-, seven- and eight-Laser groups. Actual encounter timing and difficulty still need player feedback.

## 0.93.1 — Private multiplayer preview

- Added optional private LAN or VPN hosting with a specific adapter address and a list of allowed peers. Default TCP port 5089. Public hosting still requires HTTPS.
- Added F7 private guest connections in English and Spanish. No certificate or player invite is required for private mode.
- Compatible with existing 0.93.0 campaigns. Hosts and friends need 0.93.1 to use private mode.

## 0.93.0 — Three-phase operations preview

- Missions rotate through 11 terrain zones. F9 shows the launch method and phase coordinates. Combat targets are 15, 21 and 27 minutes by priority. Actual playtime varies.
- Laser Raids have optional Laser batteries and timed extraction. A missing battery cannot block completion.
- Rear-post recovery no longer orders an early return. Vehicle convoys remain disabled.
- Update the mod and director together. Back up earlier installations and saves. Use a new campaign ID such as Front93 because the operation catalog changed.

## 0.92.0 — Northern Supply Front preview

- Rebalanced the opening to 100,000 personnel and one million BETA. Localized F9 labels show combined strength. The map reports only observed enemy estimates.

- Added Japan1998Front with 25 sectors, eight field positions and seven installation raids.
- Added 40 editable parent formations, four coalition flags and F9 branch counters.
- Added installation damage, transport replacement, airfield reconnaissance and bomber support.
- Added Start-Front92.bat for a separate local campaign without replacing existing settings.
- Fixed a leaked button in the connection report dialog.
- Added supply routes, reconnaissance confidence and fog of war to the director and F9.
- Linked operation support, flank warning and rear attacks to supply and reconnaissance.
- Retained the earlier Japan1998 template for existing saves.

## 0.91.3 — Seawall defense

- Hold the wall command post for 10, 15 or 20 minutes. Seawall supply operations now use the full defense timer and retain their campaign delivery reward.
- Hunt a designated Laser group for wall reinforcements. A Fort-class can guard the target. A late ground attack threatens the command post.
- F9 shows the hunt location, group size, timing and support. Native flight navigation stays active.
- The director recognizes prior 0.91.0 and 0.91.2 radio catalogs when the rest of the saved rules match.

## 0.91.2 — Supply routes and flight navigation

- Removed custom flight waypoints from escorts and attack/defense fallbacks. Optional scouting never redirects the flight.
- Replaced generated truck routes with combat resupply. Protect the relay and intercept the flank. F9 shows the flight kill target and reward threshold.
- Updated the minimum client to 0.91.2 because older maps require convoy coordinates. Upgrade the player mod first.

## 0.91.1 — Connection diagnostics

- F7 displays version compatibility and offers a consent-based local report in English and Spanish.
- Hosts can set the minimum mod in API & TLS. The default still accepts the 0.91 preview.
- Linux hosting prefers an available X1 cross-signed path. Optional telemetry counts TLS handshakes and failures.

## 0.91.0-preview.1 — Final operations

- Keep active flights through a provisional outcome and recalculate control after the last flight. F7 and F9 show the final deadline and reset countdown.
- Add the Online91 preset, flexible end conditions, recurring waves and reclamation of cleared sectors.
- Preserve individual war archives. Optional event logs include accepted flights, rejected reports and end reasons.
- F7 gives localized connection advice without showing server responses or credentials.

## 0.9.0-alpha.13.preview — Server monitoring

- Make the Linux guide portable across forks and generate temporary HTTPS test secrets at runtime.
- Choose the campaign mode with Windows batch launchers without changing saved settings.
- Enable aggregate server telemetry in Setup. Daily JSONL files contain interval metrics and a final sample on clean shutdown.

## 0.9.0-alpha.12.preview — Hosted network traffic

- Add a standalone Linux x64 director and an Ubuntu community playtest guide.
- Stagger hosted board refreshes, slow combat presence and back off on connection failures.
- Compress HTTPS board responses and avoid invalidating unrelated pilots’ boards on claim.

## 0.9.0-alpha.11.preview — Multiplayer impact normalization

- Weight control, casualties and supplies by active participation. Repeated sorties have diminishing impact each day.
- Track combat presence and show sector participation in F9 history. Solo settlement and director battles are unchanged.

## 0.9.0-alpha.10.preview — Asynchronous operations

- Choose singleplayer or multiplayer in Setup or with `--mode`. Modes use separate save paths.
- Independent multiplayer flights receive personal signed operations. Multiple flights can work on one sector without pausing the clock. A shared lobby contributes once.
- Added weighted control changes, resource accounting, relief at low ammo and F9 contribution reports. See [Asymmetric War Delta](docs/CONFIGURATION.md#asymmetric-war-delta).

## 0.9.0-alpha.9.preview — War lifecycle

- Scope generated missions to one director and war. Clear expired offers, preserve untracked edits outside the board and retire old team operations.
- Added console commands `save` and `stop`, verified backup recovery and a configurable 15-minute intermission.
- Upgrade both packages together. Keep your existing state folder and campaign ID.

## 0.9.0-alpha.8.preview — Offline connection recovery

- F7 and F9 open connection help in English or Spanish when offline at the main menu or eligible headquarters. A failed poll closes an open map and offers reconnection.
- Failed connection tests retain the last saved profile. Pending sortie reports block server changes until synchronization finishes.
- The director rules are unchanged. Existing alpha.7 campaigns can continue with the same ID and settings.

## 0.9.0-alpha.7.preview — Expanded fronts

- Separate Mod and Server-Windows-x64 downloads. Remote players install only the mod. Solo and playing hosts need both packages.
- Japan has ten permanent sites and three possible temporary fronts. Kyoto has seven permanent sites and two possible temporary fronts. Additional sites divert and return forces. Japan now requires five key sites and Kyoto requires three.
- F9 supports local PNGs, city and hive symbols, dot markers and zoom-aware labels. See [atlas customization](docs/ATLAS.md).

- Scripted Mission Kit operations with timed relief, flank waves, supply and native objectives. F9 separates sector strength from active limits.
- Revised regional forces for Japan and Kyoto. Start a new campaign with matching client and director builds. See [configuration](docs/CONFIGURATION.md#scripted-operations).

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
