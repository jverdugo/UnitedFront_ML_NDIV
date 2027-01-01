# Unattended map survey

Use Windows with Node.js 22+, a trusted NDIV installation with its Mission Kit, and at least 6 GB free in the temporary directory. Run from the repository root.

```powershell
node Tools/Survey/check.mjs
node Tools/Survey/scan.mjs "GAME_DIRECTORY" "SURVEY_OUTPUT" --inventory
node Tools/Survey/scan.mjs "GAME_DIRECTORY" "SURVEY_OUTPUT" --zone=kitayama
node Tools/Survey/scan.mjs "GAME_DIRECTORY" "SURVEY_OUTPUT" --probe
```

Run `--inventory` to compare the installed game's non-training mission zones with Mission Kit sheets and reachable campaign map profiles. It uses an isolated game copy and records identifiers and file digests. Review `coverage.json` for unmatched zones. Unassigned terrain records have no matching playable mission or sheet. The report lists their display names, terrain filenames and whether a separate tunnel layout exists. A surface candidate still needs a game-supported operation base before it can be surveyed in flight. A tunnel layout needs separate navigation handling. Check generated operations with the Mission Kit validator separately.

## Optional surface charts

Run `node Tools/Survey/scan.mjs "GAME_DIRECTORY" "SURFACE_OUTPUT" --surface --refresh` in a separate output directory. The scanner stages the [surface pack](../../Optional/README.md) in its isolated game copy. Compare the two entries in the resulting terrain.json with the matching keys in Engine/terrain.json. Keep the other charts intact. Inventory describes the stock install separately. Mission validation loads the optional bases for the corresponding generated operations.

Black Marrow is paused and uses NDIV’s native underground layout. The scanner records it without placing surface armor or building a height chart.

For scheduled discovery, use Windows Task Scheduler with node.exe as the program, the repository as the working directory and the last command's arguments starting with Tools/Survey/scan.mjs. Run after game updates or nightly with overlapping runs disabled. No resident process is needed. Use a dedicated output directory outside the game and repository. Leave out --zone to discover new zones. Use --refresh to override the cache. A full probe run can take hours.

