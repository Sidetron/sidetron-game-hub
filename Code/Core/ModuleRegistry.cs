namespace SidetronGameHub;

/// <summary>
/// Central Game Engine Module Registry.
/// Auto-discovers all IMinigameMode modules via s&box TypeLibrary and manages each module's YAML config,
/// enable/disable state, and multi-map bindings.
/// </summary>
public static class ModuleRegistry
{
	public sealed class RegisteredModule
	{
		public MinigameId Id { get; init; }
		public IMinigameMode Instance { get; init; }
		public GameModuleConfig Config { get; set; }
	}

	private static readonly Dictionary<MinigameId, RegisteredModule> _modules = new();
	private static bool _initialized;

	public static IReadOnlyDictionary<MinigameId, RegisteredModule> All => _modules;

	public static void EnsureInitialized()
	{
		if ( _initialized ) return;
		ReloadAll();
	}

	public static void ReloadAll()
	{
		ModuleConfigStore.LoadEngineAndAdmins();
		MapYamlStorage.ReloadAll();

		_modules.Clear();

		// Auto-discover every non-abstract IMinigameMode implementation across all module folders!
		foreach ( var typeDesc in TypeLibrary.GetTypes<IMinigameMode>() )
		{
			if ( typeDesc.IsAbstract || typeDesc.IsInterface )
				continue;

			try
			{
				var instance = typeDesc.Create<IMinigameMode>();
				if ( instance is null || instance.Id == MinigameId.None )
					continue;

				var cfg = ModuleConfigStore.LoadOrCreateModuleConfig( instance.Id );
				_modules[instance.Id] = new RegisteredModule
				{
					Id = instance.Id,
					Instance = instance,
					Config = cfg
				};
			}
			catch ( Exception ex )
			{
				Log.Warning( $"[SidetronEngine] Could not instantiate module {typeDesc.Name}: {ex.Message}" );
			}
		}

		_initialized = true;
		Log.Info( $"[SidetronEngine] Loaded {_modules.Count} game modules ({_modules.Values.Count( m => m.Config.Enabled )} enabled)." );
	}

	public static IMinigameMode GetMode( MinigameId id )
	{
		EnsureInitialized();
		return _modules.TryGetValue( id, out var mod ) ? mod.Instance : null;
	}

	public static GameModuleConfig GetConfig( MinigameId id )
	{
		EnsureInitialized();
		return _modules.TryGetValue( id, out var mod ) ? mod.Config : null;
	}

	public static bool IsEnabled( MinigameId id )
	{
		EnsureInitialized();
		return _modules.TryGetValue( id, out var mod ) && mod.Config.Enabled;
	}

	public static List<MinigameId> GetEnabledGameIds()
	{
		EnsureInitialized();
		var list = new List<MinigameId>();
		foreach ( var mod in _modules.Values.OrderBy( m => (int)m.Id ) )
		{
			if ( mod.Config.Enabled )
				list.Add( mod.Id );
		}
		return list;
	}

	public static bool SetEnabled( MinigameId id, bool enabled )
	{
		EnsureInitialized();
		if ( !_modules.TryGetValue( id, out var mod ) )
			return false;

		mod.Config.Enabled = enabled;
		ModuleConfigStore.SaveModuleConfig( mod.Config );
		return true;
	}

	public static bool AddMap( MinigameId id, string mapSpec )
	{
		EnsureInitialized();
		if ( !_modules.TryGetValue( id, out var mod ) || string.IsNullOrWhiteSpace( mapSpec ) )
			return false;

		var clean = mapSpec.Trim();
		if ( !mod.Config.Maps.Contains( clean, StringComparer.OrdinalIgnoreCase ) )
		{
			mod.Config.Maps.Add( clean );
			ModuleConfigStore.SaveModuleConfig( mod.Config );
		}
		return true;
	}

	public static bool RemoveMap( MinigameId id, string mapSpec )
	{
		EnsureInitialized();
		if ( !_modules.TryGetValue( id, out var mod ) || string.IsNullOrWhiteSpace( mapSpec ) )
			return false;

		var removed = mod.Config.Maps.RemoveAll( m => string.Equals( m, mapSpec.Trim(), StringComparison.OrdinalIgnoreCase ) ) > 0;
		if ( removed )
			ModuleConfigStore.SaveModuleConfig( mod.Config );
		return removed;
	}

	/// <summary>
	/// Returns all selectable map specs for a game (builtin:MapId, yaml:map_id, or prefab path).
	/// </summary>
	public static List<(MapId Map, string CustomSpec, string DisplayTitle)> GetMapsForGame( MinigameId id )
	{
		EnsureInitialized();
		var result = new List<(MapId Map, string CustomSpec, string DisplayTitle)>();

		if ( _modules.TryGetValue( id, out var mod ) )
		{
			foreach ( var spec in mod.Config.Maps )
			{
				if ( spec.StartsWith( "builtin:", StringComparison.OrdinalIgnoreCase ) )
				{
					var mapName = spec.Substring( "builtin:".Length );
					if ( Enum.TryParse<MapId>( mapName, true, out var parsedMap ) )
						result.Add( (parsedMap, string.Empty, MapCatalog.Get( parsedMap ).Title) );
				}
				else if ( spec.StartsWith( "yaml:", StringComparison.OrdinalIgnoreCase ) )
				{
					var yamlId = spec.Substring( "yaml:".Length );
					var yMap = MapYamlStorage.GetMap( yamlId );
					if ( yMap is not null )
						result.Add( (MapId.HubPlaza, $"yaml:{yMap.Id}", yMap.Name) );
				}
				else
				{
					var yMap = MapYamlStorage.GetMap( spec );
					if ( yMap is not null )
						result.Add( (MapId.HubPlaza, $"yaml:{yMap.Id}", yMap.Name) );
					else
						result.Add( (MapId.HubPlaza, spec, spec) );
				}
			}
		}

		// Also include any YAML maps that explicitly bind this game
		foreach ( var yMap in MapYamlStorage.GetMapsForGame( id ) )
		{
			var spec = $"yaml:{yMap.Id}";
			if ( !result.Any( r => string.Equals( r.CustomSpec, spec, StringComparison.OrdinalIgnoreCase ) ) )
				result.Add( (MapId.HubPlaza, spec, yMap.Name) );
		}

		// Also include any Editor prefab maps compatible with this game
		foreach ( var cm in CustomMapRegistry.GetCompatibleForGame( id ) )
		{
			if ( !result.Any( r => string.Equals( r.CustomSpec, cm.ResourcePath, StringComparison.OrdinalIgnoreCase ) ) )
				result.Add( (MapId.HubPlaza, cm.ResourcePath, cm.Title) );
		}

		if ( result.Count == 0 )
		{
			var info = MinigameCatalog.Get( id );
			foreach ( var m in info.CompatibleMaps )
				result.Add( (m, string.Empty, MapCatalog.Get( m ).Title) );
		}

		return result;
	}
}
