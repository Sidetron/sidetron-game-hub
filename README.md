# Sidetron Game Hub v2.0 (s&box)

**Sidetron Game Hub** ist ein Multiplayer-Party- & PvP-Minigame-Hub für **s&box (Source 2)** mit **18 voll spielbaren Minigames**, **8 eigenständigen 3D-Maps**, **interaktiver Game-Lobby**, **persistentem Punktesystem**, **Avatar-Shop** und **modularem Waffen-System**!

---

## Was ist neu in v2.0?

- **Dedizierte Game-Lobby (`Hub Plaza`)**: Zwischen den Runden bewegst du dich frei im Lobby-Hof mit **Zielscheiben-Übungsstand** (einfach mit Linksklick beschießen!), **Lobby-Parkour-Säulen**, **4 physischen Boden-Voting-Zonen** mit schwebenden 3D-Schildern und dem **Avatar-Garderoben-Podest**.
- **Interaktives Map- & Spiel-Voting (Boden + UI)**: Vor jedem Block stimmst du über **4 zufällige (Minigame + Map)-Kombinationen** ab — entweder indem du in der Lobby auf das entsprechende **3D-Voting-Feld** läufst oder direkt per Klick im **`TAB`-Menü**.
- **Persistentes Globales Punktesystem (`FileSystem.Data`)**: Deine gesammelten **Lifetime-Punkte**, Siege und ausgerüsteten Kosmetika werden sitzungsübergreifend gespeichert und auf dem Globalen Scoreboard angezeigt.
- **Avatar-Anpassung mit Punkte-Freischaltung (`B` oder Lobby-Podest)**: Schalte mit deinen Lifetime-Punkten **8 Skins/Farben**, **7 3D-Hüte** (Krone, Zylinder, Wikinger-Helm, Heiligenschein, Zauberhut u. a.) und **6 Bewegungs-Trails** (Neon, Feuer, Eis, Sternenstaub, Regenbogen) frei — für alle Spieler synchron sichtbar!
- **Modulares Waffen- & Ausrüstungssystem**: 5 Waffen (`SniperRifle`, `PaintBlaster`, `LaserRifle`, `ChamberPistol`, `BumperHammer`) mit 3D-Waffenmodellen in der Hand, Strahl-/Projektil-Effekten und eigenem Sound — sauber pro Runde ausgerüstet und am Rundenende wieder entfernt.
- **8 eigenständige, detailreiche Maps**: `Hub Plaza`, `Neon Colosseum`, `Skyline Towers`, `Paint Grid Arena`, `Shrinking Island`, `Volcano Tower`, `Cyber Track` und `Bunker Arena` — jeweils mit eigenem Beleuchtungs-Preset, Deckungen, Sichtlinien, Plattformen und Abgründen.
- **Knackige Rundenzeiten (20–45s) & Klare Regelanzeige**: Vor jeder Runde zeigt der **Intro-Regelscreen** Spielname, Map, Waffe, Ziel und eine leicht verständliche Regelzeile.

---

## Alle 18 Minigames

### 10 Klassiker (alle behalten!)
1. **Bomb Tag** *(Hot Potato)* — Tickende Bombe abklatschen, bevor sie explodiert.
2. **Boden ist Lava** *(Survival Climb)* — Steigende Lava; über Plattformen & Jump Pads bis zum Gipfel klettern.
3. **Color Panic** *(Farb-Alarm)* — Auf die angesagte Farbe rennen, alle anderen Felder verschwinden!
4. **Tile Drop** *(Bröckel-Boden)* — 3 Ebenen aus zerfallenden Feldern über dem Abgrund.
5. **Red Light, Green Light** *(Ampelspiel)* — Bei Grün sprinten, bei Rot einfrieren, zuerst ins Ziel!
6. **King of the Hill** *(Zonen-Kampf)* — Wandernde Gold-Zone halten und Gegner wegschubsen.
7. **Kronen-Jagd** *(Keepaway)* — Goldene Krone schnappen, halten und Verfolger abschütteln.
8. **Sumo Ring** *(Knockout)* — Gegner mit Power-Schubsern von der schwebenden Plattform stoßen.
9. **Münz-Fieber** *(Sammel-Jagd)* — Goldmünzen (+25) und Diamanten (+100) sammeln.
10. **Laser-Karussell** *(Ausweichen)* — Über immer schneller rotierende Laser-Balken springen.

