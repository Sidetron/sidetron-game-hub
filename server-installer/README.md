# Sidetron Root-Server Installer — Pterodactyl Panel v1 + Wings + s&box Server

Mit diesem Installer richtest du auf einem **frischen Linux Root-Server (Ubuntu 22.04 / 24.04 oder Debian 11 / 12)** in wenigen Minuten komplett automatisch ein:

1. **Pterodactyl Panel v1** (offizieller Ablauf laut `https://docs.pterodactyl.io/v1/panel/getting-started`: PHP 8.3, MariaDB, Redis, NGINX, optional Let's Encrypt HTTPS, Composer, Cronjob & `pteroq` Queue Worker)
2. **Pterodactyl Wings + Docker CE** (Daemon für alle Gameserver-Container)
3. **UFW Firewall** (schützt deinen SSH-Port und öffnet automatisch Panel `80/443`, Wings `8080/2022` & s&box `27015–27030`)
4. **Fertiges s&box Dedicated Server Egg** (`egg-sidetron-sbox-server.json` für Steam App ID `1892930` via Wine/SteamCMD)

---

## Voraussetzungen auf dem Root-Server

- Frisches **Ubuntu 24.04 LTS** *(empfohlen)*, Ubuntu 22.04 oder Debian 11/12 mit `root`-Zugang (KVM/Dedicated Server — kein OpenVZ ohne Docker-Support).
- Mindestens **4 GB RAM** (empfohlen **8 GB RAM** für Panel + s&box Server zusammen) und **20+ GB freier Speicher**.
- Optional: Eine Domain/Subdomain (z. B. `panel.deinedomain.de`), deren **A-Record** schon auf die IP deines Root-Servers zeigt, wenn du kostenloses **HTTPS (SSL)** nutzen willst *(funktioniert aber auch direkt mit der IP per HTTP)*.

---

## Schritt 1: Installer auf dem Root-Server starten (1-Zeilen-Befehl)

Verbinde dich per **SSH** als `root` auf deinen frischen Root-Server und führe einfach diesen einen Befehl aus *(kein GitHub-Login / API-Key nötig)*:

```bash
curl -fsSLO https://raw.githubusercontent.com/Sidetron/sidetron-game-hub/main/server-installer/install-pterodactyl-sbox.sh && sudo bash install-pterodactyl-sbox.sh
```

Der Installer lädt auch die **`egg-sidetron-sbox-server.json`** automatisch nach `/root/egg-sidetron-sbox-server.json` herunter!

Wähle im Menü **`[1] Komplett-Installation`** und gib deine Domain (oder Server-IP), Admin-E-Mail und dein Admin-Passwort ein.

> **Wichtig:** Alle generierten Zugangsdaten (MariaDB-Passwort + **Pterodactyl `APP_KEY` Backup**) werden sicher unter `/root/pterodactyl-credentials.txt` gespeichert. Lade dir diese Datei bzw. den `APP_KEY` am besten lokal als Backup herunter!

---

## Schritt 2: Node anlegen & Wings verbinden

1. Öffne dein neues Panel im Browser (`https://deine-domain.de` oder `http://<SERVER-IP>`) und melde dich mit deinem Admin-Account an.
2. Klicke oben rechts auf das **Zahnrad-Symbol (Admin)** → links auf **Locations** → **Create New** (z. B. Short Code: `DE`, Description: `Root Server`).
3. Klicke links auf **Nodes** → **Create New**:
   - **Name**: `DE-Root-1`
   - **Location**: `DE`
   - **FQDN**: deine Panel-Domain oder Server-IP
   - **Communicate Over SSL**: `Use SSL Connection` (falls HTTPS aktiv) oder `Use HTTP Connection` (falls nur IP)
   - **Total Memory / Disk Space**: RAM & Speicher deines Root-Servers eintragen
   - **Daemon Port**: `8080`
4. Öffne deine neue Node → Tab **Configuration** → klicke unten rechts auf **Generate Token**.
5. Kopiere den angezeigten `cd /etc/pterodactyl && sudo wings configure ...`-Befehl, führe ihn auf deinem Root-Server in SSH aus und starte Wings dauerhaft:
   ```bash
   sudo systemctl enable --now wings
   ```
   *(Im Panel sollte die Node jetzt ein grünes Herz-Symbol zeigen!)*
6. Gehe in deiner Node auf den Tab **Allocation**:
   - **IP Address**: Deine Root-Server-IP (nicht `127.0.0.1`!)
   - **Ports**: `27015, 27016` (oder gleich `27015-27025`) → **Submit**.

---

## Schritt 3: s&box Egg importieren & Server starten

1. Im Admin-Bereich links auf **Nests** klicken → oben rechts **Import Egg**.
2. Wähle die Datei **`egg-sidetron-sbox-server.json`** aus (liegt auf deinem PC im Repo unter `server-installer/` und auch auf dem Server unter `/root/egg-sidetron-sbox-server.json`).
3. Als **Associated Nest** z. B. `Source Engine` (oder ein neues Nest `s&box`) wählen → **Import**.
4. Links auf **Servers** → **Create New**:
   - **Server Name**: `Sidetron Game Hub`
   - **Default Allocation**: `<SERVER-IP>:27015`
   - **Additional Allocations**: `<SERVER-IP>:27016` *(wichtig für den Steam Query Port!)*
   - **Memory**: mind. `4096` MB (empfohlen `6144` MB), **Disk Space**: `15360` MB
   - **Nest / Egg**: dein importiertes **`Sidetron s&box Dedicated Server`** Egg
   - **Startup-Variablen**:
     - `GAME_IDENT`:
       - **Empfohlen (nach Veröffentlichung auf sbox.game):** Dein sbox.game Package-Ident, z. B. `sidetron.sidetron_game_hub` *(oder zum schnellen Testen erst mal `facepunch.sandbox facepunch.flatgrass`)*
       - **Oder lokal ohne sbox.game-Upload:** Lade deinen Projektordner per SFTP (`Port 2022`) nach `/projects/sidetron-game-hub/` hoch und setze `GAME_IDENT` auf `projects/sidetron-game-hub/sidetron_game_hub.sbproj`!
     - `SERVER_NAME`: `Sidetron Game Hub | 18 Minigames`
     - `QUERY_PORT`: `27016`
5. Auf **Create Server** klicken — Pterodactyl lädt automatisch den s&box Dedicated Server (**Steam App ID `1892930`**) herunter. Sobald die Installation fertig ist, klicke auf **Start**!

---

## Auf den Server verbinden (im s&box Spiel)

- Dein Server erscheint im s&box Server-Browser unter deinem eingestellten **Server-Namen**, oder du verbindest dich direkt über die s&box Konsole:
  ```
  connect <DEINE-SERVER-IP>:27015
  ```
- **Tipp für feste Steam-ID:** Erstelle optional unter `https://steamcommunity.com/dev/managegameservers` einen **Game Server Login Token (GSLT)** und trage ihn im Panel unter **Startup → `STEAM_TOKEN`** ein.
