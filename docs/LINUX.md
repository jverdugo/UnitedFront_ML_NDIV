# Invite-only community playtest on Ubuntu

The director hosts campaign state and mission generation. Players use NDIV for the actual co-op lobby. Start with 3–5 trusted testers. This is a suggested trial size, not a measured capacity. Clients report mission outcomes.

## Provision a VPS

Choose Ubuntu 24.04 LTS on x86-64 with 1 vCPU and at least 1 GiB RAM for a small trial. Use SSH keys. On a dedicated host allow inbound TCP 22 from your admin IP, 80 for certificate validation and 5443 for players. Leave 5088 and 5090 private. Allow outbound downloads and DNS. Point a DNS-only A record for your chosen hostname at the public IPv4 address and wait for it to resolve. Remove any incorrect AAAA record.

Connect with your own SSH administrator account and use a privileged shell on the VPS. In the project’s GitHub Releases page, locate the matching preview and copy the **Server-Linux-x64.zip** asset link. Use the public release link without query parameters. The release includes .NET. The download check detects a corrupt archive.

~~~bash
set -e
read -rp "Public DNS hostname (no scheme or port): " HOST
read -rp "Public GitHub release ZIP URL: " url
[[ "$url" =~ ^https://github\.com/[a-zA-Z0-9_.-]+/[a-zA-Z0-9_.-]+/releases/download/v[0-9A-Za-z.-]+/UnitedFront-v[0-9A-Za-z.-]+-Server-Linux-x64\.zip$ ]] || exit 1
base=${url%/*}
archive=${url##*/}
apt-get update
apt-get install -y curl unzip certbot openssl ca-certificates libicu74 libssl3t64 zlib1g
useradd --system --home-dir /var/lib/unitedfront --shell /usr/sbin/nologin unitedfront
install -d -m 700 -o unitedfront -g unitedfront /var/lib/unitedfront
install -d /opt/unitedfront
cd "$(mktemp -d)"
curl -fLO "$base/$archive"
curl -fLO "$base/SHA256SUMS.txt"
grep -F "  $archive" SHA256SUMS.txt | sha256sum -c -
unzip -q "$archive" -d /opt/unitedfront
chmod 755 /opt/unitedfront/Engine/UnitedFront
certbot certonly --standalone --cert-name "$HOST" -d "$HOST"
~~~

## Prepare HTTPS

Keep the private key and state directory off GitHub. This hook exports the renewed certificate to the service account using a private file with an empty PFX password. The hook restarts an active director after renewal, briefly interrupting connections.

~~~bash
echo "$HOST" > /etc/unitedfront-host
install -d /etc/letsencrypt/renewal-hooks/deploy
hook=/etc/letsencrypt/renewal-hooks/deploy/unitedfront
cat > "$hook" <<'EOF'
#!/bin/sh
set -eu
cert=/etc/letsencrypt/live/$(cat /etc/unitedfront-host)
[ "$RENEWED_LINEAGE" = "$cert" ] || exit 0
umask 077
tmp=$(mktemp)
trap 'rm -f "$tmp"' EXIT
openssl pkcs12 -export -inkey "$cert/privkey.pem" -in "$cert/fullchain.pem" -out "$tmp" -passout pass:
install -m 600 -o unitedfront -g unitedfront "$tmp" /var/lib/unitedfront/hosted.pfx
if systemctl is-active --quiet unitedfront.service; then systemctl restart unitedfront.service; fi
EOF
chmod 700 "$hook"
RENEWED_LINEAGE="/etc/letsencrypt/live/$HOST" "$hook"
systemctl enable --now certbot.timer
cd /opt/unitedfront/Engine
runuser -u unitedfront -- env UF_STATE=/var/lib/unitedfront ./UnitedFront --setup
~~~

Leave setup running. From a second terminal on your PC run the following with the same hostname.

~~~bash
read -rp "SSH destination (your account and hostname): " destination
ssh -N -L 5090:127.0.0.1:5090 "$destination"
~~~

Open http://127.0.0.1:5090 locally and enter the temporary console key. Choose **Load 25-sector front**, confirm multiplayer and a fresh campaign ID, then save. The expanded preset uses 90 two-hour days, a 90-minute mission timeout and a 30-minute reset delay. The war advances even with no participants. Enable hosted HTTPS using the DNS name without a scheme and port 5443. Disable guest access, create one invite per tester and send each token privately. Save and stop setup with Ctrl+C. Close the tunnel. Reconnect over SSH if necessary.

## Start the director

~~~bash
cat > /etc/systemd/system/unitedfront.service <<'EOF'
[Unit]
Description=UnitedFront War Director
After=network-online.target
[Service]
User=unitedfront
WorkingDirectory=/opt/unitedfront/Engine
Environment=UF_STATE=/var/lib/unitedfront
ExecStart=/opt/unitedfront/Engine/UnitedFront
Restart=always
RestartSec=10
UMask=0077
NoNewPrivileges=yes
[Install]
WantedBy=multi-user.target
EOF
systemctl daemon-reload
systemctl enable --now unitedfront
systemctl status unitedfront --no-pager
journalctl -u unitedfront -n 30 --no-pager
~~~

From outside the VPS, set `HOST` to your public DNS name and run `curl -i "https://$HOST:5443/v1/board"`. Expect HTTP 401 without an invite. A certificate error or timeout needs investigation before inviting players. Verify renewal with `certbot renew --dry-run`.

## Upgrading an existing service to 0.92.0

- Wait for active flights to finish. Download the matching Linux archive and verify its checksum as above. Extract into a separate directory, set the executable bit and keep the old application folder.
- Stop the service and back up the state directory privately, including settings, keys and campaigns. Replace only the application files. Keep the existing service unit and state location.
- To resume the existing campaign, start the service without changing the settings. For the new front, open the loopback setup interface through the SSH tunnel, select **Load 25-sector front**, review the campaign ID, hosting and TLS settings, save and exit setup. The previous save remains separate. For the legacy Online91 trial run the following once while stopped. It updates settings, preserves network and guest options, enables telemetry every ten minutes and leaves the previous campaign on disk.

~~~bash
cd /opt/unitedfront/Engine
runuser -u unitedfront -- env UF_STATE=/var/lib/unitedfront ./UnitedFront --apply-online91
~~~

- Check that the command succeeded before starting the service. It refuses outstanding reservations. Start with `systemctl start unitedfront`. Verify HTTPS, then check the active campaign in F7 and F9. For rollback, stop the service and restore the prior application and matching settings before restarting.
- Keep setup private. Share only sanitized symptoms and timings. Never attach raw event streams, campaign snapshots, server settings or certificates to an issue.

## Starting a fresh war

A service restart resumes the current war. To start from day one, close outstanding flights and stop the director. Back up the entire private state and application. Choose a new, unused campaign ID in Setup, leaving mode, scenario, rules, access, certificate, telemetry and player settings intact. Loading the preset again with a previously used ID can resume the old war.

Start the service and verify that the board has a new war ID, day one, zero prior results and no active reservations. Check HTTPS using a matching client. Players should reconnect through F7 and reopen Custom Missions. An old operation cannot be carried into the new war. For rollback stop the service and restore the previous application and matching state together.

## Test and collect feedback

1. Install the matching Mod zip on each PC. In F7 select remote, enter the domain, port 5443 and personal invite. Check the same F9 campaign and date on two PCs.
2. Try independent missions, then a shared NDIV lobby. Check the leader's mission appears for both pilots and settles once. Record sector, day, raw kills and applied control from F9.
3. Report problems through the project’s GitHub Issues page with versions, time zone, steps and expected versus observed results. Redact tokens, addresses and player names. Never upload the state directory.
4. Monitor memory and logs with `systemctl status unitedfront` and `journalctl -fu unitedfront`. See [network timing](HOSTING.md#hosted-traffic). Watch for 429 responses and delayed board refreshes.

Before changes run `systemctl stop unitedfront`. Back up all of /var/lib/unitedfront privately, including signing keys. Run the setup command again to manage invites, then use `systemctl start unitedfront`. Stop the service between sessions if you want to suspend live simulation. Keep a protected off-server backup before destroying the VPS. Check provider billing for retained resources.

[Certbot renewal hooks](https://eff-certbot.readthedocs.io/en/stable/using.html#renewing-certificates)

### Certificate compatibility after renewal

Keep the full ordered issuer chain in the PFX on every renewal and restart the service after replacing it. For the [Let's Encrypt YE1 default chain](https://letsencrypt.org/certificates/), include the X2 intermediate signed by X1. Linux 0.91.1 and later prefer this path when the bridge is present and the system trusts X1. Other bundles retain platform selection. Check the startup journal for the selected path. A successful local connection alone does not verify the chain sent to players.

For an IPv4 endpoint set HOST to the public address and PORT to the HTTPS port. On Ubuntu with the corresponding CA files, run both checks after deployment and renewal. For DNS use -verify_hostname and -servername instead of -verify_ip and -noservername.

```sh
for root in X1 X2; do
  openssl s_client -connect "$HOST:$PORT" -noservername -verify_ip "$HOST" -verify_return_error -no-CApath -no-CAstore -CAfile "/etc/ssl/certs/ISRG_Root_$root.pem" -brief </dev/null
done
```

Expect both checks to verify for the cross-signed YE1 chain. If either fails, compare the issuer bundle with the chain served using openssl s_client -showcerts. Keep certificate verification enabled.
