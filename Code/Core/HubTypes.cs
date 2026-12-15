namespace SidetronGameHub;

/// <summary>
/// High-level lifecycle phases of the Sidetron Game Hub championship loop.
/// </summary>
public enum HubPhase
{
	LobbyWaiting,
	GameVoting,
	RoundCountdown,
	RoundPlaying,
	RoundOver,
	GameOver,
	TournamentOver
}

/// <summary>
/// Identifies the Hub Plaza (None) or one of the 10 playable party minigames.
/// </summary>
public enum MinigameId
{
	None = 0,
	BombTag = 1,
	FloorIsLava = 2,
	ColorPanic = 3,
	TileDrop = 4,
	RedLightGreenLight = 5,
	KingOfTheHill = 6,
	CrownChase = 7,
	SumoRing = 8,
	CoinRush = 9,
	SpinnerSweep = 10
}

/// <summary>
/// Metadata describing each minigame for Lobby Voting, HUD banners, and Scoreboard summaries.
/// </summary>
public sealed record MinigameInfo(
	MinigameId Id,
	string Title,
	string Category,
	string Description,
	string Tip,
	string AccentHex
);

public static class MinigameCatalog
{
	public static readonly IReadOnlyList<MinigameInfo> All = new List<MinigameInfo>
	{
		new(
			MinigameId.BombTag,
			"Bomb Tag",
			"Hot Potato",
			"Gib die tickende Bombe ab, bevor sie explodiert! Letzter Überlebender gewinnt.",
			"Bombenträger sind schneller — nutze Shift-Dash & Linksklick zum Abklatschen!",
			"#f97316"
		),
		new(
			MinigameId.FloorIsLava,
			"Boden ist Lava",
			"Survival Climb",
			"Glühende Lava steigt immer höher! Klettere über Plattformen & Jump Pads nach oben.",
			"Nutze die Jump Pads, um schnell auf die höchsten Türme zu gelangen!",
			"#ef4444"
		),
		new(
			MinigameId.ColorPanic,
			"Color Panic",
			"Farb-Alarm",
			"Renne rechtzeitig auf die angesagte Farbe — alle anderen Felder verschwinden!",
			"Achte auf das Farbbanner oben und halte deinen Dash bereit!",
			"#a855f7"
		),
		new(
			MinigameId.TileDrop,
			"Tile Drop",
			"Bröckel-Boden",
			"Jedes Feld bricht kurz nach dem Betreten weg! Überlebe über 3 Ebenen.",
			"Bleib immer in Bewegung und schneide anderen den Weg ab!",
			"#06b6d4"
		),
		new(
			MinigameId.RedLightGreenLight,
			"Red Light, Green Light",
			"Ampelspiel",
			"Bei GRÜN sprinten, bei ROT sofort einfrieren! Erreiche als Erster die goldene Ziellinie.",
			"Bei GELB sofort abbremsen — jede Bewegung bei ROT eliminiert dich!",
			"#22c55e"
		),
		new(
			MinigameId.KingOfTheHill,
			"King of the Hill",
			"Zonen-Kampf",
			"Halte die wandernde Gold-Zone für Punkte und schubse Gegner hinaus!",
			"Linksklick stößt Gegner mit starkem Knockback aus der Zone!",
			"#eab308"
		),
		new(
			MinigameId.CrownChase,
			"Kronen-Jagd",
			"Keepaway",
			"Schnapp dir die goldene Krone und halte sie so lange wie möglich!",
			"Nutze Jump Pads & Säulen, um Verfolger abzuschütteln. Linksklick klaut die Krone!",
			"#facc15"
		),
		new(
			MinigameId.SumoRing,
			"Sumo Ring",
			"Knockout",
			"Stoße deine Gegner von der schwebenden Sumo-Plattform in den Abgrund!",
			"Linksklick = Power-Schubser! Bleib möglichst nahe an der Ringmitte.",
			"#ec4899"
		),
		new(
			MinigameId.CoinRush,
			"Münz-Fieber",
			"Sammel-Jagd",
			"Sammle in 45 Sekunden die meisten Goldmünzen (+25) und Diamanten (+100)!",
			"Diamanten spawnen auf erhöhten Plattformen — Jump Pads lohnen sich!",
			"#38bdf8"
		),
		new(
			MinigameId.SpinnerSweep,
			"Laser-Karussell",
			"Ausweichen",
			"Springe über den rotierenden Laser-Balken — jede Runde wird er schneller!",
			"Timing beim Springen zählt! Berührung schleudert dich von der Plattform.",
			"#f43f5e"
		)
	};

	public static MinigameInfo Get( MinigameId id )
	{
		foreach ( var info in All )
		{
			if ( info.Id == id )
				return info;
		}

		return new MinigameInfo(
			MinigameId.None,
			"Sidetron Hub Lobby",
			"Warte-Lobby",
			"Warte auf Mitspieler oder stimme für das nächste Minigame ab!",
			"Drücke F zum Wechseln zwischen Mitspielen & Zuschauen, TAB für das globale Scoreboard.",
			"#38bdf8"
		);
	}
}
