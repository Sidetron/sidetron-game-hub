using System.Globalization;
using System.Text;

namespace SidetronGameHub;

public sealed class YamlSpawnPoint
{
	public float X { get; set; }
	public float Y { get; set; }
	public float Z { get; set; }
	public float Yaw { get; set; }
}

public sealed class YamlZone
{
	public string Type { get; set; } = "hill"; // hill, coin, diamond, bumper, cover, jumppad, target, paint, weapon
	public float X { get; set; }
	public float Y { get; set; }
	public float Z { get; set; }
	public float Radius { get; set; } = 140f;
	public string Param { get; set; } = string.Empty;
}

public sealed class YamlBlock
{
	public float X { get; set; }
	public float Y { get; set; }
	public float Z { get; set; }
	public float SizeX { get; set; } = 160f;
	public float SizeY { get; set; } = 160f;
	public float SizeZ { get; set; } = 40f;
	public float Yaw { get; set; }
	public string ColorHex { get; set; } = "#334155";
	public string Shape { get; set; } = "box"; // box | sphere | ramp | crate | light
}

public sealed class YamlVotePad
{
	public int SlotIndex { get; set; }
	public float X { get; set; }
	public float Y { get; set; }
	public float Z { get; set; }
	public bool IsWardrobe { get; set; }
}

public sealed class YamlHologram
{
	public float X { get; set; }
	public float Y { get; set; }
	public float Z { get; set; }
	public float Yaw { get; set; }
	public string AccentHex { get; set; } = "#38bdf8";
	public string Title { get; set; } = "SIDETRON";
	public string Subtitle { get; set; } = string.Empty;
}

/// <summary>
/// Complete YAML-backed custom arena map definition (creatable in-game via admin commands or on disk).
/// </summary>
public sealed class YamlMapData
{
	public string Id { get; set; } = "custom_arena";
	public string Name { get; set; } = "Custom Arena";
	public float BorderRadius { get; set; } = 820f;
	public string BorderShape { get; set; } = "circle"; // circle | box
	public float BorderHeight { get; set; } = 140f;
	public float VoidY { get; set; } = -175f;
	public float FloorRadius { get; set; } = 740f;
	public string FloorColor { get; set; } = "#1e293b";
	public List<MinigameId> Games { get; set; } = new();
	public List<YamlSpawnPoint> Spawns { get; set; } = new();
	public List<YamlZone> Zones { get; set; } = new();
	public List<YamlBlock> Blocks { get; set; } = new();
	public List<YamlHologram> Holograms { get; set; } = new();
}

/// <summary>
/// Complete YAML-backed custom lobby definition (multiple lobbies supported).
/// </summary>
public sealed class YamlLobbyData
{
	public string Id { get; set; } = "custom_lobby";
	public string Name { get; set; } = "Custom Lobby";
	public float BorderRadius { get; set; } = 960f;
	public float VoidY { get; set; } = -190f;
	public float FloorRadius { get; set; } = 880f;
	public string FloorColor { get; set; } = "#162033";
	public List<YamlSpawnPoint> Spawns { get; set; } = new();
	public List<YamlVotePad> VotePads { get; set; } = new();
	public List<YamlBlock> Blocks { get; set; } = new();
	public List<YamlHologram> Holograms { get; set; } = new();
}

/// <summary>
/// Stores, loads, and serializes YAML maps (sidetron_config/maps/*.yml) and lobbies (sidetron_config/lobbies/*.yml).
/// </summary>
public static class MapYamlStorage
{
	public const string MapsFolder = "sidetron_config/maps";
	public const string LobbiesFolder = "sidetron_config/lobbies";

	private static readonly Dictionary<string, YamlMapData> _maps = new( StringComparer.OrdinalIgnoreCase );
	private static readonly Dictionary<string, YamlLobbyData> _lobbies = new( StringComparer.OrdinalIgnoreCase );

