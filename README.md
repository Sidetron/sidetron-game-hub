# Sidetron Game Hub (s&box)

**Sidetron Game Hub** ist ein Multiplayer-Party-Minigame-Hub für **s&box (Source 2)** mit **10 verschiedenen Minigames** in einem einzigen Projekt!

## Features

- **10 voll spielbare Minigames mit eigenen 3D-Arenen:**
  1. **Bomb Tag** *(Hot Potato)* — Tickende Bombe abklatschen, bevor sie explodiert.
  2. **Boden ist Lava** *(Survival Climb)* — Steigende Lava; über Plattformen & Jump Pads bis zum Gipfel klettern.
  3. **Color Panic** *(Farb-Alarm)* — Auf die angesagte Farbe rennen, alle anderen Felder verschwinden!
  4. **Tile Drop** *(Bröckel-Boden)* — 3 Ebenen aus zerfallenden Feldern über dem Abgrund.
  5. **Red Light, Green Light** *(Ampelspiel)* — Bei Grün sprinten, bei Rot einfrieren, zuerst ins Ziel!
  6. **King of the Hill** *(Zonen-Kampf)* — Wandernde Gold-Zone halten und Gegner wegschubsen.
  7. **Kronen-Jagd** *(Keepaway)* — Goldene Krone schnappen, halten und Verfolger abschütteln.
  8. **Sumo Ring** *(Knockout)* — Gegner mit Power-Schubsern von der schwebenden Plattform stoßen.
  9. **Münz-Fieber** *(Sammel-Jagd)* — Goldmünzen (+25) und Diamanten (+100) in 45 Sekunden sammeln.
  10. **Laser-Karussell** *(Ausweichen)* — Über immer schneller rotierende Laser-Balken springen.
- **Start-Lobby & Live-Voting:** Vor jedem Spiel stimmen alle Spieler aus bis zu 4 noch nicht gespielten Minigames ab, welches als Nächstes kommt.
- **Warte-Lobby — Beitreten oder Zuschauen:** Spieler können jederzeit (Taste **`F`** oder per Klick im Lobby-/Scoreboard-Menü) zwischen **„Nächste Runde beitreten“** und **„Nur zuschauen (Spectate)“** wechseln. Späteinsteiger schauen automatisch bis zur nächsten Runde zu.
- **5-Minuten-Spielblöcke mit mehreren Runden:** Jedes gewählte Spiel läuft **5 Minuten** (`300s`) lang über mehrere Runden. Danach gibt es den **+300 Spiel-Champion-Bonus** und es folgt das nächste Voting.
- **Globales Scoreboard & 10-Spiele-Meisterschaft:** Jede Runde & jedes Spiel bringt **Globale Punkte**. Nach allen **10 Spielen** wird der **Sidetron Champion** gekürt und automatisch eine neue 10-Spiele-Saison gestartet!
- **Musik, Sound-Effekte & visuelle Effekte (VFX):**
  - Eigene **Lobby-Groove-** und **Action-Musik-Loops** mit automatischem Crossfade, **Sieges-Fanfare** und **Stummschaltung per Taste `M`** (oder im Scoreboard).
  - **15 Sound-Effekte**: Countdown, GO-Horn, immer schnelleres Bomben-Ticken, Explosionen, Sprung, Dash, Jump-Pad-Boing, Schubser, Münz- & Diamant-Chimes, Ampel-Signale, UI-Klicks und Eliminierung.
  - **Prozedurale 3D-Effekte**: Konfetti-Feuerwerk bei Siegen, leuchtende Dash-Spuren, Energieringe bei Jump Pads & Treffern, Münz-/Diamant-Funken, Bomben-Zündschnur-Funken, Lava-Glutpartikel und Bildschirm-Vignetten.
- **KI-Übungs-Bots für alle 10 Spiele:** Host kann jederzeit Bots hinzufügen (`+ Übungs-Bot` oder Konsole `hub_addbot`), um auch alleine sofort alle 10 Spiele testen zu können.

## Steuerung

| Taste | Aktion |
| --- | --- |
| `W / A / S / D` | Laufen |
| `Leertaste` | Springen |
| `Shift` | Dash-Boost |
| `Linksklick` | Primär-Aktion (Abklatschen / Schubsen / Krone klauen) |
| `C` | Kamera wechseln (Third-Person / First-Person) |
| `F` | Umschalten: **Nächste Runde beitreten** ↔ **Zuschauen** |
| `M` | **Musik ein / aus** |
| `TAB` (halten) | **Globales Scoreboard**, 10-Spiele-Fortschritt & Host-Steuerung |

## Host-Konsolenbefehle

- `hub_addbot` — Spawnt einen KI-Übungsbot
- `hub_removebot` — Entfernt einen Bot
- `hub_nextgame` — Beendet den aktuellen 5-Minuten-Block sofort & startet das nächste Voting
- `hub_play <1-10>` — Startet direkt eines der 10 Minigames (1=BombTag … 10=SpinnerSweep)

## Im s&box Editor öffnen

1. Repository klonen oder als ZIP herunterladen nach `C:\Users\<Name>\Documents\S&box Projects\sidetron-game-hub`.
2. Im **s&box Launcher** unter **Projects** auf **Add / Open Existing** klicken und `sidetron_game_hub.sbproj` auswählen.
3. Im Editor `Assets/scenes/hub.scene` öffnen und **Play (`F5`)** drücken!
