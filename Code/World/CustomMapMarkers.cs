namespace SidetronGameHub;

/// <summary>
/// Metadata entry describing a loaded custom map prefab (either dragged into GameHubManager.CustomMaps
/// or auto-discovered from Assets via ResourceLibrary.GetAll&lt;PrefabFile&gt;()).
/// </summary>
public sealed record CustomMapEntry(
	string ResourcePath,
	PrefabFile Prefab,
	string Title,
	string Theme,
	string AccentHex,
	bool IsCustomLobby,
	bool EnableInVoting,
	float KillZ,
	List<MinigameId> CompatibleGames
);

/// <summary>
/// Root component for any user-created Custom Map or Custom Lobby Prefab built in the s&amp;box Editor
/// (using Scene primitives, Asset Party models, or a Hammer .vmap via MapInstance).
/// Place this on the root GameObject of your .prefab and add HubSpawnPoint markers inside.
/// </summary>
[Title( "Hub Custom Map (Root)" )]
[Category( "Sidetron Map Builder" )]
[Icon( "map" )]
public sealed class HubCustomMap : Component
{
	[Property, Group( "Map Info" ), Title( "Map Name" )]
	public string MapTitle { get; set; } = "Meine Custom Map";

	[Property, Group( "Map Info" ), Title( "Untertitel / Thema" )]
	public string ThemeSubtitle { get; set; } = "Custom Arena · Eigene Map";

	[Property, Group( "Map Info" ), Title( "Akzentfarbe" )]
	public Color AccentColor { get; set; } = new( 0.22f, 0.74f, 0.97f, 1f );

	[Property, Group( "Lobby" ), Title( "Als Custom-Lobby verwenden" )]
	public bool IsCustomLobby { get; set; } = false;

	[Property, Group( "Gameplay" ), Title( "Im Voting anzeigen" )]
	public bool EnableInVoting { get; set; } = true;

	[Property, Group( "Gameplay" ), Title( "Abgrund-Höhe (Kill Z)" )]
	public float KillZ { get; set; } = -180f;

	[Property, Group( "Gameplay" ), Title( "Kompatible Minigames" )]
	public List<MinigameId> CompatibleGames { get; set; } = new()
	{
		MinigameId.BombTag,
		MinigameId.KingOfTheHill,
		MinigameId.CrownChase,
		MinigameId.SumoRing,
		MinigameId.CoinRush,
		MinigameId.SpinnerSweep,
		MinigameId.SniperDuel,
		MinigameId.ChaosEvent,
		MinigameId.OneInTheChamber,
		MinigameId.GunGameSprint,
		MinigameId.LaserTag,
		MinigameId.BumperArena
	};

	[Property, Group( "Beleuchtung (Optional)" ), Title( "Sonnenlicht überschreiben" )]
	public bool OverrideSunLighting { get; set; } = false;

	[Property, Group( "Beleuchtung (Optional)" ), Title( "Sonnenfarbe" )]
	public Color SunColor { get; set; } = new( 1f, 0.97f, 0.92f, 1f );

	[Property, Group( "Beleuchtung (Optional)" ), Title( "Himmelsfarbe" )]
	public Color SkyColor { get; set; } = new( 0.25f, 0.36f, 0.54f, 1f );

	public string GetAccentHex()
	{
		var r = (int)Math.Clamp( MathF.Round( AccentColor.r * 255f ), 0, 255 );
		var g = (int)Math.Clamp( MathF.Round( AccentColor.g * 255f ), 0, 255 );
		var b = (int)Math.Clamp( MathF.Round( AccentColor.b * 255f ), 0, 255 );
		return $"#{r:x2}{g:x2}{b:x2}";
	}
}

/// <summary>
/// Marks a player spawn location and facing direction inside a Custom Map or Custom Lobby.
/// Place 4-16 of these around your arena.
/// </summary>
[Title( "Hub Spawn Point" )]
[Category( "Sidetron Map Builder" )]
[Icon( "place" )]
public sealed class HubSpawnPoint : Component
{
}