	public static IReadOnlyCollection<YamlMapData> AllMaps => _maps.Values;
	public static IReadOnlyCollection<YamlLobbyData> AllLobbies => _lobbies.Values;

	public static void EnsureFolders()
	{
		ModuleConfigStore.EnsureDirectories();
		if ( !FileSystem.Data.DirectoryExists( MapsFolder ) )
			FileSystem.Data.CreateDirectory( MapsFolder );
		if ( !FileSystem.Data.DirectoryExists( LobbiesFolder ) )
			FileSystem.Data.CreateDirectory( LobbiesFolder );
	}

	public static void ReloadAll()
	{
		EnsureFolders();
		_maps.Clear();
		_lobbies.Clear();

		foreach ( var file in FileSystem.Data.FindFile( MapsFolder, "*.yml" ) )
		{
			try
			{
				var raw = FileSystem.Data.ReadAllText( $"{MapsFolder}/{file}" );
				var parsed = DeserializeMap( raw );
				if ( parsed is not null && !string.IsNullOrWhiteSpace( parsed.Id ) )
					_maps[parsed.Id] = parsed;
			}
			catch ( Exception ex )
			{
				Log.Warning( $"[SidetronMaps] Failed to load map {file}: {ex.Message}" );
			}
		}

		foreach ( var file in FileSystem.Data.FindFile( LobbiesFolder, "*.yml" ) )
		{
			try
			{
				var raw = FileSystem.Data.ReadAllText( $"{LobbiesFolder}/{file}" );
				var parsed = DeserializeLobby( raw );
				if ( parsed is not null && !string.IsNullOrWhiteSpace( parsed.Id ) )
					_lobbies[parsed.Id] = parsed;
			}
			catch ( Exception ex )
			{
				Log.Warning( $"[SidetronMaps] Failed to load lobby {file}: {ex.Message}" );
			}
		}
	}

	public static string SanitizeId( string raw )
	{
		var clean = new string( (raw ?? "custom").Trim().ToLowerInvariant()
			.Select( c => char.IsLetterOrDigit( c ) || c == '_' || c == '-' ? c : '_' )
			.ToArray() );
		return string.IsNullOrEmpty( clean ) ? "custom" : clean;
	}

	public static YamlMapData GetMap( string id )
	{
		if ( string.IsNullOrWhiteSpace( id ) ) return null;
		var clean = id.StartsWith( "yaml:", StringComparison.OrdinalIgnoreCase ) ? id.Substring( 5 ) : id;
		return _maps.TryGetValue( clean.Trim(), out var m ) ? m : null;
	}

	public static YamlLobbyData GetLobby( string id )
	{
		if ( string.IsNullOrWhiteSpace( id ) ) return null;
		return _lobbies.TryGetValue( id.Trim(), out var l ) ? l : null;
	}

	public static List<YamlMapData> GetMapsForGame( MinigameId game )
	{
		var list = new List<YamlMapData>();
		foreach ( var m in _maps.Values )
		{
			if ( m.Games.Contains( game ) )
				list.Add( m );
		}
		return list;
	}

	public static void SaveMap( YamlMapData map )
	{
		if ( map is null ) return;
		EnsureFolders();
		map.Id = SanitizeId( map.Id );
		_maps[map.Id] = map;
		FileSystem.Data.WriteAllText( $"{MapsFolder}/{map.Id}.yml", SerializeMap( map ) );
	}

	public static bool DeleteMap( string id )
	{
		var clean = SanitizeId( id );
		var removed = _maps.Remove( clean );
		var path = $"{MapsFolder}/{clean}.yml";
		if ( FileSystem.Data.FileExists( path ) )
		{
			FileSystem.Data.DeleteFile( path );
			removed = true;
		}
		return removed;
	}

	public static void SaveLobby( YamlLobbyData lobby )
	{
		if ( lobby is null ) return;
		EnsureFolders();
		lobby.Id = SanitizeId( lobby.Id );
		_lobbies[lobby.Id] = lobby;
		FileSystem.Data.WriteAllText( $"{LobbiesFolder}/{lobby.Id}.yml", SerializeLobby( lobby ) );
	}

