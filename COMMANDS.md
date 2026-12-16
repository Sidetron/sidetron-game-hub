# Sidetron Game Hub — Alle Befehle & Bau-Modus Doku

Alle Befehle & Bau-Tools funktionieren **im laufenden Spiel (`Play / F5`)** sowohl lokal im **s&box Editor** als auch auf dem **Dedicated Server**.

---

## 0. Fly-Modus, Bau-Gun & Q-Menü (wie Sandbox!)

| Taste | Aktion |
|---|---|
| **`Q`** | Öffnet das **Bau-Menü (`Q-Menü`)** mit Blöcken, Farben, Spawnpunkten, JumpPads, Zonen & Hologrammen |
| **`V`** | **Fly-Modus (Noclip)** AN/AUS (`Space` = hoch, `Strg` = runter, `Shift` = Turbo-Flug) |
| **`Linksklick`** | Platziert das ausgewählte Objekt/Zone/Hologramm an der türkisen **3D-Vorschau** |
| **`Rechtsklick`** | Macht das zuletzt platzierte Element rückgängig (`Undo`) |
| **`R`** | Dreht die Vorschau um `15°` |
| **`F2`** | Öffnet die Admin-Befehlszeile (`/map`, `/game`, `/lobby`) |

---

## 1. Wo gebe ich Text-Befehle ein?

1. **In-Game Admin-Menü (`F2` oder `TAB` → `Map / Admin (F2)`):**
   - Befehle starten mit `/` (z. B. `/map create arena1`, `/game disable crown_chase`).
   - Enthält auch Schnell-Buttons (`+ Spawn`, `Border 850`, `+ Hill`, `+ Coin`, `+ JumpPad`, `+ Cover`, `+ Block`, `Undo`, `Save`, `Fertig`).
2. **s&box Konsole (`^` / `~`) oder Dedicated-Server-Konsole:**
   - Befehle starten mit `hub_` (ohne `/`), z. B. `hub_map create arena1`, `hub_game list`, `hub_lobby list`.
   - Alternativ geht immer `hub_cmd /...` (z. B. `hub_cmd /game info crown_chase`).

> **Admin-Rechte auf Dedicated Server:**  
> Der Host ist automatisch Admin. Weitere Spieler fügst du in der Server-Konsole hinzu mit:  
> `hub_admin_add <SteamID64>`

---

## 2. Alle 18 Spiel-Module & ihre `config.yml`

Jedes Spiel liegt modular in einem eigenen Ordner unter `Code/Modules/<SpielName>/` und besitzt eine eigene YAML-Konfiguration unter:
`sidetron_config/modules/<game_key>/config.yml`

| ID | `<game_key>` | Spielname |
|---:|---|---|
| `1` | `bomb_tag` | Bomb Tag |
| `2` | `floor_is_lava` | Floor is Lava |
| `3` | `color_panic` | Color Panic |
| `4` | `tile_drop` | Tile Drop |
| `5` | `red_light_green_light` | Red Light Green Light |
| `6` | `king_of_the_hill` | King of the Hill |
| `7` | `crown_chase` | Crown Chase (Kronen-Jagd) |
| `8` | `sumo_ring` | Sumo Ring |
| `9` | `coin_rush` | Coin Rush |
| `10` | `spinner_sweep` | Spinner Sweep |
| `11` | `sniper_duel` | Sniper Duel |
| `12` | `splat_paint` | Splat Paint |
| `13` | `chaos_event` | Chaos Event |
| `14` | `shrinking_lms` | Shrinking LMS |
| `15` | `one_in_the_chamber` | One in the Chamber |
| `16` | `gun_game_sprint` | Gun Game Sprint |
| `17` | `laser_tag` | Laser Tag |
| `18` | `bumper_arena` | Bumper Arena |

*(Alle Befehle akzeptieren sowohl `<game_key>` als auch die Nummer `1`–`18`!)*

---

## 3. Spiel- & Modul-Befehle (`/game` bzw. `hub_game`)

Du kannst entweder `/game <aktion> <spiel>` **oder** `/game <spiel> <aktion>` schreiben (z. B. `/game disable crown_chase` oder `/game crown_chase disable`).