/// <summary>
/// Marks a collectible spawn location for Coin Rush (Gold Coin / Diamond) and Chaos Weapon Drops.
/// </summary>
[Title( "Hub Coin / Drop Spawn" )]
[Category( "Sidetron Map Builder" )]
[Icon( "monetization_on" )]
public sealed class HubCoinSpawn : Component
{
	[Property, Title( "Als Diamant (+100 Pkt)" )]
	public bool IsDiamond { get; set; } = false;
}

/// <summary>
/// Marks a capture zone position for King of the Hill on a Custom Map.
/// </summary>
[Title( "Hub KOTH Zone Marker" )]
[Category( "Sidetron Map Builder" )]
[Icon( "flag" )]
public sealed class HubHillMarker : Component
{
}

/// <summary>
/// Marks a shootable bonus target plate for Sniper Duel or aim practice in a Custom Lobby.
/// </summary>
[Title( "Hub Zielscheibe (Target Marker)" )]
[Category( "Sidetron Map Builder" )]
[Icon( "gps_fixed" )]
public sealed class HubTargetMarker : Component
{
	[Property, Title( "Bewegungsweite (Y-Achse)" )]
	public float MoveRangeY { get; set; } = 0f;
}

/// <summary>
/// Converts this GameObject into a working Jump Pad on a Custom Map.
/// If no ModelRenderer is present, ArenaBuilder spawns a glowing cyan pad automatically.
/// </summary>
[Title( "Hub Jump Pad Marker" )]
[Category( "Sidetron Map Builder" )]
[Icon( "arrow_upward" )]
public sealed class HubJumpPadMarker : Component
{
	[Property, Title( "Sprungkraft" )]
	public float LaunchVelocity { get; set; } = 680f;

	[Property, Title( "Abklingzeit (s)" )]
	public float Cooldown { get; set; } = 0.45f;
}

/// <summary>
/// Marks a physical floor Voting Pad (Slot 0..3) or the Avatar Wardrobe Pedestal inside a Custom Lobby.
/// </summary>
[Title( "Hub Lobby Voting / Garderoben-Pad" )]
[Category( "Sidetron Map Builder" )]
[Icon( "how_to_vote" )]
public sealed class HubVotePadMarker : Component
{
	[Property, Title( "Voting-Slot (0 bis 3)" )]
	public int SlotIndex { get; set; } = 0;

	[Property, Title( "Ist Avatar-Garderoben-Podest" )]
	public bool IsWardrobePad { get; set; } = false;
}

/// <summary>
/// Deterministic registry that collects all Custom Map prefabs from both GameHubManager.CustomMaps
/// and automatic ResourceLibrary discovery, so host and every client resolve identical ResourcePaths.
/// </summary>
public static class CustomMapRegistry
{
	private static readonly List<CustomMapEntry> _entries = new();
	private static bool _initialized;

	public static IReadOnlyList<CustomMapEntry> All
	{
		get
		{
			if ( !_initialized )
				Refresh();
			return _entries;
		}
	}