	public static string SerializeMap( YamlMapData m )
	{
		var sb = new StringBuilder();
		sb.AppendLine( $"# Sidetron Game Hub - Custom Map: {m.Name}" );
		sb.AppendLine( $"id: {m.Id}" );
		sb.AppendLine( $"name: {ModuleConfigStore.EscapeYaml( m.Name )}" );
		sb.AppendLine( $"border_radius: {F( m.BorderRadius )}" );
		sb.AppendLine( $"border_shape: {m.BorderShape}" );
		sb.AppendLine( $"border_height: {F( m.BorderHeight )}" );
		sb.AppendLine( $"void_y: {F( m.VoidY )}" );
		sb.AppendLine( $"floor_radius: {F( m.FloorRadius )}" );
		sb.AppendLine( $"floor_color: {ModuleConfigStore.EscapeYaml( m.FloorColor )}" );
		sb.AppendLine( "games:" );
		foreach ( var g in m.Games )
			sb.AppendLine( $"  - {ModuleConfigStore.GetGameKey( g )}" );
		sb.AppendLine( "spawns:" );
		foreach ( var sp in m.Spawns )
			sb.AppendLine( $"  - {F( sp.X )},{F( sp.Y )},{F( sp.Z )},{F( sp.Yaw )}" );
		sb.AppendLine( "zones:" );
		foreach ( var z in m.Zones )
			sb.AppendLine( $"  - {z.Type}|{F( z.X )}|{F( z.Y )}|{F( z.Z )}|{F( z.Radius )}|{z.Param}" );
		sb.AppendLine( "blocks:" );
		foreach ( var b in m.Blocks )
			sb.AppendLine( $"  - {F( b.X )}|{F( b.Y )}|{F( b.Z )}|{F( b.SizeX )}|{F( b.SizeY )}|{F( b.SizeZ )}|{F( b.Yaw )}|{b.ColorHex}|{b.Shape}" );
		sb.AppendLine( "holograms:" );
		foreach ( var h in m.Holograms )
			sb.AppendLine( $"  - {F( h.X )}|{F( h.Y )}|{F( h.Z )}|{F( h.Yaw )}|{h.AccentHex}|{h.Title.Replace( "|", "/" )}|{h.Subtitle.Replace( "|", "/" )}" );
		return sb.ToString();
	}

