using System.Globalization;
using System.Text;

namespace SidetronGameHub;

/// <summary>
/// In-game & console Admin Command System for managing modular games (/game),
/// live-building custom maps (/map), and switching/building multiple lobbies (/lobby).
/// </summary>
public static class AdminCommandSystem
{
	private static YamlMapData _editingMap;
	private static YamlLobbyData _editingLobby;
	private static readonly Stack<string> _undoHistory = new(); // "map:spawn" | "map:zone" | "map:block" | "lobby:..."

	public static bool IsAdmin( Connection caller )
	{
		if ( caller is null ) return true; // Dedicated server console
		if ( caller.IsHost ) return true;
		var steamId = caller.SteamId.ToString();
		return !string.IsNullOrEmpty( steamId ) && ModuleConfigStore.AdminSteamIds.Contains( steamId );
	}

	public static string Execute( GameHubManager gm, Connection caller, HubPlayer actor, string raw )
	{
		if ( !IsAdmin( caller ) )
			return "Keine Admin-Berechtigung. Nutze 'hub_admin_add <SteamID64>' in der Server-Konsole.";

		if ( string.IsNullOrWhiteSpace( raw ) )
			return GetHelpText();

		var trimmed = raw.Trim();
		if ( trimmed.StartsWith( '/' ) )
			trimmed = trimmed.Substring( 1 );

		var parts = SplitArgs( trimmed );
		if ( parts.Count == 0 )
			return GetHelpText();

		var root = parts[0].ToLowerInvariant();
		return root switch
		{
			"help" or "?" => GetHelpText(),
			"game" or "module" => HandleGameCommand( gm, parts ),
			"map" => HandleMapCommand( gm, actor, parts ),
			"lobby" => HandleLobbyCommand( gm, actor, parts ),
			"admin" => HandleAdminCommand( parts ),
			_ => $"Unbekannter Befehl '{root}'. Tippe /help für alle Befehle."
		};
	}