| In-Game (`F2`) | Konsole | Beschreibung |
|---|---|---|
| `/game list` | `hub_game list` | Listet alle 18 Module mit `[ON]` / `[OFF]` und Map-Anzahl auf |
| `/game info <spiel>` | `hub_game info <spiel>` | Zeigt `config.yml`-Werte (`enabled`, `duration`, `points`, `maps`, `settings`) |
| `/game enable <spiel>` | `hub_game enable <spiel>` | Aktiviert das Spiel (speichert `enabled: true` in `config.yml`) |
| `/game disable <spiel>` | `hub_game disable <spiel>` | Deaktiviert das Spiel (erscheint nicht mehr im Voting) |
| `/game start <spiel> [map]` | `hub_game start <spiel> [map]` | Startet das Spiel sofort (optional direkt auf einer YAML-Map) |
| `/game maps <spiel>` | `hub_game maps <spiel>` | Zeigt alle dem Spiel zugewiesenen Maps (Built-in + YAML + Prefab) |
| `/game addmap <spiel> <map>` | `hub_game addmap <spiel> <map>` | Fügt dem Spiel eine weitere Map hinzu |
| `/game removemap <spiel> <map>` | `hub_game removemap <spiel> <map>` | Entfernt eine Map aus der Spiel-Liste |
| `/game set <spiel> <feld> <wert>` | `hub_game set <spiel> <feld> <wert>` | Ändert `duration`, `points`, `name`, `rule` oder ein Setting in `config.yml` |
| `/game reload` | `hub_game reload` | Lädt alle `config.yml`, Maps und Lobbies neu |

**Beispiele:**
- `/game disable crown_chase`
- `/game info sniper_duel`
- `/game set crown_chase duration 45`
- `/game set crown_chase points 1.5`
- `/game start crown_chase meine_arena`

---

## 4. In-Game Map-Builder (`/map` bzw. `hub_map`)

Alle gebauten Maps werden als YAML in `sidetron_config/maps/<id>.yml` gespeichert und automatisch an alle Spieler synchronisiert.

| In-Game (`F2`) | Konsole | Beschreibung |
|---|---|---|
| `/map list` | `hub_map list` | Listet alle eigenen YAML-Maps auf |
| `/map create <id> [Name]` | `hub_map create <id> [Name]` | Erstellt eine neue Map & startet den Live-Edit-Modus |
| `/map edit <id>` | `hub_map edit <id>` | Öffnet eine bestehende Map im Live-Edit-Modus |
| `/map load <id> [spiel]` | `hub_map load <id> [spiel]` | Lädt eine YAML-Map zur Vorschau |
| `/map addspawn` | `hub_map addspawn` | Setzt einen In-Game-Spawnpunkt an deiner Position & Blickrichtung |
| `/map clearspawns` | `hub_map clearspawns` | Löscht alle Spawnpunkte dieser Map |
| `/map setborder <radius> [circle\|box]` | `hub_map setborder <radius> [circle\|box]` | Setzt die Arena-Begrenzung (rund oder eckig) |
| `/map setfloor <radius> [#hex]` | `hub_map setfloor <radius> [#hex]` | Setzt Boden-Größe (`0` = kein Boden) und Hex-Farbe |
| `/map setvoid <z>` | `hub_map setvoid <z>` | Setzt die Absturz-Todeshöhe (Standard `-175`) |
| `/map addzone <typ> [radius] [param]` | `hub_map addzone <typ> [radius] [param]` | Platziert ein Spielelement an deinen Füßen |
| `/map addblock <x> <y> <z> [#hex]` | `hub_map addblock <x> <y> <z> [#hex]` | Platziert eine Plattform / Wand / Deckung vor dir |
| `/map addholo [#hex] <Titel\|Untertitel>` | `hub_map addholo ...` | Platziert ein schwebendes 3D-Hologramm über deiner Position |
| `/map delholo` | `hub_map delholo` | Entfernt das letzte Hologramm der Map |
| `/map undo` | `hub_map undo` | Entfernt das zuletzt platzierte Element |
| `/map bind <spiel>` | `hub_map bind <spiel>` | Ordnet diese Map einem Spiel zu (mehrfach möglich!) |
| `/map save` | `hub_map save` | Speichert die Map in `sidetron_config/maps/<id>.yml` |
| `/map done` | `hub_map done` | Speichert und beendet den Edit-Modus (zurück in die Lobby) |
| `/map delete <id>` | `hub_map delete <id>` | Löscht eine YAML-Map |

### Verfügbare `<typ>`-Elemente für `/map addzone`
- `hill` — King-of-the-Hill-Zone / Kronen-Zone
- `coin` — Goldmünzen-Spawn (Coin Rush)
- `diamond` — Diamant-Spawn (Coin Rush)
- `jumppad` — Sprungfeld (optional 3. Parameter: Sprungkraft, z. B. `720`)
- `target` — Bewegliche Zielscheibe (Sniper Duel)
- `cover` — Taktische Deckungsmauer
- `bumper` — Rückstoß-Bumper (Bumper Arena / Sumo)
- `weapon` — Waffen-/Chaos-Drop-Punkt

---

## 5. Multi-Lobby-Befehle (`/lobby` bzw. `hub_lobby`)

Alle Lobbies liegen unter `sidetron_config/lobbies/<id>.yml`. In `sidetron_config/engine.yml` steht `active_lobby`.