	public static YamlMapData DeserializeMap( string yaml )
	{
		var doc = ModuleConfigStore.ParseYaml( yaml );
		var m = new YamlMapData
		{
			Id = ModuleConfigStore.GetString( doc.Scalars, "id", "custom_arena" ),
			Name = ModuleConfigStore.GetString( doc.Scalars, "name", "Custom Arena" ),
			BorderRadius = ModuleConfigStore.GetFloat( doc.Scalars, "border_radius", 820f ),
			BorderShape = ModuleConfigStore.GetString( doc.Scalars, "border_shape", "circle" ),
			BorderHeight = ModuleConfigStore.GetFloat( doc.Scalars, "border_height", 140f ),
			VoidY = ModuleConfigStore.GetFloat( doc.Scalars, "void_y", -175f ),
			FloorRadius = ModuleConfigStore.GetFloat( doc.Scalars, "floor_radius", 740f ),
			FloorColor = ModuleConfigStore.GetString( doc.Scalars, "floor_color", "#1e293b" )
		};

		if ( doc.Lists.TryGetValue( "games", out var gList ) )
		{
			foreach ( var entry in gList )
			{
				var gid = ModuleConfigStore.ParseGameId( entry );
				if ( gid != MinigameId.None && !m.Games.Contains( gid ) )
					m.Games.Add( gid );
			}
		}

		if ( doc.Lists.TryGetValue( "spawns", out var sList ) )
		{
			foreach ( var entry in sList )
			{
				var p = entry.Split( ',' );
				if ( p.Length >= 3 )
				{
					m.Spawns.Add( new YamlSpawnPoint
					{
						X = Pf( p[0] ),
						Y = Pf( p[1] ),
						Z = Pf( p[2] ),
						Yaw = p.Length >= 4 ? Pf( p[3] ) : 0f
					} );
				}
			}
		}

		if ( doc.Lists.TryGetValue( "zones", out var zList ) )
		{
			foreach ( var entry in zList )
			{
				var p = entry.Split( '|' );
				if ( p.Length >= 5 )
				{
					m.Zones.Add( new YamlZone
					{
						Type = p[0].Trim().ToLowerInvariant(),
						X = Pf( p[1] ),
						Y = Pf( p[2] ),
						Z = Pf( p[3] ),
						Radius = Pf( p[4], 140f ),
						Param = p.Length >= 6 ? p[5] : string.Empty
					} );
				}
			}
		}

		if ( doc.Lists.TryGetValue( "blocks", out var bList ) )
		{
			foreach ( var entry in bList )
			{
				var p = entry.Split( '|' );
				if ( p.Length >= 6 )
				{
					m.Blocks.Add( new YamlBlock
					{
						X = Pf( p[0] ),
						Y = Pf( p[1] ),
						Z = Pf( p[2] ),
						SizeX = Pf( p[3], 160f ),
						SizeY = Pf( p[4], 160f ),
						SizeZ = Pf( p[5], 40f ),
						Yaw = p.Length >= 7 ? Pf( p[6] ) : 0f,
						ColorHex = p.Length >= 8 && !string.IsNullOrWhiteSpace( p[7] ) ? p[7] : "#334155",
						Shape = p.Length >= 9 && !string.IsNullOrWhiteSpace( p[8] ) ? p[8].Trim().ToLowerInvariant() : "box"
					} );
				}
			}
		}

		if ( doc.Lists.TryGetValue( "holograms", out var hList ) )
			ParseHolograms( hList, m.Holograms );

		return m;
	}

	public static string SerializeLobby( YamlLobbyData l )
	{
		var sb = new StringBuilder();
		sb.AppendLine( $"# Sidetron Game Hub - Custom Lobby: {l.Name}" );
		sb.AppendLine( $"id: {l.Id}" );
		sb.AppendLine( $"name: {ModuleConfigStore.EscapeYaml( l.Name )}" );
		sb.AppendLine( $"border_radius: {F( l.BorderRadius )}" );
		sb.AppendLine( $"void_y: {F( l.VoidY )}" );
		sb.AppendLine( $"floor_radius: {F( l.FloorRadius )}" );
		sb.AppendLine( $"floor_color: {ModuleConfigStore.EscapeYaml( l.FloorColor )}" );
		sb.AppendLine( "spawns:" );
		foreach ( var sp in l.Spawns )
			sb.AppendLine( $"  - {F( sp.X )},{F( sp.Y )},{F( sp.Z )},{F( sp.Yaw )}" );
		sb.AppendLine( "votepads:" );
		foreach ( var vp in l.VotePads )
			sb.AppendLine( $"  - {vp.SlotIndex}|{F( vp.X )}|{F( vp.Y )}|{F( vp.Z )}|{(vp.IsWardrobe ? "1" : "0")}" );
		sb.AppendLine( "blocks:" );
		foreach ( var b in l.Blocks )
			sb.AppendLine( $"  - {F( b.X )}|{F( b.Y )}|{F( b.Z )}|{F( b.SizeX )}|{F( b.SizeY )}|{F( b.SizeZ )}|{F( b.Yaw )}|{b.ColorHex}|{b.Shape}" );
		sb.AppendLine( "holograms:" );
		foreach ( var h in l.Holograms )
			sb.AppendLine( $"  - {F( h.X )}|{F( h.Y )}|{F( h.Z )}|{F( h.Yaw )}|{h.AccentHex}|{h.Title.Replace( "|", "/" )}|{h.Subtitle.Replace( "|", "/" )}" );
		return sb.ToString();
	}