Each run reads MISSION_KIT/operations/*.json and groups sheets by zone. It copies the executable, base pack, optional NDIV_patch.pck and swarm runtime to temporary storage on demand, uses an isolated profile with mods disabled, then removes the temporary game copy. Free-roam sheets can supply reference terrain only. Maps lacking operation sheets or requiring additional mod assets need separate integration.

- index.json records inventory, failures and SHA-256 digests for all runtime files. Adding, replacing or removing a patch invalidates cached zone surveys. Staged files are verified again before launch. Exit code 1 signals failures or an empty inventory. Review the latest index before using older per-zone files.
- zone-NAME/terrain.survey holds sampled heights, surface types, obstacle bounds and road data. Keep this private.
- zone-NAME/network.json records sites, connected cells, corridors, defensive lines, supply paths and operation results. Missing orientation uses south for exploration only. Review entries without a known matching friendly side or adequate sites.
- terrain.json stages compact charts. Single-zone runs suffix the index and chart filenames with the zone. Without --probe, new charts have no moving armor. Probes use two MBT groups and one single truck when three candidates exist. Only observed four-MBT results can produce moving lanes. An unsuccessful movement remains in the report for investigation.

Cache keys include executable and pack sizes and timestamps, operation sheets, chart configuration, scanner code and probe mode. Use --refresh after native library changes. Failed launches are retried on the next run. A movement failure is a completed observation and requires --refresh to repeat.

Review staging against [the placement rules](../../docs/TERRAIN.md). A new chart may use different sites from an existing curated chart. Keep tested coordinates and evidence together. The scanner never installs output or adds mission templates to the director. Register a suitable operation and matching origin separately, then validate the generated variants with Mission Kit before release.

## Wide-area rotation

The observer also records formation pads across the wider terrain. The deployment profiles use a separate compilation step to preserve existing measured routes and local sites.

```powershell
node Tools/Survey/expand.mjs "SURVEY_OUTPUT" "STAGED_CHART.json"
node tests/mission-rotation.mjs "DIRECTOR_SELF_TEST_OUTPUT"
```

The second command expects a single checks directory from a completed --self-test using the staged chart and the supplied profiles. It checks 75 surface sorties across 11 zones, all three surface launch choices and the exclusion of Black Marrow. Pass the installed Mission Kit path as a second argument to compare Sakaigawa batteries and pods against the current native herd locations. A sheet missing from the installed game can produce a nonzero scan exit even when another template supplied usable terrain. Check the index and keep unsupported bases out of the map lists. See [rotation settings](../../docs/TERRAIN.md).

## Alternate flight approaches

Both scan and expand use `axes.mjs`. Each axis may have an `alternate`, a zero-based index into the same zone's axes. The nearest qualifying cross-front leg must span 950–6,500 m from screen to alternate ridge, separate the ridges by at least 1,200 m and the gates by 1,000 m, and keep the alternate gate 2,000 m from launch. Missing links are valid. Recompute the indices with `linkAxes` whenever axes are reordered. The director uses these points for optional patrols and to vary sector approaches. Existing measured armor lanes remain independent.

## Build tactical charts

Run these commands from the repository root with an isolated working directory. Set the paths to a local NDIV installation and a writable scratch directory outside the repository.

```powershell
$game = Read-Host 'NDIV installation directory'
$work = Join-Path ([System.IO.Path]::GetTempPath()) ('uf-survey-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work | Out-Null
node Tools/Survey/check.mjs
node Tools/Survey/scan.mjs $game "$work\scans" --curated
node Tools/Survey/enrich.mjs "$work\scans" "$work\tactics.json"
```

The curated scan uses the registered operation bases in Engine/maps. A different mission sheet in the same zone can provide the friendly direction. Run without --curated for discovery. Survey.gd records ground at 10 m intervals inside the local 4 km square and 50 m intervals across the 24 km square. The scanner caches obstacle tops, road segments and deployment pads. The compiler checks zone, center, survey digest and manifest membership before using these files. Keep raw surveys private.

Review the index, particularly missing sheets. The compiler leaves existing terrain.json sites, flight axes, defensive lines and measured armor lanes untouched. Compare the staged tactics.json with Engine/tactics.json before publishing. The .NET project includes the latter in its output. A missing chart leaves the original template selection available. Older scans without the wide grid must be regenerated.

## Compare operations and inspect routes

When two operations share a zone but place different obstacles, pass a second complete scan directory to expand. It keeps only launch pads present in both surveys and checks flight clearance against both obstacle sets. Existing sites, lines and measured armor lanes stay in the chart. Review the staged changes before replacing Engine/terrain.json and rebuilding the tactical data.

```powershell
node Tools/Survey/expand.mjs "$work\scans" "$work\combined.json" "$work\other-scans"
node Tools/Survey/report.mjs Engine/tactics.json "$work\Terrain.html"
```

Open Terrain.html locally. Select a zone and flight, then use Inspect center to compare wave approaches, reserve routes and road junctions. Observed spawns confirm deployment only. The viewer embeds the compiled data, so regenerate it after each rebuild.

## Validate generated missions

Build the director and run --self-test with a disposable UF_STATE. Pick a checks directory containing variant-*.json. The validator accepts a single file or a checks directory. It uses NDIV in headless mode with mods disabled, a fresh profile and separate logs for each mission.

```powershell
$validator = (Resolve-Path Tools/Survey/validate.mjs).Path
Push-Location $game
node $validator $game $checks "$work\checks" --limit=3
node $validator $game $candidate "$work\opening" --opening
node $validator $game $candidate "$work\full" --fly
Pop-Location
node Tools/Survey/enrich.mjs "$work\scans" "$work\reviewed.json" "$work\opening" "$work\full"
```

Without a flight flag, only the installed game's checker runs. An opening runs up to 9,600 fixed physics frames. A full simulation requests 20 minutes with a 90,000-frame ceiling and a 30-minute wall timeout. A stopped report is partial. Read validation.json for actual duration, reported players, observed wave counts, pending objectives, supply warnings and pressure indicators. An AI pilot can miss optional branches. A group whose activation or first scheduled launch falls outside the run has no evidence of failure. Times and losses are diagnostic. No result enters the campaign or changes mission difficulty automatically.

Optional evidence directories are for the same game build as the scan. The compiler verifies the staged file hash and the report's mission identity. A launch within 100 m of the declared spawn heading for the same target earns a small preference on that operation base. This establishes deployment only. A trace without a simulation report is diagnostic and cannot promote a route.
