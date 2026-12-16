using System.Globalization;
using System.Text;

namespace SidetronGameHub;

/// <summary>
/// Global Sidetron Game Hub engine configuration persisted as YAML in FileSystem.Data (sidetron_config/engine.yml).
/// </summary>
public sealed class HubEngineConfig
{
	public string ActiveLobbyId { get; set; } = "default";
	public int GamesPerCycle { get; set; } = 10;
	public float VoteDuration { get; set; } = 18f;
	public float GameBlockDuration { get; set; } = 300f;
	public int MinPlayersToStart { get; set; } = 2;
	public bool AllowBots { get; set; } = true;
}

/// <summary>
/// Per-game module configuration persisted as YAML in sidetron_config/modules/{game_key}/config.yml.
/// Lets server admins enable/disable individual games, configure multiple maps per game, and tune settings.
/// </summary>
public sealed class GameModuleConfig
{
	public string GameKey { get; set; } = string.Empty;
	public MinigameId Id { get; set; } = MinigameId.None;
	public bool Enabled { get; set; } = true;
	public string DisplayName { get; set; } = string.Empty;
	public string RuleLine { get; set; } = string.Empty;
	public float RoundDuration { get; set; } = 30f;
	public float PointsMultiplier { get; set; } = 1.0f;
	public List<string> Maps { get; set; } = new();
	public Dictionary<string, string> Settings { get; set; } = new();
}

/// <summary>
/// Lightweight, sandbox-safe YAML reader/writer and config store for Sidetron Game Hub.
/// Stores all configs under FileSystem.Data/sidetron_config/.
/// </summary>
public static class ModuleConfigStore
{
	public const string ConfigRoot = "sidetron_config";
	public const string ModulesRoot = "sidetron_config/modules";
	private const string EnginePath = "sidetron_config/engine.yml";
	private const string AdminsPath = "sidetron_config/admins.yml";

	public static HubEngineConfig Engine { get; private set; } = new();
	public static HashSet<string> AdminSteamIds { get; } = new( StringComparer.OrdinalIgnoreCase );

	public static void EnsureDirectories()
	{
		if ( !FileSystem.Data.DirectoryExists( ConfigRoot ) )
			FileSystem.Data.CreateDirectory( ConfigRoot );
		if ( !FileSystem.Data.DirectoryExists( ModulesRoot ) )
			FileSystem.Data.CreateDirectory( ModulesRoot );
	}

	public static string GetGameKey( MinigameId id ) => id switch
	{
		MinigameId.BombTag => "bomb_tag",
		MinigameId.FloorIsLava => "floor_is_lava",
		MinigameId.ColorPanic => "color_panic",
		MinigameId.TileDrop => "tile_drop",
		MinigameId.RedLightGreenLight => "red_light_green_light",
		MinigameId.KingOfTheHill => "king_of_the_hill",
		MinigameId.CrownChase => "crown_chase",
		MinigameId.SumoRing => "sumo_ring",
		MinigameId.CoinRush => "coin_rush",
		MinigameId.SpinnerSweep => "spinner_sweep",
		MinigameId.SniperDuel => "sniper_duel",
		MinigameId.SplatPaint => "splat_paint",
		MinigameId.ChaosEvent => "chaos_event",
		MinigameId.ShrinkingLMS => "shrinking_lms",
		MinigameId.OneInTheChamber => "one_in_the_chamber",
		MinigameId.GunGameSprint => "gun_game_sprint",
		MinigameId.LaserTag => "laser_tag",
		MinigameId.BumperArena => "bumper_arena",
		_ => id.ToString().ToLowerInvariant()
	};

