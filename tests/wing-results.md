# Multiplayer result checks

## Hosted lobby regression checks

- The Director self-test runs flights with four through eight registered pilots. Each case omits one guest’s score row. Verify that every pilot gets one engagement and win, the missing row leaves the measured count at zero, and each other pilot receives their own kills. Replaying the result after a restart must leave the totals unchanged. A duplicate peer registration must fail.
- A separate headless Godot check used one host and seven guests over local ENet with simulated Director responses and HUD rows. The host shared automatically, reached **8/8**, then showed **7/8** when one registration was removed. NPC scores were excluded and a reassigned seat lost its mapping.
- An isolated NDIV startup confirmed that host sharing defaults to on. A full multiplayer sortie with live players remains unverified. For that check, compare **Tracked pilots** with the crew before launch, then compare each pilot’s debrief with **F9 → TSF Squadrons**. A confirmed zero and an unmeasured score must remain distinguishable.

## Running the multiplayer checks

Run from the United Front repository with .NET 10, Node.js 22 or newer, and a Godot 4.8 debug-capable console executable available as `godot` on PATH. Use the client and Director from the same checkout.

```powershell
dotnet publish Engine -c Release -o ./test-release
dotnet ./test-release/UnitedFront.dll --self-test
node tests/wing_http.mjs ./test-release/UnitedFront.dll
```

Set `PATH` for the current shell to locate `godot` and `dotnet`. The wing test uses a free loopback port by default. If needed, set `UF_TEST_PORT` to an unused port from 1024 to 65535. The harness generates disposable pilot credentials and supplies `UF_TEST_URL` and `UF_TEST_PILOT` only to the headless host. Do not supply real credentials or server addresses. The harness isolates client profiles and Director state in a temporary folder and passes only the required environment variables to child processes.

The Director self-test uses fresh campaign folders under UF_STATE or the temporary directory. Look for **PASS all 11 stock multiplayer zones** and **PASS all**. The two Sakaigawa bases share one zone. The map cases vary sector control to obtain the intended operation through the normal multiplayer rotation. Repeated Hakata and Oita cases use the ordinary opening sectors. Each campaign has a controlled grade C F-4 order and sufficient J-8 stock. A full-credit win adds 50 percentage points. The second completes one 12-aircraft delivery. A missing human loadout blocks the claim. After sync the retry earns 50 points. Check individual board views as well as the stored fleet because the host can have a valid result while another pilot has stale information.

The HTTP suite starts a temporary loopback Director with disposable tokens and uses a temporary Godot project. It exercises the client with generated mission data and synthetic launch, objective and final HUD inputs. It validates each guest board and downloaded operation, compares support and rank with the host, and checks rejection of inconsistent briefings, wrong file hashes and guest result submissions. It posts the queued result payload twice concurrently, checks every board, and restarts the Director between the fourth claim and settlement. Two separate eight-seat Oita flights then settle concurrently using overlapping lobby peer numbers. The final board must show six wins and zero pending flights. The test discards its temporary profiles on exit.

These tests do not play NDIV through to the end. For a live incident, compare the host launch, contact, result or cancellation, and Director acceptance for the same sortie. Check the pilot’s F7 selection and the supply ticket attached at launch. A victory on another sector does not advance an unrelated order. Never share player tokens or a campaign signing key with a log.

## Stock checks

The primed host test verifies automatic sync, unchanged stock, team membership and the original mission after editing. The Director self-test checks two concurrent wings using the same two aircraft and four guns. It rejects shortages within one lobby, ignores NPCs and floors overlapping losses at zero. Retry results must leave inventory unchanged.

For a live check, join two separate lobbies and select the same equipment. Compare both hangars and Nina’s supply reports before and after launch. A human loss should reduce the inventory seen by both lobbies after settlement. Verify personal equipment returns on disconnect.