	private static string HandleGameCommand( GameHubManager gm, List<string> args )
	{
		if ( args.Count < 2 )
			return "Nutzung: /game <list|info|maps|enable|disable|start|set|addmap|removemap|reload>";

		// Allow shorthand: /game <game_key> <action> ... -> normalize to /game <action> <game_key> ...
		var sub = args[1].ToLowerInvariant();
		if ( sub is not ("list" or "info" or "maps" or "enable" or "disable" or "start" or "play" or "set" or "addmap" or "removemap" or "reload") )
		{
			var maybeGid = ModuleConfigStore.ParseGameId( sub );
			if ( maybeGid != MinigameId.None && args.Count >= 3 )
			{
				var reordered = new List<string> { args[0], args[2], args[1] };
				reordered.AddRange( args.Skip( 3 ) );
				args = reordered;
				sub = args[1].ToLowerInvariant();
			}
		}

		switch ( sub )
		{
			case "list":
			{
				ModuleRegistry.EnsureInitialized();
				var sb = new StringBuilder();
				sb.AppendLine( "=== Sidetron Game Module ===" );
				foreach ( var mod in ModuleRegistry.All.Values.OrderBy( m => (int)m.Id ) )
				{
					var state = mod.Config.Enabled ? "ON " : "OFF";
					sb.AppendLine( $"[{(int)mod.Id:00}] [{state}] {mod.Config.GameKey} ({mod.Config.DisplayName}) - {mod.Config.Maps.Count} Maps" );
				}
				return sb.ToString().TrimEnd();
			}
			case "info":
			{
				if ( args.Count < 3 )
					return "Nutzung: /game info <game_key|id> (z.B. crown_chase)";
				var gid = ModuleConfigStore.ParseGameId( args[2] );
				if ( gid == MinigameId.None )
					return $"Unbekanntes Spiel '{args[2]}'. Nutze /game list.";
				var cfg = ModuleRegistry.GetConfig( gid );
				if ( cfg is null )
					return $"Keine Config für '{args[2]}' gefunden.";
				var sb = new StringBuilder();
				sb.AppendLine( $"=== Modul: {cfg.DisplayName} ({cfg.GameKey}, ID {(int)cfg.Id}) ===" );
				sb.AppendLine( $"Aktiv: {(cfg.Enabled ? "JA" : "NEIN")} | Dauer: {cfg.RoundDuration}s | Punkte-Faktor: {cfg.PointsMultiplier}x" );
				sb.AppendLine( $"Regel: {cfg.RuleLine}" );
				sb.AppendLine( $"Maps ({cfg.Maps.Count}): {string.Join( ", ", cfg.Maps )}" );
				if ( cfg.Settings.Count > 0 )
					sb.AppendLine( $"Settings: {string.Join( ", ", cfg.Settings.Select( kv => $"{kv.Key}={kv.Value}" ) )}" );
				sb.AppendLine( $"Config-Pfad: sidetron_config/modules/{cfg.GameKey}/config.yml" );
				return sb.ToString().TrimEnd();
			}
			case "maps":
			{
				if ( args.Count < 3 )
					return "Nutzung: /game maps <game_key|id>";
				var gid = ModuleConfigStore.ParseGameId( args[2] );
				if ( gid == MinigameId.None )
					return $"Unbekanntes Spiel '{args[2]}'.";
				var maps = ModuleRegistry.GetMapsForGame( gid );
				var sb = new StringBuilder();
				sb.AppendLine( $"=== Maps für {ModuleConfigStore.GetGameKey( gid )} ({maps.Count}) ===" );
				foreach ( var m in maps )
					sb.AppendLine( $"- {m.DisplayTitle} ({(string.IsNullOrEmpty( m.CustomSpec ) ? $"builtin:{m.Map}" : m.CustomSpec)})" );
				return sb.ToString().TrimEnd();
			}
			case "start":
			case "play":
			{
				if ( args.Count < 3 )
					return "Nutzung: /game start <game_key|id> [map_id]";
				var gid = ModuleConfigStore.ParseGameId( args[2] );
				if ( gid == MinigameId.None )
					return $"Unbekanntes Spiel '{args[2]}'.";
				if ( !gm.IsValid() )
					return "GameHubManager nicht bereit.";
				if ( args.Count >= 4 )
				{
					var yMap = MapYamlStorage.GetMap( args[3] );
					if ( yMap is not null )
					{
						gm.ForceYamlMapPreview( yMap, gid, editMode: false );
						return $"Starte '{ModuleConfigStore.GetGameKey( gid )}' auf YAML-Map '{yMap.Id}'!";
					}
				}
				gm.RequestForceGame( (int)gid );
				return $"Starte Spiel '{ModuleConfigStore.GetGameKey( gid )}' (#{(int)gid})!";
			}
			case "set":
			{
				if ( args.Count < 5 )
					return "Nutzung: /game set <game_key|id> <duration|points|name|rule|setting> <wert>";
				var gid = ModuleConfigStore.ParseGameId( args[2] );
				if ( gid == MinigameId.None )
					return $"Unbekanntes Spiel '{args[2]}'.";
				var cfg = ModuleRegistry.GetConfig( gid );
				if ( cfg is null )
					return "Modul-Config nicht gefunden.";
				var prop = args[3].Trim().ToLowerInvariant();
				var val = string.Join( " ", args.Skip( 4 ) );
				if ( prop == "duration" && float.TryParse( val, NumberStyles.Float, CultureInfo.InvariantCulture, out var dur ) )
					cfg.RoundDuration = Math.Clamp( dur, 10f, 300f );
				else if ( prop == "points" && float.TryParse( val, NumberStyles.Float, CultureInfo.InvariantCulture, out var pts ) )
					cfg.PointsMultiplier = Math.Clamp( pts, 0.1f, 10f );
				else if ( prop == "name" )
					cfg.DisplayName = val;
				else if ( prop == "rule" )
					cfg.RuleLine = val;
				else
					cfg.Settings[prop] = val;
				ModuleConfigStore.SaveModuleConfig( cfg );
				return $"'{cfg.GameKey}' aktualisiert: {prop} = {val} (config.yml gespeichert).";
			}
			case "enable":
			case "disable":
			{
				if ( args.Count < 3 )
					return $"Nutzung: /game {sub} <game_key|id> (z.B. crown_chase)";
				var gid = ModuleConfigStore.ParseGameId( args[2] );
				if ( gid == MinigameId.None )
					return $"Unbekanntes Spiel '{args[2]}'. Nutze /game list.";
				var on = sub == "enable";
				ModuleRegistry.SetEnabled( gid, on );
				if ( gm.IsValid() && gm.Phase == HubPhase.Voting )
					gm.RefreshVotingOptions();
				return $"Spiel '{ModuleConfigStore.GetGameKey( gid )}' ist jetzt {(on ? "AKTIVIERT" : "DEAKTIVIERT")} (config.yml gespeichert).";
			}
			case "addmap":
			case "removemap":
			{
				if ( args.Count < 4 )
					return $"Nutzung: /game {sub} <game_key|id> <map_id>";
				var gid = ModuleConfigStore.ParseGameId( args[2] );
				if ( gid == MinigameId.None )
					return $"Unbekanntes Spiel '{args[2]}'.";
				var mapSpec = args[3].Trim();
				if ( !mapSpec.StartsWith( "builtin:", StringComparison.OrdinalIgnoreCase ) && !mapSpec.StartsWith( "yaml:", StringComparison.OrdinalIgnoreCase ) )
				{
					if ( Enum.TryParse<MapId>( mapSpec, true, out var bm ) )
						mapSpec = $"builtin:{bm}";
					else
						mapSpec = $"yaml:{MapYamlStorage.SanitizeId( mapSpec )}";
				}
				var ok = sub == "addmap" ? ModuleRegistry.AddMap( gid, mapSpec ) : ModuleRegistry.RemoveMap( gid, mapSpec );
				return ok
					? $"Map '{mapSpec}' bei '{ModuleConfigStore.GetGameKey( gid )}' {(sub == "addmap" ? "hinzugefügt" : "entfernt")}."
					: $"Konnte Map '{mapSpec}' nicht ändern.";
			}
			case "reload":
			{
				ModuleRegistry.ReloadAll();
				if ( gm.IsValid() )
					gm.ApplyActiveLobbyFromConfig();
				return $"Alle Module, config.yml, Maps ({MapYamlStorage.AllMaps.Count}) und Lobbies ({MapYamlStorage.AllLobbies.Count}) neu geladen!";
			}
			default:
				return "Nutzung: /game <list|info|maps|enable|disable|start|set|addmap|removemap|reload>";
		}
	}