	public static MinigameId ParseGameId( string input )
	{
		if ( string.IsNullOrWhiteSpace( input ) )
			return MinigameId.None;

		var clean = input.Trim().ToLowerInvariant();
		if ( int.TryParse( clean, out var num ) && Enum.IsDefined( typeof( MinigameId ), num ) )
			return (MinigameId)num;

		foreach ( MinigameId id in Enum.GetValues( typeof( MinigameId ) ) )
		{
			if ( id == MinigameId.None ) continue;
			if ( GetGameKey( id ) == clean || id.ToString().ToLowerInvariant() == clean )
				return id;
			var info = MinigameCatalog.Get( id );
			if ( info is not null && info.Title.ToLowerInvariant().Replace( " ", "_" ) == clean )
				return id;
		}
		return MinigameId.None;
	}

	public static void LoadEngineAndAdmins()
	{
		EnsureDirectories();

		if ( FileSystem.Data.FileExists( EnginePath ) )
		{
			try
			{
				var doc = ParseYaml( FileSystem.Data.ReadAllText( EnginePath ) );
				Engine = new HubEngineConfig
				{
					ActiveLobbyId = GetString( doc.Scalars, "active_lobby", "default" ),
					GamesPerCycle = Math.Clamp( GetInt( doc.Scalars, "games_per_cycle", 10 ), 1, 30 ),
					VoteDuration = Math.Clamp( GetFloat( doc.Scalars, "vote_duration", 18f ), 5f, 120f ),
					GameBlockDuration = Math.Clamp( GetFloat( doc.Scalars, "game_block_duration", 300f ), 30f, 1800f ),
					MinPlayersToStart = Math.Clamp( GetInt( doc.Scalars, "min_players_to_start", 2 ), 1, 16 ),
					AllowBots = GetBool( doc.Scalars, "allow_bots", true )
				};
			}
			catch ( Exception ex )
			{
				Log.Warning( $"[SidetronEngine] Failed to read {EnginePath}: {ex.Message}" );
				Engine = new HubEngineConfig();
			}
		}
		else
		{
			Engine = new HubEngineConfig();
			SaveEngine();
		}

		AdminSteamIds.Clear();
		if ( FileSystem.Data.FileExists( AdminsPath ) )
		{
			try
			{
				var doc = ParseYaml( FileSystem.Data.ReadAllText( AdminsPath ) );
				if ( doc.Lists.TryGetValue( "admins", out var list ) )
				{
					foreach ( var item in list )
					{
						if ( !string.IsNullOrWhiteSpace( item ) )
							AdminSteamIds.Add( item.Trim() );
					}
				}
			}
			catch ( Exception ex )
			{
				Log.Warning( $"[SidetronEngine] Failed to read {AdminsPath}: {ex.Message}" );
			}
		}
		else
		{
			SaveAdmins();
		}
	}

	public static void SaveEngine()
	{
		EnsureDirectories();
		var sb = new StringBuilder();
		sb.AppendLine( "# Sidetron Game Hub - Engine Configuration" );
		sb.AppendLine( $"active_lobby: {Engine.ActiveLobbyId}" );
		sb.AppendLine( $"games_per_cycle: {Engine.GamesPerCycle}" );
		sb.AppendLine( $"vote_duration: {Engine.VoteDuration.ToString( CultureInfo.InvariantCulture )}" );
		sb.AppendLine( $"game_block_duration: {Engine.GameBlockDuration.ToString( CultureInfo.InvariantCulture )}" );
		sb.AppendLine( $"min_players_to_start: {Engine.MinPlayersToStart}" );
		sb.AppendLine( $"allow_bots: {(Engine.AllowBots ? "true" : "false")}" );
		FileSystem.Data.WriteAllText( EnginePath, sb.ToString() );
	}

	public static void SaveAdmins()
	{
		EnsureDirectories();
		var sb = new StringBuilder();
		sb.AppendLine( "# SteamID64 list of server admins allowed to use /map, /lobby, /game commands" );
		sb.AppendLine( "admins:" );
		foreach ( var id in AdminSteamIds.OrderBy( x => x ) )
			sb.AppendLine( $"  - {id}" );
		FileSystem.Data.WriteAllText( AdminsPath, sb.ToString() );
	}

