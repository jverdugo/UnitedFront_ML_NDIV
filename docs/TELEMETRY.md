# Server monitoring

Stop the director. Run **Setup-UnitedFront.cmd** (Linux users can follow [private setup](LINUX.md)). Under **03 API & TLS → Server telemetry**, tick **Write aggregate logs**, choose a whole number of minutes from 1 to 1440 and save. Restart the director. Logging defaults to off. The initial interval is 30 minutes. Clearing the checkbox stops new sampling after restart and leaves existing files intact.

On Windows choose **Start-singleplayer.bat** for full solo impact or **Start-multiplayer.bat** for normalized operations. These override the mode for that run only. Both use saved network settings. Check hosted access before launching. Each mode uses separate campaign saves. Run one director per state directory.

## Files

Each interval adds one JSON object to `telemetry/<mode>-YYYY-MM-DD.jsonl` under UF_STATE. Windows defaults to `%LOCALAPPDATA%\UnitedFront`. The Linux guide uses `/var/lib/unitedfront`. Dates and timestamps are UTC. The director writes a partial interval on graceful shutdown. A crash can lose the unfinished interval. A failed write reports a warning and skips that sample. Archive or delete older logs manually. No automatic upload or retention policy is enabled.

## Squadron visibility

Each interval reports `counts.squadron_hides`, `counts.squadron_restores` and `counts.squadron_hiding_players`. A pilot who hides two squadrons and restores one in the same interval contributes two hides, one restore and one distinct pilot. A pilot can count again in a later interval. These best-effort reports measure actions, so subtracting restores from hides cannot tell you how many squadrons are currently hidden. The client sends no target squadron ID or name. The hide list stays on the player’s device.

## Interpretation

- **seconds, day, shutdown** give actual sample duration, ending war day and partial shutdown flag. A sample may cross a war day or rotation.
- **working_set_bytes, managed_bytes, cpu_cores** give ending process working set, approximate managed memory and average CPU cores consumed during the interval. One fully used core is 1.0.
- **clients** counts unique authenticated identities seen during the interval, including board checks. **slots** counts pilots reserved at the end, including wing members. **flights** counts outstanding claims. **counts.peak_slots** is maximum concurrent occupancy. These are director reservations, not NDIV lobby capacity.
- **counts.requests, boards, pulses, errors, limited, unauthorized** count completed HTTP requests, board checks, presence posts, HTTP 400+ responses, 429 and 401 respectively. **avg_ms** measures mean server processing time. **counts.request_body_bytes** sums declared Content-Length, excluding unknown lengths. **counts.response_body_bytes** measures encoded payload including compression. Neither includes headers or TLS overhead.
- **counts.generated** counts generated plans including board rebuilds. **counts.claims** counts new reservations. **counts.results, wins, raw_kills, credited_kills, control_change** cover committed settlements, including configured failure penalties. Discards and duplicate submissions add no result. Control is signed.
- **generated_per_min, results_per_min, normalized_per_min** use actual elapsed time. **mean_weight** is the mean multiplayer settlement multiplier, null when none occurred. For multiple samples divide total **counts.weight_sum** by total **counts.normalized**. Avoid averaging interval averages.

No tokens, IPs, pilot names or mission bodies are written. Keep aggregate logs private and review them before sharing.

## Export a Windows summary

~~~powershell
$root = if ($env:UF_STATE) { $env:UF_STATE } else { "$env:LOCALAPPDATA\UnitedFront" }
Get-Content "$root\telemetry\*.jsonl" | ForEach-Object { $_ | ConvertFrom-Json } |
  Select-Object utc,mode,day,seconds,clients,slots,flights,working_set_bytes,cpu_cores,avg_ms,generated_per_min,results_per_min,normalized_per_min,mean_weight,@{Name='peak_slots';Expression={$_.counts.peak_slots}},@{Name='out_bytes';Expression={$_.counts.response_body_bytes}} |
  Export-Csv "$root\telemetry\summary.csv" -NoTypeInformation
~~~

## Flight events

With telemetry enabled, the server also writes immediate JSON Lines under `telemetry/events/<mode>-YYYY-MM-DD.jsonl`. Match `war` and the short hashed `flight` reference across claim, first observed combat heartbeat, completion, abort, timeout, penalty and rejected result. A first heartbeat is evidence of presence and may repeat after restart. Missing heartbeats do not prove that a mission never started.

Look for `final_operations`, `war_ended`, `war_resumed` and `war_started`. The final decision records the reason and held count. A new war event references its predecessor in detail. Compare with the signed archive before attributing a loss to a rejected mission.

Claim and result rejection events use reason codes, including unavailable offers, invalid results, expired or missing reservations, ended wars and HTTP failures. HTTP-level failures may have no flight reference. Per interval the first 100 combined rejections receive individual entries. Aggregate counters continue after that limit. Logs omit addresses, pilot IDs, request bodies and credentials. Keep them private.

With aggregate telemetry enabled on a hosted director, counts.tls_handshakes includes completed handshake attempts observed by Kestrel. counts.tls_failed counts those with an error tag. These are connections, not unique players. A failure may come from unrelated traffic. No peer identity or TLS error text is written by these counters.