	public static void Refresh( IEnumerable<PrefabFile> explicitPrefabs = null, PrefabFile explicitLobby = null, bool autoDiscover = true )
	{
		_entries.Clear();
		_initialized = true;

		var seen = new HashSet<string>( StringComparer.OrdinalIgnoreCase );

		void TryAdd( PrefabFile pf, bool forceLobby = false )
		{
			if ( pf is null || string.IsNullOrWhiteSpace( pf.ResourcePath ) )
				return;

			var normPath = NormalizePath( pf.ResourcePath );
			if ( !seen.Add( normPath ) )
				return;

			var prefabScene = SceneUtility.GetPrefabScene( pf );
			if ( prefabScene is null )
				return;

			var meta = prefabScene.GetComponent<HubCustomMap>( true );
			if ( meta is null && !forceLobby )
				return;

			var title = !string.IsNullOrWhiteSpace( meta?.MapTitle )
				? meta.MapTitle
				: GetFileTitle( normPath );
			var theme = !string.IsNullOrWhiteSpace( meta?.ThemeSubtitle )
				? meta.ThemeSubtitle
				: "Custom Arena · Eigene Map";
			var accent = meta is not null ? meta.GetAccentHex() : "#38bdf8";
			var isLobby = forceLobby || (meta?.IsCustomLobby ?? false);
			var inVoting = !isLobby && (meta?.EnableInVoting ?? true);
			var killZ = meta?.KillZ ?? -180f;

			var games = meta?.CompatibleGames is { Count: > 0 }
				? new List<MinigameId>( meta.CompatibleGames )
				: new List<MinigameId>
				{
					MinigameId.BombTag, MinigameId.KingOfTheHill, MinigameId.CrownChase,
					MinigameId.CoinRush, MinigameId.SniperDuel, MinigameId.ChaosEvent,
					MinigameId.OneInTheChamber, MinigameId.GunGameSprint, MinigameId.LaserTag,
					MinigameId.BumperArena, MinigameId.SumoRing
				};

			_entries.Add( new CustomMapEntry(
				normPath,
				pf,
				title,
				theme,
				accent,
				isLobby,
				inVoting,
				killZ,
				games
			) );
		}

		if ( explicitLobby is not null )
			TryAdd( explicitLobby, forceLobby: true );

		if ( explicitPrefabs is not null )
		{
			foreach ( var pf in explicitPrefabs )
				TryAdd( pf );
		}

		if ( autoDiscover )
		{
			var allPrefabs = ResourceLibrary.GetAll<PrefabFile>()
				.OrderBy( p => p.ResourcePath, StringComparer.OrdinalIgnoreCase );

			foreach ( var pf in allPrefabs )
				TryAdd( pf );
		}

		_entries.Sort( ( a, b ) => string.Compare( a.ResourcePath, b.ResourcePath, StringComparison.OrdinalIgnoreCase ) );
	}

	public static CustomMapEntry Find( string resourcePath )
	{
		if ( string.IsNullOrWhiteSpace( resourcePath ) )
			return null;

		var norm = NormalizePath( resourcePath );
		foreach ( var e in All )
		{
			if ( string.Equals( e.ResourcePath, norm, StringComparison.OrdinalIgnoreCase ) )
				return e;
		}
		return null;
	}

	public static PrefabFile ResolvePrefab( string resourcePath )
	{
		if ( string.IsNullOrWhiteSpace( resourcePath ) )
			return null;

		var entry = Find( resourcePath );
		if ( entry?.Prefab is not null )
			return entry.Prefab;

		return ResourceLibrary.Get<PrefabFile>( NormalizePath( resourcePath ) );
	}

	public static IEnumerable<CustomMapEntry> GetCompatibleForGame( MinigameId game )
	{
		foreach ( var e in All )
		{
			if ( !e.EnableInVoting || e.IsCustomLobby )
				continue;

			if ( e.CompatibleGames.Contains( game ) )
				yield return e;
		}
	}

	public static CustomMapEntry GetCustomLobby( PrefabFile explicitLobby = null )
	{
		if ( explicitLobby is not null )
		{
			var norm = NormalizePath( explicitLobby.ResourcePath );
			return Find( norm );
		}

		foreach ( var e in All )
		{
			if ( e.IsCustomLobby )
				return e;
		}
		return null;
	}

	public static string NormalizePath( string path )
	{
		return string.IsNullOrWhiteSpace( path )
			? string.Empty
			: path.Trim().Replace( '\\', '/' );
	}

	private static string GetFileTitle( string normalizedPath )
	{
		var slash = normalizedPath.LastIndexOf( '/' );
		var name = slash >= 0 ? normalizedPath[(slash + 1)..] : normalizedPath;
		var dot = name.LastIndexOf( '.' );
		if ( dot > 0 ) name = name[..dot];
		return name.Replace( '_', ' ' );
	}
}