	public static GameModuleConfig LoadOrCreateModuleConfig( MinigameId id )
	{
		EnsureDirectories();
		var key = GetGameKey( id );
		var folder = $"{ModulesRoot}/{key}";
		if ( !FileSystem.Data.DirectoryExists( folder ) )
			FileSystem.Data.CreateDirectory( folder );

		var path = $"{folder}/config.yml";
		var info = MinigameCatalog.Get( id );
		var defMaps = info.CompatibleMaps.Select( m => $"builtin:{m}" ).ToList();

		if ( FileSystem.Data.FileExists( path ) )
		{
			try
			{
				var doc = ParseYaml( FileSystem.Data.ReadAllText( path ) );
				var cfg = new GameModuleConfig
				{
					GameKey = key,
					Id = id,
					Enabled = GetBool( doc.Scalars, "enabled", true ),
					DisplayName = GetString( doc.Scalars, "display_name", info.Title ),
					RuleLine = GetString( doc.Scalars, "rule_line", info.RuleLine ),
					RoundDuration = Math.Clamp( GetFloat( doc.Scalars, "round_duration", 30f ), 10f, 300f ),
					PointsMultiplier = Math.Clamp( GetFloat( doc.Scalars, "points_multiplier", 1.0f ), 0.1f, 10f ),
					Maps = doc.Lists.TryGetValue( "maps", out var mList ) && mList.Count > 0 ? new List<string>( mList ) : defMaps,
					Settings = doc.Maps.TryGetValue( "settings", out var sMap ) ? new Dictionary<string, string>( sMap ) : new Dictionary<string, string>()
				};
				return cfg;
			}
			catch ( Exception ex )
			{
				Log.Warning( $"[SidetronEngine] Failed to read {path}: {ex.Message}" );
			}
		}

		var fresh = new GameModuleConfig
		{
			GameKey = key,
			Id = id,
			Enabled = true,
			DisplayName = info.Title,
			RuleLine = info.RuleLine,
			RoundDuration = 30f,
			PointsMultiplier = 1.0f,
			Maps = defMaps,
			Settings = new Dictionary<string, string>
			{
				{ "weapon", info.DefaultWeapon.ToString() }
			}
		};
		SaveModuleConfig( fresh );
		return fresh;
	}

	public static void SaveModuleConfig( GameModuleConfig cfg )
	{
		if ( cfg is null || cfg.Id == MinigameId.None ) return;
		EnsureDirectories();

		var key = string.IsNullOrEmpty( cfg.GameKey ) ? GetGameKey( cfg.Id ) : cfg.GameKey;
		var folder = $"{ModulesRoot}/{key}";
		if ( !FileSystem.Data.DirectoryExists( folder ) )
			FileSystem.Data.CreateDirectory( folder );

		var sb = new StringBuilder();
		sb.AppendLine( $"# Sidetron Game Module Config: {cfg.DisplayName}" );
		sb.AppendLine( $"id: {(int)cfg.Id}" );
		sb.AppendLine( $"key: {key}" );
		sb.AppendLine( $"enabled: {(cfg.Enabled ? "true" : "false")}" );
		sb.AppendLine( $"display_name: {EscapeYaml( cfg.DisplayName )}" );
		sb.AppendLine( $"rule_line: {EscapeYaml( cfg.RuleLine )}" );
		sb.AppendLine( $"round_duration: {cfg.RoundDuration.ToString( CultureInfo.InvariantCulture )}" );
		sb.AppendLine( $"points_multiplier: {cfg.PointsMultiplier.ToString( CultureInfo.InvariantCulture )}" );
		sb.AppendLine( "maps:" );
		foreach ( var m in cfg.Maps )
			sb.AppendLine( $"  - {m}" );
		sb.AppendLine( "settings:" );
		foreach ( var kv in cfg.Settings )
			sb.AppendLine( $"  {kv.Key}: {EscapeYaml( kv.Value )}" );

		FileSystem.Data.WriteAllText( $"{folder}/config.yml", sb.ToString() );
	}

	// ---- Lightweight YAML Parser & Serializer ----

