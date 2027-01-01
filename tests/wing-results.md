# Multiplayer result checks

Run from the United Front repository with .NET 10, Node.js 22 or newer, and a Godot 4.8 debug-capable console executable available as `godot` on PATH. Use the client and Director from the same checkout.

```powershell
dotnet publish Engine -c Release -o ./test-release
dotnet ./test-release/UnitedFront.dll --self-test
node tests/wing_http.mjs ./test-release/UnitedFront.dll
```

The Director self-test uses fresh campaign folders under UF_STATE or the temporary directory. Look for **PASS all 11 stock multiplayer zones** and **PASS all**. The two Sakaigawa bases share one zone. The map cases vary sector control to obtain the intended operation through the normal multiplayer rotation. Repeated Hakata and Oita cases use the ordinary opening sectors. Each campaign has a controlled grade C F-4 order and sufficient J-8 stock. A full-credit win adds 50 percentage points. The second completes one 12-aircraft delivery. The mixed wing earns 2.5 points on a fresh order. Check individual board views as well as the stored fleet because the host can have a valid result while another pilot has stale information.

The HTTP suite starts a temporary loopback Director with disposable tokens and uses a temporary Godot project. It exercises the client with generated mission data and synthetic launch, objective and final HUD inputs. It validates each guest board and downloaded operation, compares support and rank with the host, and checks rejection of inconsistent briefings, wrong file hashes and guest result submissions. It posts the queued result payload twice concurrently, checks every board, and restarts the Director between the fourth claim and settlement. Two separate eight-seat Oita flights then settle concurrently using overlapping lobby peer numbers. The final board must show six wins and zero pending flights. The test discards its temporary profiles on exit.

These tests do not play NDIV through to the end. For a live incident, compare the host launch, contact, result or cancellation, and Director acceptance for the same sortie. Check the pilot’s F7 selection and the supply ticket attached at launch. A victory on another sector does not advance an unrelated order. Never share player tokens or a campaign signing key with a log.

## Nina reservation checks

The host regression in `primed_host.gd` runs inside `wing_http.mjs` after the leader shares a mission. It feeds the accepted operation into telemetry before contact, confirms a J-8 against the running Director, requests an early renewal, cancels and checks the original stock and team. The test uses a minimal ready room and hangar. Priming creates a verified trace before combat. The client must keep processing stock replies while preserving the mission file and sortie ID. The exception ends at launch or contact.

An isolated NDIV client and a second authenticated HTTP pilot used a local multiplayer Director. The test campaign started with 12 A-10Cs and 60 Type 87s. Each pilot mounted two guns. These are test quantities only. Use a disposable campaign and compare the free counts in `global_stock`.

| Action | Free A-10Cs | Free Type 87s |
| --- | ---: | ---: |
| Choose an aircraft without confirming | 12 | 60 |
| Confirm the first pilot | 11 | 58 |
| Confirm the second pilot | 10 | 56 |
| Renew and return from Supply report to TSF Supply | 10 | 56 |
| Cancel the first pilot | 11 | 58 |
| Cancel the second pilot | 12 | 60 |
| Confirm again and cancel while the reply is pending | 12 | 60 |

The first pilot kept the same hold across both windows. The test requested an early renewal and received HTTP 204. A separate race between 13 HTTP pilots produced 12 reservations and one rejection. All stock returned after cancellation. A rejected gun replacement and a delayed release of an older hold left the current reservation intact.

With one A-10C free, two NPC requests could share that model. A human could reserve the last copy. Both NPC assignments disappeared while it was held and returned when it was released. An unavailable NPC F-22 did not block a human A-10C. The Director self-test also checks mixed human credit, NPC exclusion, lease expiry and handoff to a launched sortie.

For layout checks, open Nina’s desk, the first and last TSF pages, and the first and last report pages. The NDIV renderer produced 60 captures with simulated inventory across English and Spanish at 800×600, 1024×576, 1280×720, 1366×768, 1920×1080 and 2560×1080. Check the long renewal error, translated help and fixed controls. Keep raw profiles, credentials, local paths and logs out of the repository.

## Direct hangar after Prime Mission

Two isolated NDIV instances on one computer joined the same game lobby with separate guest profiles on a live multiplayer Director. The host primed an accepted mission through the native board. Host telemetry verified the operation and the client logged receipt of the prime. Both pilots selected a J-8 and two Type 87s directly in the hangar. The same counts appeared from both pilots’ server views in two completed runs.

| Checkpoint | Free J-8 | Free Type 87 | Test holds |
| --- | ---: | ---: | ---: |
| Primed | 20 | 54 | 0 |
| Host confirmed and reopened | 19 | 52 | 1 |
| Client confirmed and reopened | 18 | 50 | 2 |
| Both renewed | 18 | 50 | 2 |
| Host released | 19 | 52 | 1 |
| Client released | 20 | 54 | 0 |

Both renewal requests returned HTTP 204 and the reservation IDs stayed unchanged. The test pilots left the team with no holds. An earlier run lost the host connection before confirmation. The cause remains unknown. With the background menu disabled in the test harness, both safe and default rendering runs completed. The live checks ended before launch.

The hangar layout checks covered draft, shortage and reserved states in English and Spanish at 800×600, 1000×640, 1280×720, 1920×1080, 2560×1080 and 3440×1440. The panel cleared the equipment column and footer in 36 captures. It hid during weapon selection and on other tabs.

## Personal equipment settlement

Run the Director self-test above against isolated state. It checks personal host and wing losses, a surviving personal pilot, changes to F7 after launch, reserved and deployed aircraft, grade order, depleted inventory and replayed results.

A separate isolated HTTP test restarted the Director after launch and submitted the same mixed-flight result concurrently. Two personal losses and one issued J-8 with one Type 87 removed three aircraft and one gun. The equally graded starter pool lost two F-4Js from its largest free reserve. Reaver pressure rose by five points. Duplicate peers and an unknown peer added nothing. The Director recorded one result. The live campaign was never used for loss testing.