| In-Game (`F2`) | Konsole | Beschreibung |
|---|---|---|
| `/lobby list` | `hub_lobby list` | Zeigt die aktive Lobby & alle gespeicherten Lobbies |
| `/lobby create <id> [Name]` | `hub_lobby create <id> [Name]` | Erstellt eine neue Lobby & aktiviert sie |
| `/lobby edit <id>` | `hub_lobby edit <id>` | Öffnet eine Lobby im Edit-Modus |
| `/lobby addspawn` | `hub_lobby addspawn` | Setzt einen Lobby-Spawnpunkt an deiner Position & Blickrichtung |
| `/lobby clearspawns` | `hub_lobby clearspawns` | Löscht alle Lobby-Spawnpunkte |
| `/lobby addpad <0\|1\|2\|3\|wardrobe>` | `hub_lobby addpad ...` | Platziert ein Voting-Pad (`0`–`3`) oder Garderoben-Podest |
| `/lobby addblock <x> <y> <z> [#hex]` | `hub_lobby addblock ...` | Platziert einen Deko-/Parkour-Block in der Lobby |
| `/lobby addholo [#hex] <Titel\|Untertitel>` | `hub_lobby addholo ...` | Platziert ein schwebendes 3D-Hologramm in der Lobby |
| `/lobby delholo` | `hub_lobby delholo` | Entfernt das letzte Lobby-Hologramm |
| `/lobby setborder <radius>` | `hub_lobby setborder <radius>` | Setzt den Lobby-Radius |
| `/lobby setfloor <radius> [#hex]` | `hub_lobby setfloor <radius> [#hex]` | Setzt Lobby-Boden & Farbe |
| `/lobby setvoid <z>` | `hub_lobby setvoid <z>` | Setzt Void-Höhe |
| `/lobby save` / `/lobby done` | `hub_lobby save` / `hub_lobby done` | Speichert die Lobby |
| `/lobby switch <id\|default>` | `hub_lobby switch <id\|default>` | Wechselt sofort zur gewünschten Lobby |

---

## 6. Hologramme & Spawnpunkte im Detail

- **3D-Hologramme (`addholo`):**
  - Schweben als leuchtende 3D-Tafel über deiner aktuellen Position und drehen sich immer zur Kamera.
  - Format: `/map addholo [#HexFarbe] Titel|Untertitel` (Farbe & Untertitel sind optional).
  - Beispiele:
    - `/lobby addholo #facc15 WILLKOMMEN BEI SIDETRON|Wähle dein nächstes Spiel auf den Pads!`
    - `/map addholo #ef4444 GEFAHRENZONE|Nicht in den Abgrund fallen!`
  - Im **Editor** stehen für Prefab-Maps zusätzlich die Komponenten `HubSpawnPoint` (Spawnpunkt) und `VotePadSign` / `HoloSignPanel` bereit.
- **Spawnpunkte (`addspawn`):**
  - Im **Lobby-Edit-Modus** (`/lobby create` / `/lobby edit`): `/lobby addspawn` legt fest, wo Spieler beim Joinen oder nach einer Runde spawnen (im Edit-Modus als blaue Säule sichtbar).
  - Im **Map-Edit-Modus** (`/map create` / `/map edit`): `/map addspawn` legt fest, wo Spieler zu Beginn des Minigames spawnen (inkl. deiner aktuellen Blickrichtung). Mit `/map clearspawns` bzw. `/lobby clearspawns` kannst du sie jederzeit neu setzen.

---

## 6. Weitere Host- & Bot-Befehle (Konsole)

| Befehl | Beschreibung |
|---|---|
| `hub_addbot` | Spawnt einen Übungs-Bot |
| `hub_removebot` | Entfernt einen Bot |
| `hub_nextgame` | Überspringt das aktuelle Spiel ins nächste Voting |
| `hub_play <1-18>` | Startet direkt ein Minigame per ID |
| `hub_maps` | Listet alle Editor-Prefab-Maps (`.prefab`) auf |
| `hub_playcustom <index> [gameId]` | Startet eine Editor-Prefab-Map per Index |
| `hub_admin_add <SteamID64>` | Fügt einen Admin in `sidetron_config/admins.yml` hinzu |
| `/admin list \| add \| remove` | Verwaltet Admins im `F2`-Menü |

---

## 7. Schnell-Anleitung: Eigene Map in 60 Sekunden bauen

1. Im Spiel (`F5` oder Server) **`F2`** drücken.
2. `/map create kronen_palast Kronen-Palast`
3. Herumlaufen und an 4–8 Stellen `/map addspawn` drücken (oder Button `+ Spawn`).
4. In der Mitte `/map addzone hill 160` + `/map setborder 850 circle` ausführen.
5. Mit `/map addblock 200 200 40 #facc15` Plattformen oder Deckungen setzen.
6. `/map bind crown_chase` (und optional `/map bind king_of_the_hill`) eingeben.
7. `/map done` drücken → die Map ist gespeichert und erscheint ab sofort automatisch im Voting für diese Spiele!