	public sealed class YamlDoc
	{
		public Dictionary<string, string> Scalars { get; } = new( StringComparer.OrdinalIgnoreCase );
		public Dictionary<string, List<string>> Lists { get; } = new( StringComparer.OrdinalIgnoreCase );
		public Dictionary<string, Dictionary<string, string>> Maps { get; } = new( StringComparer.OrdinalIgnoreCase );
	}

	public static YamlDoc ParseYaml( string text )
	{
		var doc = new YamlDoc();
		if ( string.IsNullOrEmpty( text ) )
			return doc;

		string currentSection = null;
		var lines = text.Replace( "\r\n", "\n" ).Split( '\n' );

		foreach ( var rawLine in lines )
		{
			if ( string.IsNullOrWhiteSpace( rawLine ) )
				continue;

			var trimmed = rawLine.Trim();
			if ( trimmed.StartsWith( '#' ) )
				continue;

			var indent = rawLine.Length - rawLine.TrimStart().Length;

			if ( indent == 0 )
			{
				var colon = trimmed.IndexOf( ':' );
				if ( colon <= 0 ) continue;

				var key = trimmed.Substring( 0, colon ).Trim();
				var val = trimmed.Substring( colon + 1 ).Trim();

				if ( string.IsNullOrEmpty( val ) )
				{
					currentSection = key;
				}
				else
				{
					currentSection = null;
					doc.Scalars[key] = Unquote( val );
				}
			}
			else if ( currentSection is not null )
			{
				if ( trimmed.StartsWith( "- " ) )
				{
					if ( !doc.Lists.TryGetValue( currentSection, out var list ) )
					{
						list = new List<string>();
						doc.Lists[currentSection] = list;
					}
					list.Add( Unquote( trimmed.Substring( 2 ).Trim() ) );
				}
				else
				{
					var colon = trimmed.IndexOf( ':' );
					if ( colon > 0 )
					{
						if ( !doc.Maps.TryGetValue( currentSection, out var map ) )
						{
							map = new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase );
							doc.Maps[currentSection] = map;
						}
						var k = trimmed.Substring( 0, colon ).Trim();
						var v = trimmed.Substring( colon + 1 ).Trim();
						map[k] = Unquote( v );
					}
				}
			}
		}

		return doc;
	}

	private static string Unquote( string s )
	{
		if ( s.Length >= 2 && ((s.StartsWith( '"' ) && s.EndsWith( '"' )) || (s.StartsWith( '\'' ) && s.EndsWith( '\'' ))) )
			return s.Substring( 1, s.Length - 2 );
		return s;
	}

	public static string EscapeYaml( string s )
	{
		if ( string.IsNullOrEmpty( s ) ) return "\"\"";
		if ( s.Contains( ':' ) || s.Contains( '#' ) || s.Contains( '"' ) || s.StartsWith( ' ' ) || s.EndsWith( ' ' ) )
			return $"\"{s.Replace( "\"", "\\\"" )}\"";
		return s;
	}

	public static string GetString( Dictionary<string, string> dict, string key, string fallback )
		=> dict.TryGetValue( key, out var v ) && !string.IsNullOrEmpty( v ) ? v : fallback;

	public static int GetInt( Dictionary<string, string> dict, string key, int fallback )
		=> dict.TryGetValue( key, out var v ) && int.TryParse( v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var i ) ? i : fallback;

	public static float GetFloat( Dictionary<string, string> dict, string key, float fallback )
		=> dict.TryGetValue( key, out var v ) && float.TryParse( v, NumberStyles.Float, CultureInfo.InvariantCulture, out var f ) ? f : fallback;

	public static bool GetBool( Dictionary<string, string> dict, string key, bool fallback )
	{
		if ( !dict.TryGetValue( key, out var v ) ) return fallback;
		var low = v.Trim().ToLowerInvariant();
		if ( low is "true" or "1" or "yes" or "on" ) return true;
		if ( low is "false" or "0" or "no" or "off" ) return false;
		return fallback;
	}
}
