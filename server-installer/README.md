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

## Schritt 2: Node, Wings, Ports, s&box Egg & Server vollautomatisch einrichten (1 Befehl!)

Du musst nichts manuell im Panel zusammenklicken — starte einfach diesen **einen Befehl** auf deinem Root-Server:

```bash
curl -fsSLO https://raw.githubusercontent.com/Sidetron/sidetron-game-hub/main/server-installer/auto-setup-pterodactyl-sbox.sh && sudo bash auto-setup-pterodactyl-sbox.sh
```

Das Skript richtet in ca. 10 Sekunden komplett automatisch ein:
- **Location** (`DE` / `Sidetron Root Server`)
- **Node** (`DE-Root-1`) mit automatisch erkanntem RAM, Festplattenspeicher & IP/Domain
- **Wings-Konfiguration** (`/etc/pterodactyl/config.yml`) & automatischer Start von `wings.service`
- **Allocations** (`Ports 27015–27025`)
- **Nest `s&box`** + Import des **`Sidetron s&box Dedicated Server` Eggs**
- Deinen fertigen **`Sidetron Game Hub`** Dedicated Server (Port `27015` + Query `27016`), der sofort SteamCMD (`App ID 1892930`) + das Spiel herunterlädt und automatisch startet!

---

## (Optional) Manuelle Einrichtung im Panel

Falls du später weitere Nodes oder Server manuell anlegen möchtest:
1. Panel öffnen → Zahnrad oben rechts (**Admin**) → **Locations** → **Nodes** → **Allocations** (`27015`, `27016`).
2. Unter **Nests** → **Import Egg** die Datei `egg-sidetron-sbox-server.json` hochladen.
3. Unter **Servers** → **Create New** neuen Server erstellen (mind. `4096` MB RAM, Primary `27015`, Additional `27016`).

---

## Auf den Server verbinden (im s&box Spiel)

- Dein Server erscheint im s&box Server-Browser unter deinem eingestellten **Server-Namen**, oder du verbindest dich direkt über die s&box Konsole:
  ```
  connect <DEINE-SERVER-IP>:27015
  ```
- **Tipp für feste Steam-ID:** Erstelle optional unter `https://steamcommunity.com/dev/managegameservers` einen **Game Server Login Token (GSLT)** und trage ihn im Panel unter **Startup → `STEAM_TOKEN`** ein.
