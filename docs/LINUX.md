# Invite-only community playtest on Ubuntu

The director hosts campaign state and mission generation. Players use NDIV for the actual co-op lobby. Start with 3–5 trusted testers. This is a suggested trial size, not a measured capacity. Clients report mission outcomes.

## Provision a VPS

Choose Ubuntu 24.04 LTS on x86-64 with 1 vCPU and at least 1 GiB RAM for a small trial. Use SSH keys. On a dedicated host allow inbound TCP 22 from your admin IP, 80 for certificate validation and 5443 for players. Leave 5088 and 5090 private. Allow outbound downloads and DNS. Point a DNS-only A record such as front.example.org at the public IPv4 address and wait for it to resolve. Remove any incorrect AAAA record.

Run the following as root in one SSH session on a fresh VPS. Replace the example name. The release includes .NET. The download check detects a corrupt archive.

~~~bash
set -e
HOST=front.example.org
apt-get update
apt-get install -y curl unzip certbot openssl ca-certificates libicu74 libssl3t64 zlib1g
useradd --system --home-dir /var/lib/unitedfront --shell /usr/sbin/nologin unitedfront
install -d -m 700 -o unitedfront -g unitedfront /var/lib/unitedfront
install -d /opt/unitedfront
cd "$(mktemp -d)"
version=v0.9.0-alpha.12.preview
base="https://github.com/jverdugo/UnitedFront_ML_NDIV/releases/download/$version"
archive="UnitedFront-$version-Server-Linux-x64.zip"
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
systemctl try-restart unitedfront.service || true
EOF
chmod 700 "$hook"
RENEWED_LINEAGE="/etc/letsencrypt/live/$HOST" "$hook"
systemctl enable --now certbot.timer
cd /opt/unitedfront/Engine
runuser -u unitedfront -- env UF_STATE=/var/lib/unitedfront ./UnitedFront --setup
~~~

The first hook invocation may report that the service does not exist yet. Leave setup running. From a second terminal on your PC run the following with the same hostname.

~~~sh
ssh -N -L 5090:127.0.0.1:5090 root@front.example.org
~~~

Open http://127.0.0.1:5090 locally and enter the temporary console key. Choose multiplayer, Japan1998 and a fresh campaign ID. For a scheduled test try 30 minutes per day and 90 minutes per mission. The war advances even with no participants. Enable hosted HTTPS using the DNS name without a scheme and port 5443. Disable guest access, create one invite per tester and send each token privately. Save and stop setup with Ctrl+C. Close the tunnel. Reconnect over SSH if necessary.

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

From outside the VPS run `curl -i https://front.example.org:5443/v1/board`. Expect HTTP 401 without an invite. A certificate error or timeout needs investigation before inviting players. Verify renewal with `certbot renew --dry-run`.

## Test and collect feedback

1. Install the matching Mod zip on each PC. In F7 select remote, enter the domain, port 5443 and personal invite. Check the same F9 campaign and date on two PCs.
2. Try independent missions, then a shared NDIV lobby. Check the leader's mission appears for both pilots and settles once. Record sector, day, raw kills and applied control from F9.
3. Report problems through [GitHub Issues](https://github.com/jverdugo/UnitedFront_ML_NDIV/issues) with versions, time zone, steps and expected versus observed results. Redact tokens, addresses and player names. Never upload the state directory.
4. Monitor memory and logs with `systemctl status unitedfront` and `journalctl -fu unitedfront`. See [network timing](HOSTING.md#hosted-traffic). Watch for 429 responses and delayed board refreshes.

Before changes run `systemctl stop unitedfront`. Back up all of /var/lib/unitedfront privately, including signing keys. Run the setup command again to manage invites, then use `systemctl start unitedfront`. Stop the service between sessions if you want to suspend live simulation. Keep a protected off-server backup before destroying the VPS. Check provider billing for retained resources.

[DigitalOcean pricing](https://www.digitalocean.com/pricing/droplets) · [Certbot renewal hooks](https://eff-certbot.readthedocs.io/en/stable/using.html#renewing-certificates)
