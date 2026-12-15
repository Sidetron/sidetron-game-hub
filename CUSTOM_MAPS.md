# Eigene Maps bauen — Sidetron Game Hub Map-Builder Guide

Mit dem **Sidetron Map Builder** kannst du komplett **ohne Programmieren** eigene Arenen — oder sogar deine eigene **Custom Lobby** — direkt im **s&box Scene-Editor** oder im **Hammer-Editor (`.vmap`)** bauen!

---

## Schnellstart: In 5 Minuten zur eigenen Map (Scene-Editor)

1. **Vorlage duplizieren (am einfachsten!):**
   - Öffne im **s&box Asset Browser** den Ordner `Assets/maps/`.
   - Klicke mit Rechtsklick auf **`example_custom_arena.prefab`** → **Duplicate** und benenne sie z. B. `meine_arena.prefab`.
   - Doppelklicke auf `meine_arena.prefab`, um sie direkt im Prefab-Editor zu bearbeiten!

2. **Oder komplett neu starten:**
   - Erstelle ein neues **GameObject** (z. B. `Meine Arena`) und füge im Inspector über **Add Component → Sidetron Map Builder → `Hub Custom Map (Root)`** hinzu.
   - Stelle dort ein:
     - **Map Name**: z. B. `Weltraum-Station`
     - **Untertitel / Thema**: kurze Beschreibung
     - **Akzentfarbe**: Farbe für Voting-Karten & Schilder
     - **Im Voting anzeigen**: `true` (damit sie automatisch im Lobby-Voting erscheint!)
     - **Abgrund-Höhe (Kill Z)**: Höhe, ab der fallende Spieler ausscheiden (Standard `-180`)
     - **Kompatible Minigames**: Wähle alle Modi aus, die auf deiner Map spielbar sein sollen!

3. **Bauen & Dekorieren:**
   - Platziere als Kind-Objekte unter deinem Root-Objekt beliebige Blöcke (`ModelRenderer` + `BoxCollider`), kostenlose **Asset-Party-Modelle** von `sbox.game`, Lichter (`PointLight`), Deckungen, Brücken und Plattformen.

4. **Marker platzieren** (*Add Component → Sidetron Map Builder*):
   - **`Hub Spawn Point`** *(Pflicht, ideal 6–12×)* — Wo Spieler spawnen (der blaue Vorwärts-Pfeil zeigt die Blickrichtung).
   - **`Hub Jump Pad Marker`** *(optional)* — Erzeugt automatisch ein leuchtendes Sprungfeld (Sprungkraft einstellbar).
   - **`Hub Coin / Drop Spawn`** *(optional)* — Spawns für Goldmünzen/Diamanten (`Coin Rush`) und Waffen-Drops (`Chaos-Wetter`).
   - **`Hub KOTH Zone Marker`** *(optional)* — Punkte für die goldene Capture-Zone in `King of the Hill`.
   - **`Hub Zielscheibe (Target Marker)`** *(optional)* — Schießbare Bonus-Zielscheiben für `Sniper Duel` oder deine Custom Lobby.

5. **Als Prefab speichern & testen:**
   - Speichere dein Prefab unter `Assets/maps/` (z. B. `Assets/maps/meine_arena.prefab`).
   - Dank **Auto-Discovery** (`AutoDiscoverCustomMaps = true` auf `GameHubManager`) wird deine Map beim nächsten Start **automatisch erkannt** und taucht im **Lobby-Voting** auf! *(Optional kannst du sie auch manuell im Inspector von `GameHubManager` unter `Custom Maps` hineinziehen.)*
   - Zum sofortigen Testen drücke **`F5`**, öffne die Konsole und tippe:
     - `hub_maps` — zeigt alle gefundenen Custom Maps mit ihrer Nummer `[1]`, `[2]`, ...
     - `hub_playcustom 1 17` — startet sofort Custom Map #1 mit Minigame #17 (`Laser Tag`)!

---

## Hammer-Maps (`.vmap`) oder Community-Maps nutzen

Du willst lieber eine richtige **Hammer-Map** bauen oder eine vorhandene `.vmap` laden?

1. Erstelle wie oben ein Prefab mit **`Hub Custom Map (Root)`** auf dem Root-Objekt.
2. Füge als Kind-Objekt ein GameObject mit der s&box-Komponente **`Map Instance`** hinzu und wähle deine `.vmap` (oder eine Community-Map aus der Asset Party) aus.
3. Platziere deine **`Hub Spawn Point`**-Marker (und nach Wunsch Jump Pads, Coin Spawns, KOTH Marker) direkt über der Hammer-Geometrie.
4. Speichere als `.prefab` in `Assets/maps/` — fertig!

---

## Eigene Custom Lobby bauen

Du willst auch den **Wartebereich (Lobby)** komplett selbst gestalten?

1. Erstelle ein Prefab mit **`Hub Custom Map (Root)`** und aktiviere **`Als Custom-Lobby verwenden` (`IsCustomLobby = true`)**.
2. Platziere mindestens 4–8 **`Hub Spawn Point`**-Marker.
3. Platziere **`Hub Lobby Voting / Garderoben-Pad`**-Marker:
   - 4 Stück mit `SlotIndex = 0`, `1`, `2`, `3` (die 4 physischen Boden-Voting-Felder + 3D-Schilder erscheinen dort automatisch!)
   - 1 Stück mit `IsWardrobePad = true` (dort erscheint das goldene Avatar-Shop-Podest!)
4. Optional: Platziere **`Hub Zielscheibe`**-Marker für einen eigenen Lobby-Schießstand.
5. Ziehe dein Lobby-Prefab in `Assets/scenes/hub.scene` auf `GameHubManager` → **`Eigene Lobby-Map (Optional)`** (oder lass Auto-Discovery es direkt finden)!
