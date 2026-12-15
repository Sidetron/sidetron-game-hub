namespace SidetronGameHub;

/// <summary>
/// Clean, decoupled round and championship states of Sidetron Game Hub.
/// </summary>
public enum HubPhase
{
	Waiting,
	Voting,
	Intro,
	Playing,
	RoundEnd,
	GameOver,
	TournamentOver
}

/// <summary>
/// All 18 playable minigames (10 classic party games + 8 PvP/action/chaos modes).
/// </summary>
public enum MinigameId
{
	None = 0,
	// Classic 10 Minigames (all preserved!)
	BombTag = 1,
	FloorIsLava = 2,
	ColorPanic = 3,
	TileDrop = 4,
	RedLightGreenLight = 5,
	KingOfTheHill = 6,
	CrownChase = 7,
	SumoRing = 8,
	CoinRush = 9,
	SpinnerSweep = 10,
	// 8 New PvP, Weapon & Chaos Minigames!
	SniperDuel = 11,
	SplatPaint = 12,
	ChaosEvent = 13,
	ShrinkingLMS = 14,
	OneInTheChamber = 15,
	GunGameSprint = 16,
	LaserTag = 17,
	BumperArena = 18
}

/// <summary>
/// Standalone arena maps that can be paired cleanly with compatible minigames during Voting.
/// </summary>
public enum MapId
{
	HubPlaza = 0,
	NeonColosseum = 1,
	SkylineTowers = 2,
	PaintGridArena = 3,
	ShrinkingIsland = 4,
	VolcanoTower = 5,
	CyberTrack = 6,
	BunkerArena = 7
}

/// <summary>
/// Random live modifiers rolled during the Chaos-Wetter / Event-Runde minigame.
/// </summary>
public enum ChaosModifier
{
	None = 0,
	LowGravity = 1,
	TurboSpeed = 2,
	BlackoutFlashlight = 3,
	WeaponDrops = 4,
	MeteorProps = 5
}

public sealed record MapInfo(
	MapId Id,
	string Title,
	string Theme,
	string AccentHex
);

public sealed record MinigameInfo(
	MinigameId Id,
	string Title,
	string Category,
	string ShortGoal,
	string RuleLine,
	string AccentHex,
	MapId[] CompatibleMaps,
	WeaponId DefaultWeapon = WeaponId.None
);

public static class MapCatalog
{
	public static readonly IReadOnlyList<MapInfo> All = new List<MapInfo>
	{
		new( MapId.HubPlaza, "Sidetron Hub Plaza", "Lobby · Voting-Pads · Zielscheiben", "#38bdf8" ),
		new( MapId.NeonColosseum, "Neon Colosseum", "Mehrstufige Arena · Deckungen & Jump Pads", "#f97316" ),
		new( MapId.SkylineTowers, "Skyline Rooftops", "Gegenüberliegende Hochhaus-Stege & Deckungen", "#0ea5e9" ),
		new( MapId.PaintGridArena, "Chroma Grid", "64 interaktive Leuchtfelder über dem Abgrund", "#a855f7" ),
		new( MapId.ShrinkingIsland, "Abgrund-Plattform", "Schwebende Konzentrik-Ringe ohne Mauern", "#ec4899" ),
		new( MapId.VolcanoTower, "Vulkan-Turm", "4-Ebenen Kletterturm über steigender Lava", "#ef4444" ),
		new( MapId.CyberTrack, "Cyber-Rennstrecke", "2400u Neon-Sprint mit Hindernissen & Ampel", "#22c55e" ),
		new( MapId.BunkerArena, "Taktik-Bunker", "Symmetrische PvP-Nahkampf- & Flanken-Arena", "#eab308" )
	};

	public static MapInfo Get( MapId id )
	{
		foreach ( var m in All )
		{
			if ( m.Id == id ) return m;
		}
		return All[0];
	}
}