### 8 Neue PvP-, Waffen- & Chaos-Modi
11. **Scharfschützen-Duell** *(Sniper Duel)* — Auf getrennten Hoch-Plattformen gegnerische Spieler (One-Shot) oder bewegliche Zielscheiben (+50 Pkt) ausschalten und hinter Deckung ausweichen.
12. **Splat / Paint-Arena** *(Farb-Kampf)* — Färbe das 8×8-Feld durch Laufen und den Paint-Blaster in deiner Farbe ein; größte Fläche gewinnt!
13. **Chaos-Wetter** *(Event-Runde)* — Zufällige Modifikatoren alle 9 Sekunden: **Mond-Gravitation**, **Turbo-Speed**, **Blackout mit Taschenlampe**, **Waffen-Drops** und **Meteor-Props**.
14. **Schrumpf-Insel** *(Shrinking LMS)* — Äußere Plattform-Ringe brechen schrittweise weg; schubse Gegner mit dem Bumper-Hammer in den Abgrund, bis nur noch einer steht!
15. **One in the Chamber** *(1 Schuss)* — Pistole mit 1 One-Shot-Kugel + Nahkampf-Schubser; jeder Eliminierungs-Treffer lädt sofort +1 Kugel nach!
16. **Gun-Game Sprint** *(Waffen-Leiter)* — Kämpfe dich durch 4 Waffenstufen (`BumperHammer` → `ChamberPistol` → `LaserRifle` → `SniperRifle`); erster mit Stufe 4 gewinnt!
17. **Laser-Tag Arena** *(Sci-Fi PvP)* — Schnelles Dauerfeuer-PvP mit dem Laser-Gewehr und sofortigem Respawn; meiste Treffer & Eliminierungen gewinnen.
18. **Bumper-Arena** *(Hammer-Chaos)* — Massiver Rückstoß-Hammer auf enger Plattform; schleudere Gegner von der Insel und überlebe!

---

## Runden- & Spielablauf

- **Saubere State-Machine**: `Waiting` → `Voting` → `Intro` → `Playing` → `RoundEnd` → `GameOver` → `TournamentOver`.
- **Beitreten oder Zuschauen (`F`)**: Spieler können jederzeit zwischen **„Nächste Runde beitreten“** und **„Nur zuschauen (Spectate)“** wechseln. Späteinsteiger schauen automatisch bis zur nächsten Runde zu.
- **5-Minuten-Spielblöcke (`300s`)**: Jedes gewählte Spiel läuft über mehrere knackige 20–45s Runden, gefolgt vom **+300 Spiel-Champion-Bonus** und dem nächsten Map+Game-Voting.
- **10-Spiele-Meisterschaft**: Nach 10 absolvierten Spielen wird der **Sidetron Champion** gekürt und automatisch eine neue Saison gestartet (Lifetime-Punkte bleiben dauerhaft erhalten!).
- **Musik, 20 Sound-Effekte & 3D-VFX**: Lobby-Groove, Action-Loop, Sieges-Fanfare, Waffen-SFX (Sniper, Laser, Paint, Hammer), Shop-Freischalt-Sound, Konfetti, Strahl-Tracer, Trails & Taschenlampe.

---

## Steuerung

| Taste | Aktion |
| --- | --- |
| `W / A / S / D` | Laufen |
| `Leertaste` | Springen |
| `Shift` | Dash-Boost |
| `Linksklick` | Schießen / Hammer / Abklatschen / Schubsen (auch Lobby-Zielscheiben!) |
| `B` | **Avatar-Shop & Garderobe** öffnen / schließen |
| `C` | Kamera wechseln (Third-Person / First-Person) |
| `F` | Umschalten: **Nächste Runde beitreten** ↔ **Zuschauen** |
| `M` | **Musik ein / aus** |
| `TAB` (halten) | **Globales Scoreboard**, Map+Game-Voting & Host-Steuerung |

---

## Eigene Maps & Custom Lobbies bauen (ohne Code!)

Mit dem **Sidetron Map Builder** kannst du eigene Arenen oder eine eigene Lobby direkt im **s&box Scene-Editor** oder im **Hammer-Editor (`.vmap` über `MapInstance`)** bauen:
- Eine fertige, sofort spielbare Beispiel-Map liegt unter **`Assets/maps/example_custom_arena.prefab`** (*Sky Temple*) — einfach duplizieren, anpassen und speichern!
- Alle Custom Maps mit der Komponente **`Hub Custom Map (Root)`** werden automatisch erkannt und erscheinen direkt im **Lobby-Voting**.
- Ausführliche Schritt-für-Schritt-Anleitung: siehe **[CUSTOM_MAPS.md](CUSTOM_MAPS.md)**.

---

## Host-Konsolenbefehle

- `hub_addbot` — Spawnt einen KI-Übungsbot (unterstützt alle 18 Minigames)
- `hub_removebot` — Entfernt einen Bot
- `hub_nextgame` — Beendet den aktuellen 5-Minuten-Block sofort & startet das nächste Voting
- `hub_play <1-18>` — Startet direkt eines der 18 Minigames (`1` = BombTag … `18` = BumperArena)
- `hub_maps` — Listet alle gefundenen Custom Maps mit ihrer Index-Nummer auf
- `hub_playcustom <Map-Nr> [Game 1-18]` — Startet direkt eine Custom Map (z. B. `hub_playcustom 1 17`)

---

## Im s&box Editor öffnen / aktualisieren

1. **Neu klonen** oder im bestehenden Ordner `git pull` ausführen:
   `C:\Users\<Name>\Documents\S&box Projects\sidetron-game-hub`
2. Im **s&box Launcher** unter **Projects** das Projekt `sidetron_game_hub.sbproj` öffnen.
3. `Assets/scenes/hub.scene` laden und **Play (`F5`)** drücken!
