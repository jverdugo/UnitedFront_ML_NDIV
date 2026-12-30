# Unattended map survey

Use Windows with Node.js 22+, a trusted NDIV installation with its Mission Kit, and at least 6 GB free in the temporary directory. Run from the repository root.

```powershell
node Tools/Survey/check.mjs
node Tools/Survey/scan.mjs "GAME_DIRECTORY" "SURVEY_OUTPUT" --zone=kitayama
node Tools/Survey/scan.mjs "GAME_DIRECTORY" "SURVEY_OUTPUT" --probe
```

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

The second command expects a single checks directory from a completed --self-test using the staged chart and the supplied profiles. It checks 75 sorties across 11 zones, including all three launch choices. A sheet missing from the installed game can produce a nonzero scan exit even when another template supplied usable terrain. Check the index and keep unsupported bases out of the map lists. See [rotation settings](../../docs/TERRAIN.md).