public static class MinigameCatalog
{
	public static readonly IReadOnlyList<MinigameInfo> All = new List<MinigameInfo>
	{
		// ---- Classic 10 Minigames ----
		new(
			MinigameId.BombTag,
			"Bomb Tag",
			"Party",
			"Werde die tickende Bombe vor der Explosion los!",
			"Lauf in andere hinein oder drücke LMB zum Abklatschen — Bombenträger sind schneller.",
			"#f97316",
			new[] { MapId.NeonColosseum, MapId.BunkerArena }
		),
		new(
			MinigameId.FloorIsLava,
			"Boden ist Lava",
			"Survival",
			"Klettere über Plattformen & Jump Pads, bevor die Lava dich erreicht!",
			"Weiche der steigenden Lava aus — wer am höchsten überlebt, gewinnt.",
			"#ef4444",
			new[] { MapId.VolcanoTower }
		),
		new(
			MinigameId.ColorPanic,
			"Color Panic",
			"Reaktion",
			"Renne rechtzeitig auf die angesagte Bodenfarbe!",
			"Alle falschen Felder verschwinden nach dem Countdown — nutze Shift-Dash!",
			"#a855f7",
			new[] { MapId.PaintGridArena }
		),
		new(
			MinigameId.TileDrop,
			"Tile Drop",
			"Survival",
			"Bleib in Bewegung — jedes Feld bricht unter dir weg!",
			"Überlebe über 3 zerfallende Ebenen und schneide anderen den Weg ab.",
			"#06b6d4",
			new[] { MapId.PaintGridArena }
		),
		new(
			MinigameId.RedLightGreenLight,
			"Red Light, Green Light",
			"Rennen",
			"Sprinte bei GRÜN ins goldene Ziel — bei ROT sofort einfrieren!",
			"Jede Bewegung bei ROT eliminiert dich sofort. Bei GELB abbremsen!",
			"#22c55e",
			new[] { MapId.CyberTrack }
		),
		new(
			MinigameId.KingOfTheHill,
			"King of the Hill",
			"PvP · Zone",
			"Halte die wandernde Gold-Zone für die meisten Punkte!",
			"Drücke LMB, um Rivalen mit starkem Knockback aus der Zone zu stoßen.",
			"#eab308",
			new[] { MapId.NeonColosseum, MapId.BunkerArena }
		),
		new(
			MinigameId.CrownChase,
			"Kronen-Jagd",
			"Party",
			"Schnapp dir die goldene Krone und halte sie so lange wie möglich!",
			"Berühre den Träger oder drücke LMB, um die Krone zu klauen.",
			"#facc15",
			new[] { MapId.NeonColosseum, MapId.BunkerArena }
		),
		new(
			MinigameId.SumoRing,
			"Sumo Ring",
			"PvP · KO",
			"Stoße alle Gegner von der schwebenden Plattform!",
			"LMB = Power-Schubser, Shift = Dash. Bleib nahe der Mitte!",
			"#ec4899",
			new[] { MapId.ShrinkingIsland }
		),
		new(
			MinigameId.CoinRush,
			"Münz-Fieber",
			"Sammeln",
			"Sammle die meisten Goldmünzen (+25) und Diamanten (+100)!",
			"Nutze Jump Pads für erhöhte Diamant-Plattformen — höchste Punktzahl gewinnt.",
			"#38bdf8",
			new[] { MapId.NeonColosseum, MapId.VolcanoTower }
		),
		new(
			MinigameId.SpinnerSweep,
			"Laser-Karussell",
			"Ausweichen",
			"Springe über die immer schneller rotierenden Laser-Balken!",
			"Timing mit Leertaste — wer getroffen wird, fliegt in den Abgrund!",
			"#f43f5e",
			new[] { MapId.ShrinkingIsland }
		),

		// ---- 8 New PvP, Weapon & Chaos Minigames ----
		new(
			MinigameId.SniperDuel,
			"Scharfschützen-Duell",
			"PvP · Sniper",
			"Schalte Gegner oder goldene Zielscheiben auf den Stegen aus!",
			"LMB = Präzisions-Railgun (1-Treffer-Eliminierung). Geh hinter Deckungen in Schutz!",
			"#0ea5e9",
			new[] { MapId.SkylineTowers, MapId.NeonColosseum },
			WeaponId.SniperRifle
		),
		new(
			MinigameId.SplatPaint,
			"Splat / Paint-Arena",
			"PvP · Farbe",
			"Färbe die größte Bodenfläche in deiner Spielerfarbe ein!",
			"LMB feuert den Paint-Blaster — Laufen färbt ebenfalls! Meiste Felder nach 35s gewinnen.",
			"#c026d3",
			new[] { MapId.PaintGridArena },
			WeaponId.PaintBlaster
		),
		new(
			MinigameId.ChaosEvent,
			"Chaos-Wetter",
			"Chaos · PvP",
			"Überlebe & sammle Punkte unter ständig wechselnden Chaos-Events!",
			"Alle 10s neuer Modifikator: Mond-Gravitation, Turbo, Blackout-Taschenlampe, Waffen-Drops oder Meteore!",
			"#f59e0b",
			new[] { MapId.NeonColosseum, MapId.BunkerArena },
			WeaponId.LaserRifle
		),
		new(
			MinigameId.ShrinkingLMS,
			"Schrumpf-Arena LMS",
			"PvP · LMS",
			"Letzter Überlebender auf der schrumpfenden Insel gewinnt!",
			"Alle 5s brechen äußere Ring-Teile weg — stoße Gegner mit Laser & Hammer ins Nichts!",
			"#e11d48",
			new[] { MapId.ShrinkingIsland },
			WeaponId.BumperHammer
		),
		new(
			MinigameId.OneInTheChamber,
			"One in the Chamber",
			"PvP · Duell",
			"1 tödlicher Schuss — jeder Kill lädt deine Kugel sofort nach!",
			"LMB schießt (1-Hit-KO). Ist das Magazin leer, eliminiert LMB im Nahkampf!",
			"#fbbf24",
			new[] { MapId.BunkerArena, MapId.SkylineTowers, MapId.NeonColosseum },
			WeaponId.ChamberPistol
		),
		new(
			MinigameId.GunGameSprint,
			"Gun-Game-Sprint",
			"PvP · Eskalation",
			"Steige durch 5 Waffenstufen per Eliminierung — wer zuerst durch ist, gewinnt!",
			"Hammer -> Paint-Blaster -> Laser -> Sniper -> Gold-Revolver! Schneller Respawn (2s).",
			"#10b981",
			new[] { MapId.BunkerArena, MapId.NeonColosseum },
			WeaponId.BumperHammer
		),
		new(
			MinigameId.LaserTag,
			"Laser-Tag Arena",
			"PvP · Shooter",
			"Erziele die meisten Laser-Eliminierungen in 40 Sekunden!",
			"LMB feuert schnelle Laserpulse (3 Treffer = KO, +100 Pkt). Schneller 2s Respawn!",
			"#06b6d4",
			new[] { MapId.BunkerArena, MapId.SkylineTowers, MapId.NeonColosseum },
			WeaponId.LaserRifle
		),
		new(
			MinigameId.BumperArena,
			"Bumper-Hammer-Arena",
			"PvP · Nahkampf",
			"Schleudere alle Gegner mit dem Mega-Bumper-Hammer von der Insel!",
			"LMB entfesselt eine gigantische Schockwelle — perfekt für chaotische Ketten-KOs!",
			"#f472b6",
			new[] { MapId.ShrinkingIsland, MapId.NeonColosseum },
			WeaponId.BumperHammer
		)
	};

	public static MinigameInfo Get( MinigameId id )
	{
		foreach ( var info in All )
		{
			if ( info.Id == id ) return info;
		}

		return new MinigameInfo(
			MinigameId.None,
			"Sidetron Hub Plaza",
			"Warte-Lobby",
			"Stimme für das nächste Spiel ab oder passe deinen Avatar an!",
			"Betritt ein Voting-Feld, drücke B für den Avatar-Shop oder F zum Zuschauen.",
			"#38bdf8",
			new[] { MapId.HubPlaza }
		);
	}

	public static MapId PickMapForGame( MinigameId id )
	{
		var info = Get( id );
		if ( info.CompatibleMaps is null || info.CompatibleMaps.Length == 0 )
			return MapId.NeonColosseum;

		return info.CompatibleMaps[Random.Shared.Int( 0, info.CompatibleMaps.Length - 1 )];
	}
}