	public static YamlLobbyData DeserializeLobby( string yaml )
	{
		var doc = ModuleConfigStore.ParseYaml( yaml );
		var l = new YamlLobbyData
		{
			Id = ModuleConfigStore.GetString( doc.Scalars, "id", "custom_lobby" ),
			Name = ModuleConfigStore.GetString( doc.Scalars, "name", "Custom Lobby" ),
			BorderRadius = ModuleConfigStore.GetFloat( doc.Scalars, "border_radius", 960f ),
			VoidY = ModuleConfigStore.GetFloat( doc.Scalars, "void_y", -190f ),
			FloorRadius = ModuleConfigStore.GetFloat( doc.Scalars, "floor_radius", 880f ),
			FloorColor = ModuleConfigStore.GetString( doc.Scalars, "floor_color", "#162033" )
		};

		if ( doc.Lists.TryGetValue( "spawns", out var sList ) )
		{
			foreach ( var entry in sList )
			{
				var p = entry.Split( ',' );
				if ( p.Length >= 3 )
				{
					l.Spawns.Add( new YamlSpawnPoint
					{
						X = Pf( p[0] ),
						Y = Pf( p[1] ),
						Z = Pf( p[2] ),
						Yaw = p.Length >= 4 ? Pf( p[3] ) : 0f
					} );
				}
			}
		}

		if ( doc.Lists.TryGetValue( "votepads", out var vList ) )
		{
			foreach ( var entry in vList )
			{
				var p = entry.Split( '|' );
				if ( p.Length >= 4 )
				{
					l.VotePads.Add( new YamlVotePad
					{
						SlotIndex = int.TryParse( p[0], out var idx ) ? idx : 0,
						X = Pf( p[1] ),
						Y = Pf( p[2] ),
						Z = Pf( p[3] ),
						IsWardrobe = p.Length >= 5 && p[4] == "1"
					} );
				}
			}
		}

		if ( doc.Lists.TryGetValue( "blocks", out var bList ) )
		{
			foreach ( var entry in bList )
			{
				var p = entry.Split( '|' );
				if ( p.Length >= 6 )
				{
					l.Blocks.Add( new YamlBlock
					{
						X = Pf( p[0] ),
						Y = Pf( p[1] ),
						Z = Pf( p[2] ),
						SizeX = Pf( p[3], 160f ),
						SizeY = Pf( p[4], 160f ),
						SizeZ = Pf( p[5], 40f ),
						Yaw = p.Length >= 7 ? Pf( p[6] ) : 0f,
						ColorHex = p.Length >= 8 && !string.IsNullOrWhiteSpace( p[7] ) ? p[7] : "#334155",
						Shape = p.Length >= 9 && !string.IsNullOrWhiteSpace( p[8] ) ? p[8].Trim().ToLowerInvariant() : "box"
					} );
				}
			}
		}

		if ( doc.Lists.TryGetValue( "holograms", out var lhList ) )
			ParseHolograms( lhList, l.Holograms );

		return l;
	}

	private static void ParseHolograms( List<string> rawList, List<YamlHologram> target )
	{
		foreach ( var entry in rawList )
		{
			var p = entry.Split( '|' );
			if ( p.Length >= 6 )
			{
				target.Add( new YamlHologram
				{
					X = Pf( p[0] ),
					Y = Pf( p[1] ),
					Z = Pf( p[2] ),
					Yaw = Pf( p[3] ),
					AccentHex = string.IsNullOrWhiteSpace( p[4] ) ? "#38bdf8" : p[4],
					Title = p[5],
					Subtitle = p.Length >= 7 ? p[6] : string.Empty
				} );
			}
		}
	}

	private static string F( float v ) => MathF.Round( v, 2 ).ToString( CultureInfo.InvariantCulture );

	private static float Pf( string s, float fallback = 0f )
		=> float.TryParse( s?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var f ) ? f : fallback;
}
