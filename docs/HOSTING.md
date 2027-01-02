# Host a shared front

UnitedFront shares a campaign, resources and mission outcomes. NDIV still handles its own multiplayer sessions. GitHub stores the code and runs the checks. Run one director on a PC or server that stays available to players. Use a trusted group, since results originate on clients.

For a dedicated Ubuntu VPS, follow the [Linux playtest guide](LINUX.md).

## Monitoring

[Enable local telemetry and interpret the logs](TELEMETRY.md). Logging is off by default.

## War mode

In Setup choose **Campaign → Mode → multiplayer** for asynchronous contributions. Each independent flight can launch its own operation in the same sector. A shared team still follows the host. **Singleplayer** retains full solo impact and a daily lock per sector. Both modes have independent save folders. [War Delta and launch options](CONFIGURATION.md#campaign-modes)

## First run

1. Install the .NET 10 SDK for a source checkout. Stop the director before entering setup. From the repository root run the command below. In the Windows server package use **Setup-UnitedFront.cmd**.

~~~sh
dotnet run --project Engine/UnitedFront.csproj -- --setup
~~~

2. Open **http://127.0.0.1:5090** on that computer and enter the temporary key shown in the console. For a headless host, forward local port 5090 to the same loopback port through SSH. Keep this page private. The key changes each time setup starts.
3. In **Campaign** choose Japan1998Front, Japan1998 or kyoto98, a campaign ID, mission language, minutes per day and claim lifetime. Under **Scenario rules** edit the starting forces, economy, NPC flights, front nodes, reinforcements, priorities and extensions. Changing templates replaces unsaved rule edits. Use a fresh campaign ID for different rules or language.
4. In **API & TLS** keep the local port at 5088 for the default client. Each player gets 120 requests per minute by default. A 429 response triggers a retry. Leave hosting off for solo play.
5. For a shared campaign, complete the HTTPS and invite steps below. Click **Save configuration**. Stop setup with Ctrl+C. Start **Start-UnitedFront.cmd** or run the following command. The campaign advances while this service runs. Setup and gameplay cannot run together on the same state directory.

~~~sh
dotnet run --project Engine/UnitedFront.csproj
~~~

## Private LAN or VPN

Use 0.93.1 or later for the host director and every joining client. Public HTTPS and private LAN hosting are mutually exclusive. Connect the VPN before starting Setup or the director.

1. Stop the director. Open Setup and choose multiplayer in Campaign.
2. Under API & TLS, check **Private LAN / VPN**. Select the host computer’s LAN or VPN IPv4 address. Enter each friend's address on that same network, separated by commas. Only exact source addresses are accepted. Leave the port at TCP 5089 unless occupied.
3. Save and close Setup. Start the multiplayer director. Allow the selected TCP port only for those peers on that network in the host firewall. Keep ports 5088 and 5090 local. Never forward the private port to the public internet.
4. On the host PC use F7 Local. Friends use **F7 → Private LAN / VPN**, the host IPv4 and port. No invite or hosted.pfx is needed. Join the same NDIV lobby for a shared sortie.
5. Update the list and restart if addresses change. If a peer is denied, check which address the VPN presents. Avoid shared relays or source translation that make multiple players appear as one address.

Private mode uses HTTP. The allowed addresses can affect the war and traffic can be read or altered on an untrusted network. Use a trusted LAN or encrypted VPN. Private clients generate separate LAN identities. Public invite credentials and solo credentials are rejected on this port.

Supported host addresses are private IPv4 ranges, shared 100.64.0.0/10 addresses and 26.x addresses on adapters identified as Radmin. A VPN with other address ranges or a public tunnel URL requires HTTPS hosting. Private mode does not set up the VPN itself.

## HTTPS and invites

- The state directory defaults to the service account's local application data folder under UnitedFront. Set UF_STATE to an absolute private directory to override it. Run setup and play under the same account with the same environment.
- Put a TLS certificate with its private key and intermediate certificates in **hosted.pfx** inside that directory. Supply its password through **UF_PFX_PASSWORD** in the service environment for both modes. Keep the file, environment and backups private. The certificate must cover the domain or IPv4 address and be trusted by every client. An IP connection needs a matching IP subject alternative name.
- Enable hosted connections. Enter a domain or IPv4 address without a scheme or path, then a dedicated TCP port such as 5443. Save checks the certificate name, dates and private key. Check client trust separately. Hosting listens on all interfaces except when the address is 127.0.0.1. Arrange DNS, firewall access and port forwarding as needed. Restrict access to trusted networks. Never forward the local API or setup port.
- Under **Players**, create a unique ID for each contributor. Copy the displayed invite immediately and deliver it privately. Create, rotate and revoke update the host registry immediately, independent of the Save button. Rotate replaces the old token. Revoking does not retroactively clear active claims. The solo identity can only use the loopback API.
- The same player registry applies to all campaigns in a state directory. Use separate state roots and ports for independent groups. Protect the registry, campaign keys and files with OS permissions. The web console never displays existing credentials.

## Guest access

Invite-only is the default. For a trusted group, enable **Allow hosted connections** in **API & TLS**, then check **Allow guests without individual invites**. Save, stop setup and restart the director. Players can choose **Hosted • Guest (no invite)** on F7 and enter just the host and port. HTTPS and certificate verification still apply.

Anyone with network access to this endpoint can affect the war while guests are enabled. Guests share a rate limit per source IP. They do not appear in the named player list. Use individual invites when you need per-player revocation. Turn off guests and restart to block all guest credentials. Switching back on allows guest connections again.

### Hosted guest migration (unreleased)

Update players and the director together between flights. Stop the director and back up its entire state directory. Keep the engine key, campaign ID, roster and any retirement markers together when moving or restoring the campaign.

1. Close NDIV before updating. Keep the existing connection profile. Reconnect through F7 using the same hosted guest address and port.
2. The director can exchange an existing guest pilot’s old credential once. The first successful exchange keeps that pilot’s scores and squadron. The old credential then expires. Shared copies cannot split past results.
3. Open F9 → TSF Squadrons and check the highlighted row. A missing, rejected or previously exchanged credential can lead to a new anonymous record. A matching nickname alone cannot recover a record.

The client stores a separate guest credential for each HTTPS URL. Switching between a domain and its IP can create separate profiles. Treat the connection profile and pilot files as private. Keep them out of bug reports and public archives. Named invitations and private LAN sessions follow their existing login flows.

## Team flights

1. Use matching releases for the director and all clients. Connect to the same director and join the same NDIV multiplayer headquarters.
2. The host accepts a mission through **F9 → Rei**. Browsing sectors leaves the flight unchanged. **Auto-share accepted order as host** is on by default in Mods. If disabled, use **F7 → Team → Share F9 selection** after acceptance.
3. **Automatically follow lobby host** is enabled by default. Allow several seconds for the guest to request the current offer. The preference persists locally. To join manually, turn it off and enter the current code in **F7 → Team → Follow leader**.
4. Wait for **Tracked pilots** to match the lobby size, including the host. For a full flight, look for **8/8**. If a pilot is missing, check their Director connection and **F7 → Team** status. Resolve any mismatch before launch. The count is advisory and does not block takeoff.
5. Confirm the mission title and let the host launch. Only the host claims the operation and submits the result. To stop following the current mission, choose **Leave**. The next shared operation can sync automatically.

The updated Director checks which registered peers are present at launch. A missing debrief row leaves that pilot’s kills unmeasured while preserving their engagement and outcome. Older Directors show the registered team size and need a matched debrief row to credit a guest. See [squadron results](ATLAS.md#tsf-squadrons).

Both modes require a fresh response from the authority on the current Godot connection. The director checks a private random value associated with the share. The code alone cannot join a team. This is a trusted-client check. It cannot independently prove NDIV membership against a modified client. If lobby messaging is unavailable or the network authority differs from the lobby host, joining fails closed. Direct, relayed and split-flight NDIV sessions still need live testing.

## Mission timeout

Under **Campaign** set **Mission timeout (minutes)** and **Timeout outcome**, save and restart the director. New installations default to 90 real minutes and discard. Existing saved settings override the defaults. A reservation keeps the deadline assigned when accepted. The campaign day waits for outstanding claims even when its clock reaches zero.

- **discard** retires that operation. Multiplayer can issue a replacement immediately. No result, control change, casualties or ammo expenditure is recorded.
- **failed** applies a normal loss once, including ammo cost, control penalty and modeled NPC attrition. No unobserved kills are credited.

Explicit aborts follow the same policy immediately. A lost connection or rejected result leaves an accepted claim pending until it expires. A mission never claimed cannot be scored. Late results are rejected. A team share before launch expires at the configured time or when the offer disappears, without a battle penalty. Sharing does not reserve a sector. Manual and automatic teams support up to eight pilots and must be formed again after restarting the director.

## Connect in the game

Install the [client](INSTALLATION.md) and enable UnitedFront. Press **F7** at the main menu or eligible headquarters, even before F9 is available.

| Mode | Enter |
| --- | --- |
| Local | Local API port, normally 5088. The client reads the solo token from the default Windows state folder. |
| Hosted | Domain or IPv4 address, HTTPS port and your own invite. Example address **front.example.org**, port **5443**. |

Choose **Test & connect**. A successful board request switches the active campaign. Wait for any pending sortie report before switching. Reopen the mission board after switching. Use **F9** at headquarters for the map. Players joining a remote campaign only need the client.

The last successful connection is stored in plaintext in the game's private user directory as uf_connection.json. Protect that profile. To forget the last connection, close NDIV and remove that file. The upcoming guest update also stores credentials in `uf_pilot_*.json`. Removing those files can lose access to the associated records. For a custom solo token path use connection.json with token_file and no saved profile. Keep private edits outside the checkout.

## Recovery

Web settings are saved as settings.json in the state directory and override director.json. Back up the state directory before changing rules. To return to file defaults, stop the service and move settings.json to a private backup. Restore matching rules for existing saves. Hosted mode requires the certificate and environment at every start. Never publish the state directory.

## Connection checklist

| Symptom | What to check |
|---|---|
| Setup key rejected | Use the key from the running setup process. Reopening setup generates another key. |
| Setup succeeds but players cannot join | Exit setup, start the director and confirm the HTTPS endpoint appears in the console. Verify network reachability from another computer. |
| Local works but hosted fails | Match the certificate to the exact name players enter. Check the private key, expiry, issuer trust and forwarded TCP port. Use a named invite. |
| Player lost access after rotation | Enter the replacement invite in F7. A blank invite for the same address can reuse the saved credential. |
| Settings appear unchanged | Verify the service account and UF_STATE. Web settings override director.json. A pre-existing day retains its deadline. |

For support, include the preview version, scenario, connection mode and sanitized error text. Never attach a full profile, settings directory, PFX, invite, setup key or raw authorization header.

### Interface language

Choose **Interface language** in **F7**, even while disconnected. The **F9** map shares this preference. Changing languages there also updates the connection menu. Mission objectives use the host's campaign language.

## Hosted traffic

HTTPS clients stagger board checks every 60–90 seconds while idle and every 20–30 seconds with F9 open or a team joined. Local HTTP clients keep their configured poll interval. Mission expiry clears old offers immediately and spreads hosted refreshes over 0.5–6 seconds. Claims, results and team actions bypass normal polling. Network failures trigger exponential backoff with jitter. HTTP 429 delays the next attempt by at least 61 seconds.

Combat suspends board checks. Deployed pilots send an empty presence POST every 60–75 seconds. Presence expires after three minutes. Hosted board requests support gzip and the known revision shortcut. A separate pilot claiming a mission no longer invalidates your multiplayer board.

These intervals reduce bursts. Size hosting limits for concurrent players, including guests sharing a public IP. Monitor HTTP 429 responses and your provider’s traffic policies.

## F7 troubleshooting

Enter a domain or IPv4 address without a scheme, port or path, then enter the port separately. A DNS error suggests checking spelling. On timeout verify connectivity and ask the host to check the inbound rule or router forwarding if hosting behind NAT. Joining players need no inbound forwarding. For a secure connection error check the device clock, certificate and exact host name. Confirm the invite or guest mode after access denial. Wait at least a minute after a rate limit. F7 never displays a raw server response.

## Connection diagnostics

After a connection attempt, F7 shows the mod and director versions with their respective minimums. A failed manual test takes precedence over background checks until you retry. **Unverified** means compatibility could not be confirmed. A failed handshake prevents any version exchange. Check the server address and port, device time and system updates, then ask the host to verify the certificate chain.

Choose **Connection report** and read the disclosure. Cancel leaves the preview empty. Generate builds a local preview using the last F7 result or automatic board check. It makes no new network request. The report includes the attempt source, UTC generation time, OS family, numeric Godot and mod versions, reported director version and minimums, connection mode, compatibility, TLS result, HTTP status and a fixed outcome category. A question mark means unavailable. HTTP 0 means no usable status. TLS unknown means there was no conclusive handshake result.

The report omits addresses, names, paths, tokens, player IDs, raw headers, response bodies and certificate contents. It cannot identify the exact certificate error. Closing clears the preview. Copying places text on the system clipboard, which may retain history. Sharing is manual.

Use matching 0.202.0 builds for squadron statistics. The 25-sector preset enables [scenario rotation](CONFIGURATION.md#scenario-rotation). Finish flights before changing scenarios. Load the 25-sector preset in Setup for a separate multiplayer campaign with 90 two-hour days.
