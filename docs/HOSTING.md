# Host a shared front

UnitedFront shares a campaign, resources and mission outcomes. NDIV still handles its own multiplayer sessions. GitHub stores the code and runs the checks. Run one director on a PC or server that stays available to players. Use a trusted group, since results originate on clients.

## First run

1. Install the .NET 10 SDK for a source checkout. Stop the director before entering setup. From the repository root run the command below. In the Windows package use **Setup-UnitedFront.cmd**.

~~~sh
dotnet run --project Engine/UnitedFront.csproj -- --setup
~~~

2. Open **http://127.0.0.1:5090** on that computer and enter the temporary key shown in the console. For a headless host, forward local port 5090 to the same loopback port through SSH. Keep this page private. The key changes each time setup starts.
3. In **Campaign** choose Japan1998 or kyoto98, a campaign ID, mission language, minutes per day and claim lifetime. Under **Scenario rules** edit the starting forces, economy, NPC flights, front nodes, reinforcements, priorities and extensions. Changing templates replaces unsaved rule edits. Use a fresh campaign ID for different rules or language.
4. In **API & TLS** keep the local port at 5088 for the default client. Each player gets 120 requests per minute by default. A 429 response triggers a retry. Leave hosting off for solo play.
5. For a shared campaign, complete the HTTPS and invite steps below. Click **Save configuration**. Stop setup with Ctrl+C. Start **Start-UnitedFront.cmd** or run the following command. The campaign advances while this service runs. Setup and gameplay cannot run together on the same state directory.

~~~sh
dotnet run --project Engine/UnitedFront.csproj
~~~

## HTTPS and invites

- The state directory defaults to the service account's local application data folder under UnitedFront. Set UF_STATE to an absolute private directory to override it. Run setup and play under the same account with the same environment.
- Put a TLS certificate with its private key and intermediate certificates in **hosted.pfx** inside that directory. Supply its password through **UF_PFX_PASSWORD** in the service environment for both modes. Keep the file, environment and backups private. The certificate must cover the domain or IPv4 address and be trusted by every client. An IP connection needs a matching IP subject alternative name.
- Enable hosted connections. Enter a domain or IPv4 address without a scheme or path, then a dedicated TCP port such as 5443. Save checks the certificate name, dates and private key. Check client trust separately. Hosting listens on all interfaces except when the address is 127.0.0.1. Arrange DNS, firewall access and port forwarding as needed. Restrict access to trusted networks. Never forward the local API or setup port.
- Under **Players**, create a unique ID for each contributor. Copy the displayed invite immediately and deliver it privately. Create, rotate and revoke update the host registry immediately, independent of the Save button. Rotate replaces the old token. Revoking does not retroactively clear active claims. The solo identity can only use the loopback API.
- The same player registry applies to all campaigns in a state directory. Use separate state roots and ports for independent groups. Protect the registry, campaign keys and files with OS permissions. The web console never displays existing credentials.

## Guest access

Invite-only is the default. For a trusted group, enable **Allow hosted connections** in **API & TLS**, then check **Allow guests without individual invites**. Save, stop setup and restart the director. Players can choose **Hosted • Guest (no invite)** on F7 and enter just the host and port. HTTPS and certificate verification still apply.

Anyone with network access to this endpoint can affect the war while guests are enabled. Guests use a random local credential and share a rate limit per source IP. They do not appear in the named player list. Use individual invites when you need per-player revocation. Turn off guests and restart to block all guest credentials. Switching back on allows guest connections again.

## Team flights

1. Use alpha.4 on the director and participating clients. Connect independently to the same director. The PC hosting the director can use Local. Enter the same NDIV multiplayer headquarters.
2. The NDIV host selects an available mission sector on F9, then opens **F7 → Team → Share F9 selection**. Give the 12-character code to the pilots in this lobby.
3. Each teammate opens **F7 → Team**, enters the code and selects **Follow leader**. Confirm the mission title and member count. Reopen the native mission board. All players need the required mods.
4. The host launches **Fly** in NDIV. One reservation pays for the flight. Only the leader submits results. Allow time for the host to return and synchronize before choosing another operation.

Teams include the leader and up to seven followers. The code selects one operation on the director. It does not join the game lobby or authenticate a pilot. The director cannot verify lobby membership. Share codes only with your own session. Sharing filters UnitedFront offers without touching unrelated custom missions. The operation remains available to other flights until the leader claims it at launch.

The team closes after settlement or when the offer disappears. Before launch it expires after three minutes without a leader board refresh. Active reservations retain the mission during flight. Use **Leave / stop sharing** to leave or disband before launch. Returning to the main menu requests departure. Team codes are temporary and reset on director restart. Share again for the next operation.

## Connect in the game

Install the [client](INSTALLATION.md) and enable UnitedFront. Press **F7** at the main menu or eligible headquarters, even before F9 is available.

| Mode | Enter |
| --- | --- |
| Local | Local API port, normally 5088. The client reads the solo token from the default Windows state folder. |
| Hosted | Domain or IPv4 address, HTTPS port and your own invite. Example address **front.example.org**, port **5443**. |

Choose **Test & connect**. A successful board request switches the active campaign. Wait for any pending sortie report before switching. Reopen the mission board after switching. Use **F9** at headquarters for the map. Players joining a remote campaign only need the client.

The last successful connection is stored in plaintext in the game's private user directory as uf_connection.json. Protect that profile. To forget it, close NDIV and remove that file. For a custom solo token path use connection.json with token_file and no saved profile. Keep private edits outside the checkout.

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