	private static string HandleMapCommand( GameHubManager gm, HubPlayer actor, List<string> args )
	{
		if ( args.Count < 2 )
			return "Nutzung: /map <create|edit|load|addspawn|setborder|setfloor|setvoid|addzone|addblock|undo|bind|save|done|list|delete>";

		var sub = args[1].ToLowerInvariant();
		switch ( sub )
		{
			case "list":
			{
				var sb = new StringBuilder();
				sb.AppendLine( "=== YAML Custom Maps ===" );
				if ( MapYamlStorage.AllMaps.Count == 0 )
					sb.AppendLine( "(Noch keine YAML-Maps erstellt — nutze: /map create meine_map)" );
				foreach ( var m in MapYamlStorage.AllMaps.OrderBy( x => x.Id ) )
				{
					var gamesStr = m.Games.Count > 0 ? string.Join( ", ", m.Games.Select( ModuleConfigStore.GetGameKey ) ) : "alle";
					sb.AppendLine( $"- {m.Id} ('{m.Name}') | Spawns:{m.Spawns.Count} Zones:{m.Zones.Count} Blocks:{m.Blocks.Count} | Spiele: {gamesStr}" );
				}
				return sb.ToString().TrimEnd();
			}
			case "create":
			{
				if ( args.Count < 3 )
					return "Nutzung: /map create <id> [Anzeigename]";
				var id = MapYamlStorage.SanitizeId( args[2] );
				var name = args.Count >= 4 ? string.Join( " ", args.Skip( 3 ) ) : id;
				_editingLobby = null;
				_editingMap = new YamlMapData { Id = id, Name = name };
				_undoHistory.Clear();
				MapYamlStorage.SaveMap( _editingMap );
				PreviewEditingMap( gm );
				return $"Neue Map '{id}' erstellt & Edit-Modus aktiv! Nutze /map addspawn, /map setborder, /map addzone, /map addblock, /map bind, /map save.";
			}
			case "edit":
			{
				if ( args.Count < 3 )
					return "Nutzung: /map edit <id>";
				var loaded = MapYamlStorage.GetMap( args[2] );
				if ( loaded is null )
					return $"Map '{args[2]}' nicht gefunden. Nutze /map list oder /map create {args[2]}.";
				_editingLobby = null;
				_editingMap = loaded;
				_undoHistory.Clear();
				PreviewEditingMap( gm );
				return $"Edit-Modus für Map '{_editingMap.Id}' aktiv!";
			}
			case "load":
			case "preview":
			{
				if ( args.Count < 3 )
					return "Nutzung: /map load <id> [game_key]";
				var loaded = MapYamlStorage.GetMap( args[2] );
				if ( loaded is null )
					return $"YAML-Map '{args[2]}' nicht gefunden.";
				var game = args.Count >= 4 ? ModuleConfigStore.ParseGameId( args[3] ) : (loaded.Games.FirstOrDefault());
				if ( game == MinigameId.None ) game = MinigameId.BombTag;
				gm?.ForceYamlMapPreview( loaded, game, editMode: false );
				return $"Map '{loaded.Id}' mit Spiel '{ModuleConfigStore.GetGameKey( game )}' geladen!";
			}
			case "addspawn":
			{
				if ( _editingMap is null )
					return "Kein Map-Edit-Modus aktiv. Nutze zuerst /map create <id> oder /map edit <id>.";
				var pos = actor.IsValid() ? actor.WorldPosition : new Vector3( 0, 0, 24 );
				var yaw = actor.IsValid() ? actor.EyeAngles.yaw : 0f;
				_editingMap.Spawns.Add( new YamlSpawnPoint { X = pos.x, Y = pos.y, Z = pos.z + 8f, Yaw = yaw } );
				_undoHistory.Push( "map:spawn" );
				MapYamlStorage.SaveMap( _editingMap );
				PreviewEditingMap( gm );
				return $"Spawn #{_editingMap.Spawns.Count} gesetzt bei ({pos.x:0}, {pos.y:0}, {pos.z:0}).";
			}
			case "setborder":
			{
				if ( _editingMap is null ) return "Kein Map-Edit-Modus aktiv.";
				if ( args.Count < 3 || !float.TryParse( args[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var rad ) )
					return "Nutzung: /map setborder <radius> [circle|box]";
				_editingMap.BorderRadius = Math.Clamp( rad, 150f, 3500f );
				if ( args.Count >= 4 && (args[3].Equals( "box", StringComparison.OrdinalIgnoreCase ) || args[3].Equals( "circle", StringComparison.OrdinalIgnoreCase )) )
					_editingMap.BorderShape = args[3].ToLowerInvariant();
				MapYamlStorage.SaveMap( _editingMap );
				PreviewEditingMap( gm );
				return $"Border auf {_editingMap.BorderShape} Radius {_editingMap.BorderRadius:0} gesetzt.";
			}
			case "setfloor":
			{
				if ( _editingMap is null ) return "Kein Map-Edit-Modus aktiv.";
				if ( args.Count < 3 || !float.TryParse( args[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var rad ) )
					return "Nutzung: /map setfloor <radius> [#hexcolor]";
				_editingMap.FloorRadius = Math.Clamp( rad, 0f, 3500f );
				if ( args.Count >= 4 ) _editingMap.FloorColor = args[3];
				MapYamlStorage.SaveMap( _editingMap );
				PreviewEditingMap( gm );
				return $"Boden auf Radius {_editingMap.FloorRadius:0} ({_editingMap.FloorColor}) gesetzt.";
			}
			case "setvoid":
			{
				if ( _editingMap is null ) return "Kein Map-Edit-Modus aktiv.";
				if ( args.Count < 3 || !float.TryParse( args[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var y ) )
					return "Nutzung: /map setvoid <hoehe_z> (z.B. -180)";
				_editingMap.VoidY = y;
				MapYamlStorage.SaveMap( _editingMap );
				PreviewEditingMap( gm );
				return $"Void-Tod-Höhe auf Z={y:0} gesetzt.";
			}
			case "addzone":
			{
				if ( _editingMap is null ) return "Kein Map-Edit-Modus aktiv.";
				if ( args.Count < 3 )
					return "Nutzung: /map addzone <hill|coin|diamond|jumppad|target|cover|bumper|weapon> [radius] [param]";
				var zType = args[2].Trim().ToLowerInvariant();
				var rad = args.Count >= 4 && float.TryParse( args[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var r ) ? r : 140f;
				var param = args.Count >= 5 ? args[4] : string.Empty;
				var pos = actor.IsValid() ? actor.WorldPosition : Vector3.Zero;
				_editingMap.Zones.Add( new YamlZone { Type = zType, X = pos.x, Y = pos.y, Z = pos.z, Radius = rad, Param = param } );
				_undoHistory.Push( "map:zone" );
				MapYamlStorage.SaveMap( _editingMap );
				PreviewEditingMap( gm );
				return $"Zone '{zType}' (Radius {rad:0}) platziert!";
			}
			case "addblock":
			{
				if ( _editingMap is null ) return "Kein Map-Edit-Modus aktiv.";
				var sx = args.Count >= 3 && float.TryParse( args[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var x ) ? x : 180f;
				var sy = args.Count >= 4 && float.TryParse( args[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var y ) ? y : 180f;
				var sz = args.Count >= 5 && float.TryParse( args[4], NumberStyles.Float, CultureInfo.InvariantCulture, out var z ) ? z : 40f;
				var hex = args.Count >= 6 ? args[5] : "#38bdf8";
				var pos = actor.IsValid()
					? actor.WorldPosition + Rotation.FromYaw( actor.EyeAngles.yaw ).Forward * (MathF.Max( sx, 100f ) * 0.65f) + Vector3.Up * (sz * 0.5f)
					: new Vector3( 0, 0, sz * 0.5f );
				var yaw = actor.IsValid() ? actor.EyeAngles.yaw : 0f;
				_editingMap.Blocks.Add( new YamlBlock
				{
					X = pos.x, Y = pos.y, Z = pos.z,
					SizeX = sx, SizeY = sy, SizeZ = sz,
					Yaw = yaw, ColorHex = hex
				} );
				_undoHistory.Push( "map:block" );
				MapYamlStorage.SaveMap( _editingMap );
				PreviewEditingMap( gm );
				return $"Block ({sx:0}x{sy:0}x{sz:0}) vor dir platziert!";
			}
			case "addholo":
			{
				if ( _editingMap is null ) return "Kein Map-Edit-Modus aktiv.";
				if ( args.Count < 3 )
					return "Nutzung: /map addholo [#hex] <Titel> (optional mit |Untertitel)";
				var holo = ParseHologramArgs( actor, args, 2 );
				_editingMap.Holograms.Add( holo );
				_undoHistory.Push( "map:holo" );
				MapYamlStorage.SaveMap( _editingMap );
				PreviewEditingMap( gm );
				return $"Hologramm '{holo.Title}' platziert!";
			}
			case "delholo":
			{
				if ( _editingMap is null || _editingMap.Holograms.Count == 0 )
					return "Kein Hologramm zum Entfernen.";
				_editingMap.Holograms.RemoveAt( _editingMap.Holograms.Count - 1 );
				MapYamlStorage.SaveMap( _editingMap );
				PreviewEditingMap( gm );
				return "Letztes Hologramm entfernt.";
			}
			case "clearspawns":
			{
				if ( _editingMap is null ) return "Kein Map-Edit-Modus aktiv.";
				_editingMap.Spawns.Clear();
				MapYamlStorage.SaveMap( _editingMap );
				PreviewEditingMap( gm );
				return "Alle Spawnpunkte dieser Map gelöscht.";
			}
			case "undo":
			{
				if ( _editingMap is null || _undoHistory.Count == 0 )
					return "Nichts zum Rückgängigmachen.";
				var last = _undoHistory.Pop();
				if ( last == "map:spawn" && _editingMap.Spawns.Count > 0 ) _editingMap.Spawns.RemoveAt( _editingMap.Spawns.Count - 1 );
				else if ( last == "map:zone" && _editingMap.Zones.Count > 0 ) _editingMap.Zones.RemoveAt( _editingMap.Zones.Count - 1 );
				else if ( last == "map:block" && _editingMap.Blocks.Count > 0 ) _editingMap.Blocks.RemoveAt( _editingMap.Blocks.Count - 1 );
				else if ( last == "map:holo" && _editingMap.Holograms.Count > 0 ) _editingMap.Holograms.RemoveAt( _editingMap.Holograms.Count - 1 );
				MapYamlStorage.SaveMap( _editingMap );
				PreviewEditingMap( gm );
				return $"Letztes Element ({last}) entfernt.";
			}
			case "bind":
			{
				if ( _editingMap is null ) return "Kein Map-Edit-Modus aktiv.";
				if ( args.Count < 3 ) return "Nutzung: /map bind <game_key|id> (z.B. crown_chase)";
				var gid = ModuleConfigStore.ParseGameId( args[2] );
				if ( gid == MinigameId.None ) return $"Unbekanntes Spiel '{args[2]}'.";
				if ( !_editingMap.Games.Contains( gid ) )
					_editingMap.Games.Add( gid );
				MapYamlStorage.SaveMap( _editingMap );
				ModuleRegistry.AddMap( gid, $"yaml:{_editingMap.Id}" );
				return $"Map '{_editingMap.Id}' für '{ModuleConfigStore.GetGameKey( gid )}' freigeschaltet & in config.yml eingetragen!";
			}
			case "save":
			{
				if ( _editingMap is null ) return "Kein Map-Edit-Modus aktiv.";
				MapYamlStorage.SaveMap( _editingMap );
				return $"Map '{_editingMap.Id}' gespeichert (sidetron_config/maps/{_editingMap.Id}.yml).";
			}
			case "done":
			{
				if ( _editingMap is not null )
					MapYamlStorage.SaveMap( _editingMap );
				var savedId = _editingMap?.Id ?? string.Empty;
				_editingMap = null;
				gm?.ExitEditMode();
				return $"Edit-Modus beendet & Map '{savedId}' gespeichert. Zurück in der Lobby!";
			}
			case "delete":
			{
				if ( args.Count < 3 ) return "Nutzung: /map delete <id>";
				var ok = MapYamlStorage.DeleteMap( args[2] );
				return ok ? $"Map '{args[2]}' gelöscht." : $"Map '{args[2]}' nicht gefunden.";
			}
			default:
				return "Unbekannter /map Unterbefehl. Nutze /help.";
		}
	}

	private static string HandleLobbyCommand( GameHubManager gm, HubPlayer actor, List<string> args )
	{
		if ( args.Count < 2 )
			return "Nutzung: /lobby <list|create|edit|addspawn|addpad|addblock|setborder|setfloor|setvoid|save|done|switch>";

		var sub = args[1].ToLowerInvariant();
		switch ( sub )
		{
			case "list":
			{
				var sb = new StringBuilder();
				sb.AppendLine( $"=== Lobbies (Aktiv: {ModuleConfigStore.Engine.ActiveLobbyId}) ===" );
				sb.AppendLine( "- default (Standard Sidetron Hub Plaza)" );
				foreach ( var l in MapYamlStorage.AllLobbies.OrderBy( x => x.Id ) )
					sb.AppendLine( $"- {l.Id} ('{l.Name}') | Spawns:{l.Spawns.Count} Pads:{l.VotePads.Count} Blocks:{l.Blocks.Count}" );
				return sb.ToString().TrimEnd();
			}
			case "create":
			{
				if ( args.Count < 3 ) return "Nutzung: /lobby create <id> [Name]";
				var id = MapYamlStorage.SanitizeId( args[2] );
				var name = args.Count >= 4 ? string.Join( " ", args.Skip( 3 ) ) : id;
				_editingMap = null;
				_editingLobby = new YamlLobbyData { Id = id, Name = name };
				MapYamlStorage.SaveLobby( _editingLobby );
				ModuleConfigStore.Engine.ActiveLobbyId = id;
				ModuleConfigStore.SaveEngine();
				gm?.ApplyActiveLobbyFromConfig();
				return $"Neue Lobby '{id}' erstellt & aktiviert!";
			}
			case "edit":
			{
				if ( args.Count < 3 ) return "Nutzung: /lobby edit <id>";
				var loaded = MapYamlStorage.GetLobby( args[2] );
				if ( loaded is null ) return $"Lobby '{args[2]}' nicht gefunden.";
				_editingMap = null;
				_editingLobby = loaded;
				ModuleConfigStore.Engine.ActiveLobbyId = loaded.Id;
				ModuleConfigStore.SaveEngine();
				gm?.ApplyActiveLobbyFromConfig();
				return $"Lobby '{loaded.Id}' im Edit-Modus geladen!";
			}
			case "addspawn":
			{
				if ( _editingLobby is null ) return "Kein Lobby-Edit-Modus aktiv (/lobby create oder /lobby edit).";
				var pos = actor.IsValid() ? actor.WorldPosition : new Vector3( 0, 0, 20 );
				var yaw = actor.IsValid() ? actor.EyeAngles.yaw : 0f;
				_editingLobby.Spawns.Add( new YamlSpawnPoint { X = pos.x, Y = pos.y, Z = pos.z + 8f, Yaw = yaw } );
				MapYamlStorage.SaveLobby( _editingLobby );
				gm?.ApplyActiveLobbyFromConfig();
				return $"Lobby-Spawn #{_editingLobby.Spawns.Count} gesetzt!";
			}
			case "addpad":
			{
				if ( _editingLobby is null ) return "Kein Lobby-Edit-Modus aktiv.";
				if ( args.Count < 3 ) return "Nutzung: /lobby addpad <0|1|2|3|wardrobe>";
				var isWardrobe = args[2].Equals( "wardrobe", StringComparison.OrdinalIgnoreCase );
				var slot = isWardrobe ? 0 : (int.TryParse( args[2], out var s ) ? Math.Clamp( s, 0, 3 ) : 0);
				var pos = actor.IsValid() ? actor.WorldPosition : Vector3.Zero;
				_editingLobby.VotePads.Add( new YamlVotePad { SlotIndex = slot, X = pos.x, Y = pos.y, Z = pos.z + 4f, IsWardrobe = isWardrobe } );
				MapYamlStorage.SaveLobby( _editingLobby );
				gm?.ApplyActiveLobbyFromConfig();
				return isWardrobe ? "Garderoben-Podest platziert!" : $"Voting-Pad #{slot + 1} platziert!";
			}
			case "addblock":
			{
				if ( _editingLobby is null ) return "Kein Lobby-Edit-Modus aktiv.";
				var sx = args.Count >= 3 && float.TryParse( args[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var x ) ? x : 180f;
				var sy = args.Count >= 4 && float.TryParse( args[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var y ) ? y : 180f;
				var sz = args.Count >= 5 && float.TryParse( args[4], NumberStyles.Float, CultureInfo.InvariantCulture, out var z ) ? z : 40f;
				var hex = args.Count >= 6 ? args[5] : "#38bdf8";
				var pos = actor.IsValid()
					? actor.WorldPosition + Rotation.FromYaw( actor.EyeAngles.yaw ).Forward * (MathF.Max( sx, 100f ) * 0.65f) + Vector3.Up * (sz * 0.5f)
					: new Vector3( 0, 0, sz * 0.5f );
				var yaw = actor.IsValid() ? actor.EyeAngles.yaw : 0f;
				_editingLobby.Blocks.Add( new YamlBlock { X = pos.x, Y = pos.y, Z = pos.z, SizeX = sx, SizeY = sy, SizeZ = sz, Yaw = yaw, ColorHex = hex } );
				MapYamlStorage.SaveLobby( _editingLobby );
				gm?.ApplyActiveLobbyFromConfig();
				return $"Lobby-Block ({sx:0}x{sy:0}x{sz:0}) platziert!";
			}
			case "setborder":
			{
				if ( _editingLobby is null ) return "Kein Lobby-Edit-Modus aktiv.";
				if ( args.Count < 3 || !float.TryParse( args[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var rad ) )
					return "Nutzung: /lobby setborder <radius>";
				_editingLobby.BorderRadius = Math.Clamp( rad, 200f, 3500f );
				MapYamlStorage.SaveLobby( _editingLobby );
				gm?.ApplyActiveLobbyFromConfig();
				return $"Lobby-Border auf Radius {_editingLobby.BorderRadius:0} gesetzt.";
			}
			case "setfloor":
			{
				if ( _editingLobby is null ) return "Kein Lobby-Edit-Modus aktiv.";
				if ( args.Count < 3 || !float.TryParse( args[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var rad ) )
					return "Nutzung: /lobby setfloor <radius> [#hexcolor]";
				_editingLobby.FloorRadius = Math.Clamp( rad, 0f, 3500f );
				if ( args.Count >= 4 ) _editingLobby.FloorColor = args[3];
				MapYamlStorage.SaveLobby( _editingLobby );
				gm?.ApplyActiveLobbyFromConfig();
				return $"Lobby-Boden auf Radius {_editingLobby.FloorRadius:0} gesetzt.";
			}
			case "setvoid":
			{
				if ( _editingLobby is null ) return "Kein Lobby-Edit-Modus aktiv.";
				if ( args.Count < 3 || !float.TryParse( args[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var y ) )
					return "Nutzung: /lobby setvoid <hoehe_z>";
				_editingLobby.VoidY = y;
				MapYamlStorage.SaveLobby( _editingLobby );
				gm?.ApplyActiveLobbyFromConfig();
				return $"Lobby Void-Höhe auf Z={y:0} gesetzt.";
			}
			case "addholo":
			{
				if ( _editingLobby is null ) return "Kein Lobby-Edit-Modus aktiv.";
				if ( args.Count < 3 )
					return "Nutzung: /lobby addholo [#hex] <Titel> (optional mit |Untertitel)";
				var holo = ParseHologramArgs( actor, args, 2 );
				_editingLobby.Holograms.Add( holo );
				MapYamlStorage.SaveLobby( _editingLobby );
				gm?.ApplyActiveLobbyFromConfig();
				return $"Lobby-Hologramm '{holo.Title}' platziert!";
			}
			case "delholo":
			{
				if ( _editingLobby is null || _editingLobby.Holograms.Count == 0 )
					return "Kein Lobby-Hologramm zum Entfernen.";
				_editingLobby.Holograms.RemoveAt( _editingLobby.Holograms.Count - 1 );
				MapYamlStorage.SaveLobby( _editingLobby );
				gm?.ApplyActiveLobbyFromConfig();
				return "Letztes Lobby-Hologramm entfernt.";
			}
			case "clearspawns":
			{
				if ( _editingLobby is null ) return "Kein Lobby-Edit-Modus aktiv.";
				_editingLobby.Spawns.Clear();
				MapYamlStorage.SaveLobby( _editingLobby );
				gm?.ApplyActiveLobbyFromConfig();
				return "Alle Lobby-Spawnpunkte gelöscht.";
			}
			case "save":
			case "done":
			{
				if ( _editingLobby is null ) return "Kein Lobby-Edit-Modus aktiv.";
				MapYamlStorage.SaveLobby( _editingLobby );
				var id = _editingLobby.Id;
				if ( sub == "done" ) _editingLobby = null;
				return $"Lobby '{id}' gespeichert (sidetron_config/lobbies/{id}.yml)!";
			}
			case "switch":
			{
				if ( args.Count < 3 ) return "Nutzung: /lobby switch <id|default>";
				var id = args[2].Trim();
				if ( !id.Equals( "default", StringComparison.OrdinalIgnoreCase ) && MapYamlStorage.GetLobby( id ) is null )
					return $"Lobby '{id}' nicht gefunden. Nutze /lobby list.";
				ModuleConfigStore.Engine.ActiveLobbyId = id.Equals( "default", StringComparison.OrdinalIgnoreCase ) ? "default" : MapYamlStorage.SanitizeId( id );
				ModuleConfigStore.SaveEngine();
				gm?.ApplyActiveLobbyFromConfig();
				return $"Aktive Lobby gewechselt auf '{ModuleConfigStore.Engine.ActiveLobbyId}'!";
			}
			default:
				return "Unbekannter /lobby Unterbefehl. Nutze /help.";
		}
	}

	private static string HandleAdminCommand( List<string> args )
	{
		if ( args.Count < 2 )
			return "Nutzung: /admin <list|add|remove> [SteamID64]";

		var sub = args[1].ToLowerInvariant();
		if ( sub == "list" )
			return $"Admins ({ModuleConfigStore.AdminSteamIds.Count}): {string.Join( ", ", ModuleConfigStore.AdminSteamIds )}";
		if ( args.Count < 3 )
			return $"Nutzung: /admin {sub} <SteamID64>";

		var id = args[2].Trim();
		if ( sub == "add" )
		{
			ModuleConfigStore.AdminSteamIds.Add( id );
			ModuleConfigStore.SaveAdmins();
			return $"Admin '{id}' hinzugefügt.";
		}
		if ( sub == "remove" )
		{
			ModuleConfigStore.AdminSteamIds.Remove( id );
			ModuleConfigStore.SaveAdmins();
			return $"Admin '{id}' entfernt.";
		}
		return "Nutzung: /admin <list|add|remove> [SteamID64]";
	}

	private static YamlHologram ParseHologramArgs( HubPlayer actor, List<string> args, int startIndex )
	{
		var idx = startIndex;
		var hex = "#38bdf8";
		if ( idx < args.Count && args[idx].StartsWith( '#' ) && args[idx].Length == 7 )
		{
			hex = args[idx];
			idx++;
		}
		var rawText = string.Join( " ", args.Skip( idx ) );
		if ( string.IsNullOrWhiteSpace( rawText ) ) rawText = "SIDETRON";
		var split = rawText.Split( '|', 2 );
		var title = split[0].Trim();
		var sub = split.Length > 1 ? split[1].Trim() : string.Empty;
		var pos = actor.IsValid() ? actor.WorldPosition + Vector3.Up * 115f : new Vector3( 0, 0, 115f );
		var yaw = actor.IsValid() ? actor.EyeAngles.yaw : 0f;
		return new YamlHologram
		{
			X = pos.x, Y = pos.y, Z = pos.z, Yaw = yaw,
			AccentHex = hex, Title = title, Subtitle = sub
		};
	}

	public static string PlaceBuildItem( GameHubManager gm, Connection caller, string preset, Vector3 pos, float yaw, string colorHex, string holoText )
	{
		if ( !IsAdmin( caller ) )
			return "Keine Admin-Berechtigung.";

		if ( _editingMap is null && _editingLobby is null )
		{
			_editingMap = MapYamlStorage.GetMap( "custom_arena" ) ?? new YamlMapData { Id = "custom_arena", Name = "Custom Arena" };
			MapYamlStorage.SaveMap( _editingMap );
		}

		var hex = string.IsNullOrWhiteSpace( colorHex ) ? "#38bdf8" : colorHex;
		var low = (preset ?? string.Empty).Trim().ToLowerInvariant();

		if ( _editingLobby is not null )
		{
			if ( low == "lobbyspawn" || low == "spawn" )
			{
				_editingLobby.Spawns.Add( new YamlSpawnPoint { X = pos.x, Y = pos.y, Z = pos.z + 8f, Yaw = yaw } );
			}
			else if ( low.StartsWith( "votepad:" ) )
			{
				var slot = int.TryParse( low.Substring( 8 ), out var s ) ? Math.Clamp( s, 0, 3 ) : 0;
				_editingLobby.VotePads.Add( new YamlVotePad { SlotIndex = slot, X = pos.x, Y = pos.y, Z = pos.z + 4f, IsWardrobe = false } );
			}
			else if ( low == "wardrobe" )
			{
				_editingLobby.VotePads.Add( new YamlVotePad { SlotIndex = 0, X = pos.x, Y = pos.y, Z = pos.z + 4f, IsWardrobe = true } );
			}
			else if ( low == "holo" )
			{
				var split = (holoText ?? "SIDETRON").Split( '|', 2 );
				_editingLobby.Holograms.Add( new YamlHologram
				{
					X = pos.x, Y = pos.y, Z = pos.z + 95f, Yaw = yaw,
					AccentHex = hex, Title = split[0].Trim(), Subtitle = split.Length > 1 ? split[1].Trim() : string.Empty
				} );
			}
			else if ( low.StartsWith( "block:" ) )
			{
				var p = low.Split( ':' );
				var sx = p.Length >= 2 && float.TryParse( p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var x ) ? x : 180f;
				var sy = p.Length >= 3 && float.TryParse( p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var y ) ? y : 180f;
				var sz = p.Length >= 4 && float.TryParse( p[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var z ) ? z : 40f;
				var shape = p.Length >= 5 ? p[4] : "box";
				_editingLobby.Blocks.Add( new YamlBlock
				{
					X = pos.x, Y = pos.y, Z = pos.z + sz * 0.5f,
					SizeX = sx, SizeY = sy, SizeZ = sz, Yaw = yaw, ColorHex = hex, Shape = shape
				} );
			}

			MapYamlStorage.SaveLobby( _editingLobby );
			gm?.ApplyActiveLobbyFromConfig();
			return $"Lobby '{_editingLobby.Id}': {preset} platziert!";
		}

		// Map placement
		if ( low == "spawn" || low == "lobbyspawn" )
		{
			_editingMap.Spawns.Add( new YamlSpawnPoint { X = pos.x, Y = pos.y, Z = pos.z + 8f, Yaw = yaw } );
			_undoHistory.Push( "map:spawn" );
		}
		else if ( low == "holo" )
		{
			var split = (holoText ?? "SIDETRON").Split( '|', 2 );
			_editingMap.Holograms.Add( new YamlHologram
			{
				X = pos.x, Y = pos.y, Z = pos.z + 95f, Yaw = yaw,
				AccentHex = hex, Title = split[0].Trim(), Subtitle = split.Length > 1 ? split[1].Trim() : string.Empty
			} );
			_undoHistory.Push( "map:holo" );
		}
		else if ( low.StartsWith( "zone:" ) )
		{
			var p = low.Split( ':' );
			var zType = p.Length >= 2 ? p[1] : "hill";
			var rad = p.Length >= 3 && float.TryParse( p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var r ) ? r : 140f;
			var param = p.Length >= 4 ? p[3] : string.Empty;
			_editingMap.Zones.Add( new YamlZone { Type = zType, X = pos.x, Y = pos.y, Z = pos.z, Radius = rad, Param = param } );
			_undoHistory.Push( "map:zone" );
		}
		else if ( low.StartsWith( "block:" ) )
		{
			var p = low.Split( ':' );
			var sx = p.Length >= 2 && float.TryParse( p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var x ) ? x : 180f;
			var sy = p.Length >= 3 && float.TryParse( p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var y ) ? y : 180f;
			var sz = p.Length >= 4 && float.TryParse( p[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var z ) ? z : 40f;
			var shape = p.Length >= 5 ? p[4] : "box";
			_editingMap.Blocks.Add( new YamlBlock
			{
				X = pos.x, Y = pos.y, Z = pos.z + sz * 0.5f,
				SizeX = sx, SizeY = sy, SizeZ = sz, Yaw = yaw, ColorHex = hex, Shape = shape
			} );
			_undoHistory.Push( "map:block" );
		}

		MapYamlStorage.SaveMap( _editingMap );
		PreviewEditingMap( gm );
		return $"Map '{_editingMap.Id}': {preset} platziert!";
	}

	private static void PreviewEditingMap( GameHubManager gm )
	{
		if ( _editingMap is null || !gm.IsValid() ) return;
		var game = _editingMap.Games.Count > 0 ? _editingMap.Games[0] : MinigameId.BombTag;
		gm.ForceYamlMapPreview( _editingMap, game, editMode: true );
	}

	private static List<string> SplitArgs( string input )
	{
		var res = new List<string>();
		var sb = new StringBuilder();
		var inQuotes = false;
		foreach ( var c in input )
		{
			if ( c == '"' ) { inQuotes = !inQuotes; continue; }
			if ( char.IsWhiteSpace( c ) && !inQuotes )
			{
				if ( sb.Length > 0 ) { res.Add( sb.ToString() ); sb.Clear(); }
			}
			else sb.Append( c );
		}
		if ( sb.Length > 0 ) res.Add( sb.ToString() );
		return res;
	}

	private static string GetHelpText() =>
		"=== Sidetron Admin-Befehle ===\n" +
		"/game list | info <key> | start <key> | set <key> <prop> <val> | enable/disable <key>\n" +
		"/map create <id> [Name] | edit <id> | addspawn | clearspawns | setborder <r> [circle|box]\n" +
		"/map addzone <hill|coin|diamond|jumppad|target|cover|bumper> | addblock <x> <y> <z> | addholo <Text>\n" +
		"/map undo | bind <game_key> | save | done | list\n" +
		"/lobby create <id> [Name] | edit <id> | addspawn | clearspawns | addpad <0-3|wardrobe> | addholo <Text> | switch <id|default>";
}
