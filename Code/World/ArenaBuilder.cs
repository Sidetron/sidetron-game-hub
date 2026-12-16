using SidetronGameHub.UI;

namespace SidetronGameHub;

/// <summary>
/// Represents a single interactive floor tile (Color Panic, Tile Drop, Splat Paint, or Shrinking Ring).
/// </summary>
public sealed class ArenaTile
{
	public int Index { get; init; }
	public int ColorIndex { get; set; }
	public int LayerIndex { get; init; }
	public int RingTier { get; init; } // 0 = inner safe, 1 = mid ring, 2 = outer ring
	public Vector3 Center { get; init; }
	public float HalfSize { get; init; }
	public GameObject Object { get; init; }
	public ModelRenderer Renderer { get; init; }
	public BoxCollider Collider { get; init; }
	public Color BaseColor { get; set; }
	public Guid OwnerPlayerId { get; set; }
	public bool IsActive { get; set; } = true;
	public bool IsCrumbling { get; set; }
	public TimeUntil CrumbleTimer { get; set; }
}

/// <summary>
/// Represents a collectible Gold Coin, Diamond, or Chaos Weapon Drop slot.
/// </summary>
public sealed class ArenaCoinSlot
{
	public int Index { get; init; }
	public Vector3 Position { get; init; }
	public bool IsDiamond { get; init; }
	public bool IsAvailable { get; set; }
	public GameObject Object { get; init; }
	public ModelRenderer Renderer { get; init; }
}

/// <summary>
/// Represents a shootable bonus target plate (Sniper Duel & Lobby Aim Practice).
/// </summary>
public sealed class ArenaTargetPlate
{
	public int Index { get; init; }
	public Vector3 BasePosition { get; init; }
	public float MoveAxisY { get; init; }
	public float PhaseOffset { get; init; }
	public bool IsActive { get; set; } = true;
	public TimeUntil RespawnTimer { get; set; }
	public GameObject Object { get; init; }
	public ModelRenderer Renderer { get; init; }
}

/// <summary>
/// Deterministically builds the Sidetron Hub Plaza and all 8 standalone detailed maps
/// locally on host and every client, plus handles Blackout lighting and dynamic visual objects.
/// </summary>
[Title( "Arena Builder" )]
[Category( "Sidetron Game Hub" )]
[Icon( "architecture" )]
public sealed class ArenaBuilder : Component
{
	public static ArenaBuilder Instance { get; private set; }

	public static readonly Color[] PanicPalette =
	{
		new( 0.94f, 0.24f, 0.24f, 1f ), // 0: Rot
		new( 0.22f, 0.56f, 0.98f, 1f ), // 1: Blau
		new( 0.22f, 0.84f, 0.44f, 1f ), // 2: Grün
		new( 0.98f, 0.82f, 0.16f, 1f ), // 3: Gelb
		new( 0.72f, 0.36f, 0.96f, 1f ), // 4: Lila
		new( 0.14f, 0.88f, 0.90f, 1f )  // 5: Türkis
	};

	public static readonly string[] PanicColorNames =
	{
		"ROT", "BLAU", "GRÜN", "GELB", "LILA", "TÜRKIS"
	};

	public static readonly string[] PanicColorHex =
	{
		"#ef4444", "#3b82f6", "#22c55e", "#facc15", "#a855f7", "#06b6d4"
	};

	public MinigameId BuiltGame { get; private set; } = MinigameId.None;
	public MapId BuiltMap { get; private set; } = MapId.HubPlaza;
	public string BuiltCustomMapPath { get; private set; } = string.Empty;
	public string BuiltYamlPayload { get; private set; } = string.Empty;
	public string BuiltLobbyPayload { get; private set; } = string.Empty;
	public int BuiltRevision { get; private set; } = -1;
	public float ActiveKillZ { get; private set; } = -175f;
	public static float CurrentKillZ => Instance.IsValid() ? Instance.ActiveKillZ : -175f;

	public List<Transform> SpawnPoints { get; } = new();
	public List<ArenaTile> DynamicTiles { get; } = new();
	public List<ArenaCoinSlot> CoinSlots { get; } = new();
	public List<Vector3> HillLocations { get; } = new();
	public List<ArenaTargetPlate> TargetPlates { get; } = new();

	// Dynamic visual elements updated from synced GameHubManager state
	public GameObject LavaPlane { get; private set; }
	public GameObject TrafficBulb { get; private set; }
	public ModelRenderer TrafficBulbRenderer { get; private set; }
	public PointLight TrafficBulbLight { get; private set; }
	public GameObject HillMarker { get; private set; }
	public GameObject CrownPickup { get; private set; }
	public GameObject SpinnerPivotLow { get; private set; }
	public GameObject SpinnerPivotHigh { get; private set; }

	private GameObject _arenaRoot;
	private Material _defaultMat;
	private DirectionalLight _sunLight;
	private Color _defaultSunColor = new( 1f, 0.98f, 0.94f, 1f );
	private Color _defaultSkyColor = new( 0.26f, 0.34f, 0.48f, 1f );
	private Color _activeSunColor = new( 1f, 0.98f, 0.94f, 1f );
	private Color _activeSkyColor = new( 0.26f, 0.34f, 0.48f, 1f );
	private bool _isBlackoutActive;

	protected override void OnAwake()
	{
		Instance = this;
		_defaultMat = Material.Load( "materials/default.vmat" );
	}

	protected override void OnEnabled()
	{
		Instance = this;
	}

	protected override void OnDestroy()
	{
		if ( Instance == this )
			Instance = null;
	}

	protected override void OnStart()
	{
		if ( Scene.IsEditor )
			return;

		var preview = Scene.Children.FirstOrDefault( c => c.Name == "EditorPreviewPlatform" );
		if ( preview.IsValid() )
			preview.Enabled = false;

		_sunLight = Scene.GetAllComponents<DirectionalLight>().FirstOrDefault();
		if ( _sunLight.IsValid() )
		{
			_defaultSunColor = _sunLight.LightColor;
			_defaultSkyColor = _sunLight.SkyColor;
			_activeSunColor = _defaultSunColor;
			_activeSkyColor = _defaultSkyColor;
		}
	}

	protected override void OnUpdate()
	{
		if ( Scene.IsEditor )
			return;

		var gm = GameHubManager.Instance;
		if ( !gm.IsValid() )
			return;

		var targetCustomPath = gm.ActiveCustomMapPath ?? string.Empty;
		var targetYamlPayload = gm.ActiveCustomMapPayload ?? string.Empty;
		var targetLobbyPayload = gm.ActiveLobbyYamlPayload ?? string.Empty;
		if ( BuiltGame != gm.ActiveArenaGame
			|| BuiltMap != gm.ActiveMap
			|| BuiltCustomMapPath != targetCustomPath
			|| BuiltYamlPayload != targetYamlPayload
			|| BuiltLobbyPayload != targetLobbyPayload
			|| BuiltRevision != gm.ArenaRevision )
		{
			RebuildArena( gm.ActiveArenaGame, gm.ActiveMap, targetCustomPath, gm.ArenaSeed, gm.ArenaRevision, targetYamlPayload, targetLobbyPayload );
		}

		UpdateDynamicVisuals( gm );
		UpdateChaosLighting( gm );
	}

	public void RebuildArena( MinigameId game, MapId map, string customMapPath, int seed, int revision, string yamlPayload = "", string lobbyYamlPayload = "" )
	{
		BuiltGame = game;
		BuiltMap = map;
		BuiltCustomMapPath = customMapPath ?? string.Empty;
		BuiltYamlPayload = yamlPayload ?? string.Empty;
		BuiltLobbyPayload = lobbyYamlPayload ?? string.Empty;
		BuiltRevision = revision;
		ActiveKillZ = -175f;
		_activeSunColor = _defaultSunColor;
		_activeSkyColor = _defaultSkyColor;
		_isBlackoutActive = false;

		if ( _arenaRoot.IsValid() )
			_arenaRoot.Destroy();

		SpawnPoints.Clear();
		DynamicTiles.Clear();
		CoinSlots.Clear();
		HillLocations.Clear();
		TargetPlates.Clear();
		LavaPlane = null;
		TrafficBulb = null;
		TrafficBulbRenderer = null;
		TrafficBulbLight = null;
		HillMarker = null;
		CrownPickup = null;
		SpinnerPivotLow = null;
		SpinnerPivotHigh = null;

		_arenaRoot = new GameObject( true, $"DynamicArena_{map}_{game}" );
		_arenaRoot.NetworkMode = NetworkMode.Never;

		// 1. Custom YAML Lobby when in HubPlaza
		if ( map == MapId.HubPlaza && string.IsNullOrWhiteSpace( BuiltCustomMapPath ) && !string.IsNullOrWhiteSpace( BuiltLobbyPayload ) )
		{
			if ( BuildYamlLobby( BuiltLobbyPayload ) )
			{
				ApplyActiveSunLighting();
				return;
			}
		}

		// 2. Custom YAML Arena Map (yaml:map_id)
		if ( BuiltCustomMapPath.StartsWith( "yaml:", StringComparison.OrdinalIgnoreCase ) && !string.IsNullOrWhiteSpace( BuiltYamlPayload ) )
		{
			if ( BuildYamlMap( BuiltYamlPayload, game ) )
			{
				ApplyActiveSunLighting();
				return;
			}
		}

		// 3. Check if a Custom Map Prefab or Custom Lobby Prefab should be loaded
		var effectiveCustomPath = BuiltCustomMapPath;
		if ( string.IsNullOrWhiteSpace( effectiveCustomPath ) && map == MapId.HubPlaza )
		{
			var customLobby = CustomMapRegistry.GetCustomLobby( GameHubManager.Instance?.CustomLobbyPrefab );
			if ( customLobby is not null )
				effectiveCustomPath = customLobby.ResourcePath;
		}

		if ( !string.IsNullOrWhiteSpace( effectiveCustomPath ) && BuildCustomMap( effectiveCustomPath, game ) )
		{
			ApplyActiveSunLighting();
			return;
		}

		ApplyActiveSunLighting();
		var rng = new Random( seed == 0 ? 1337 : seed );

		switch ( map )
		{
			case MapId.HubPlaza:
				BuildHubPlaza();
				break;
			case MapId.NeonColosseum:
				BuildNeonColosseum( game );
				break;
			case MapId.SkylineTowers:
				BuildSkylineTowers( game );
				break;
			case MapId.PaintGridArena:
				BuildPaintGridArena( game, rng );
				break;
			case MapId.ShrinkingIsland:
				BuildShrinkingIsland( game );
				break;
			case MapId.VolcanoTower:
				BuildVolcanoTower( game );
				break;
			case MapId.CyberTrack:
				BuildCyberTrack();
				break;
			case MapId.BunkerArena:
				BuildBunkerArena( game );
				break;
			default:
				BuildHubPlaza();
				break;
		}
	}

	private void ApplyActiveSunLighting()
	{
		if ( !_sunLight.IsValid() )
			return;

		_sunLight.LightColor = _activeSunColor;
		_sunLight.SkyColor = _activeSkyColor;
	}

	private void UpdateChaosLighting( GameHubManager gm )
	{
		if ( !_sunLight.IsValid() )
			return;

		var wantBlackout = gm.Phase == HubPhase.Playing
			&& gm.ActiveArenaGame == MinigameId.ChaosEvent
			&& gm.ActiveChaosModifier == ChaosModifier.BlackoutFlashlight;

		if ( wantBlackout == _isBlackoutActive )
			return;

		_isBlackoutActive = wantBlackout;
		if ( wantBlackout )
		{
			_sunLight.LightColor = new Color( 0.03f, 0.04f, 0.08f, 1f );
			_sunLight.SkyColor = new Color( 0.02f, 0.02f, 0.05f, 1f );
		}
		else
		{
			ApplyActiveSunLighting();
		}
	}

	private void UpdateDynamicVisuals( GameHubManager gm )
	{
		// 1. Rising Lava + ambient embers
		if ( LavaPlane.IsValid() )
		{
			LavaPlane.WorldPosition = new Vector3( 0f, 0f, gm.LavaHeight - 10f );
			if ( gm.Phase == HubPhase.Playing && Random.Shared.Float( 0f, 1f ) < Time.Delta * 14f )
			{
				var rx = Random.Shared.Float( -720f, 720f );
				var ry = Random.Shared.Float( -720f, 720f );
				HubVfx.SpawnFloatingSpark( Scene, new Vector3( rx, ry, gm.LavaHeight + 8f ), new Color( 1f, 0.45f, 0.08f, 1f ), 140f );
			}
		}

		// 2. Traffic Light Monument
		if ( TrafficBulbRenderer.IsValid() && TrafficBulbLight.IsValid() )
		{
			var color = gm.TrafficLightState switch
			{
				1 => new Color( 0.98f, 0.80f, 0.10f, 1f ),
				2 => new Color( 0.98f, 0.14f, 0.14f, 1f ),
				_ => new Color( 0.15f, 0.96f, 0.36f, 1f )
			};
			TrafficBulbRenderer.Tint = color;
			TrafficBulbLight.LightColor = color;
		}

		// 3. King of the Hill pulsing capture zone
		if ( HillMarker.IsValid() )
		{
			HillMarker.Enabled = gm.ActiveArenaGame == MinigameId.KingOfTheHill;
			HillMarker.WorldPosition = gm.ObjectivePosition;
			var pulse = 1f + MathF.Sin( Time.Now * 5f ) * 0.04f;
			HillMarker.LocalScale = new Vector3( pulse, pulse, 1f );
		}

		// 4. Crown Chase spinning pickup
		if ( CrownPickup.IsValid() )
		{
			var unheld = gm.ActiveArenaGame == MinigameId.CrownChase && gm.ObjectiveHolderId == Guid.Empty && gm.Phase == HubPhase.Playing;
			CrownPickup.Enabled = unheld;
			if ( unheld )
			{
				CrownPickup.WorldPosition = gm.ObjectivePosition + Vector3.Up * (42f + MathF.Sin( Time.Now * 4f ) * 10f);
				CrownPickup.WorldRotation = new Angles( 0f, Time.Now * 120f, 0f ).ToRotation();
			}
		}

		// 5. Coin Rush / Chaos Weapon Drops spinning slots
		foreach ( var slot in CoinSlots )
		{
			if ( !slot.Object.IsValid() ) continue;
			slot.Object.Enabled = slot.IsAvailable;
			if ( slot.IsAvailable )
			{
				var bob = MathF.Sin( Time.Now * 4.5f + slot.Index ) * 8f;
				slot.Object.WorldPosition = slot.Position + Vector3.Up * (34f + bob);
				slot.Object.WorldRotation = new Angles( 0f, Time.Now * 140f + slot.Index * 30f, 0f ).ToRotation();
			}
		}

		// 6. Spinner Sweep rotating laser beams
		if ( SpinnerPivotLow.IsValid() )
		{
			SpinnerPivotLow.WorldRotation = new Angles( 0f, gm.SpinnerAngle, 0f ).ToRotation();
		}

		if ( SpinnerPivotHigh.IsValid() )
		{
			SpinnerPivotHigh.Enabled = gm.SpinnerSpeed >= 105f;
			SpinnerPivotHigh.WorldRotation = new Angles( 0f, -gm.SpinnerAngle * 0.72f + 90f, 0f ).ToRotation();
		}

		// 7. Sniper Duel / Lobby Practice moving target plates
		foreach ( var tp in TargetPlates )
		{
			if ( !tp.Object.IsValid() ) continue;
			tp.Object.Enabled = tp.IsActive;
			if ( tp.IsActive )
			{
				var sway = MathF.Sin( Time.Now * 1.6f + tp.PhaseOffset ) * tp.MoveAxisY;
				tp.Object.WorldPosition = tp.BasePosition + new Vector3( 0f, sway, MathF.Sin( Time.Now * 2.4f + tp.PhaseOffset ) * 14f );
			}
		}
	}

	public void ApplyTileState( int index, bool active, bool crumbling )
	{
		if ( index < 0 || index >= DynamicTiles.Count ) return;
		var tile = DynamicTiles[index];
		tile.IsActive = active;
		tile.IsCrumbling = crumbling;
		if ( tile.Object.IsValid() ) tile.Object.Enabled = active;
		if ( tile.Renderer.IsValid() )
			tile.Renderer.Tint = crumbling ? new Color( 1f, 0.22f, 0.1f, 1f ) : tile.BaseColor;
	}

	public void ApplyTilePaint( int index, Color paintColor, Guid ownerId )
	{
		if ( index < 0 || index >= DynamicTiles.Count ) return;
		var tile = DynamicTiles[index];
		tile.OwnerPlayerId = ownerId;
		tile.BaseColor = paintColor;
		if ( tile.Renderer.IsValid() )
			tile.Renderer.Tint = paintColor;
	}

	public void SetCoinSlotAvailable( int index, bool available )
	{
		if ( index < 0 || index >= CoinSlots.Count ) return;
		CoinSlots[index].IsAvailable = available;
	}

	public void SetTargetPlateActive( int index, bool active )
	{
		if ( index < 0 || index >= TargetPlates.Count ) return;
		TargetPlates[index].IsActive = active;
	}

	// =========================================================================
	// CUSTOM MAP / CUSTOM LOBBY PREFAB LOADER (Scene Editor & Hammer .vmap)
	// =========================================================================
	private bool BuildCustomMap( string customMapPath, MinigameId game )
	{
		var prefab = CustomMapRegistry.ResolvePrefab( customMapPath );
		if ( prefab is null )
			return false;

		var prefabScene = SceneUtility.GetPrefabScene( prefab );
		if ( prefabScene is null )
			return false;

		var inst = prefabScene.Clone( new Transform( Vector3.Zero, Rotation.Identity, 1f ), parent: _arenaRoot, startEnabled: true, name: $"CustomMap_{customMapPath}" );
		if ( !inst.IsValid() )
			return false;

		inst.NetworkMode = NetworkMode.Never;

		// Read root metadata (KillZ & optional lighting override)
		var meta = inst.Components.Get<HubCustomMap>( FindMode.EverythingInSelfAndDescendants );
		if ( meta.IsValid() )
		{
			ActiveKillZ = meta.KillZ;
			if ( meta.OverrideSunLighting )
			{
				_activeSunColor = meta.SunColor;
				_activeSkyColor = meta.SkyColor;
			}
		}

		// 1. Collect player spawn points
		foreach ( var sp in inst.Components.GetAll<HubSpawnPoint>( FindMode.EverythingInSelfAndDescendants ) )
		{
			if ( sp.IsValid() )
				SpawnPoints.Add( sp.WorldTransform );
		}
		if ( SpawnPoints.Count == 0 )
			AddRingSpawns( 12, 340f, 24f );

		// 2. Wire Jump Pad markers
		foreach ( var jm in inst.Components.GetAll<HubJumpPadMarker>( FindMode.EverythingInSelfAndDescendants ) )
		{
			if ( !jm.IsValid() ) continue;
			var hasVisual = jm.GameObject.Components.Get<ModelRenderer>() is not null;
			if ( !hasVisual )
			{
				SpawnJumpPad( $"CustomJumpPad_{jm.GameObject.Name}", jm.WorldPosition, jm.LaunchVelocity, 200f );
			}
			else
			{
				var pad = jm.GameObject.Components.GetOrCreate<HubJumpPad>();
				pad.LaunchSpeed = jm.LaunchVelocity;
				pad.Cooldown = jm.Cooldown;
			}
		}

		// 3. Wire Lobby Voting Pads & Wardrobe Pedestal (for Custom Lobbies)
		foreach ( var vm in inst.Components.GetAll<HubVotePadMarker>( FindMode.EverythingInSelfAndDescendants ) )
		{
			if ( !vm.IsValid() ) continue;
			var padObj = vm.GameObject;
			if ( padObj.Components.Get<ModelRenderer>() is null )
			{
				padObj = SpawnBox(
					vm.IsWardrobePad ? "CustomWardrobePad" : $"CustomVotePad_{vm.SlotIndex}",
					vm.WorldPosition,
					new Vector3( 4.0f, 4.0f, 0.24f ),
					vm.IsWardrobePad ? new Color( 0.98f, 0.78f, 0.16f, 1f ) : new Color( 0.22f, 0.30f, 0.48f, 1f )
				);
			}

			var vp = padObj.Components.GetOrCreate<VotingZonePad>();
			vp.SlotIndex = Math.Clamp( vm.SlotIndex, 0, 3 );
			vp.IsWardrobePad = vm.IsWardrobePad;
			vp.TriggerRadius = 110f;

			SpawnVoteSign(
				vm.IsWardrobePad ? "CustomWardrobeSign" : $"CustomVoteSign_{vm.SlotIndex}",
				vm.WorldPosition + new Vector3( 0f, 0f, 110f ),
				vp.SlotIndex,
				vm.IsWardrobePad
			);
		}

		// 4. Wire Shootable Target Plates (Sniper Duel & Custom Lobby aim practice)
		if ( game == MinigameId.SniperDuel || game == MinigameId.None )
		{
			var tIdx = 0;
			foreach ( var tm in inst.Components.GetAll<HubTargetMarker>( FindMode.EverythingInSelfAndDescendants ) )
			{
				if ( !tm.IsValid() ) continue;
				SpawnTargetPlate( tIdx, tm.WorldPosition, tm.MoveRangeY, tIdx * 1.4f );
				tIdx++;
			}
		}

		// 5. Wire KOTH Hill Locations & Crown Pickup
		foreach ( var hm in inst.Components.GetAll<HubHillMarker>( FindMode.EverythingInSelfAndDescendants ) )
		{
			if ( hm.IsValid() )
				HillLocations.Add( hm.WorldPosition );
		}
		if ( HillLocations.Count == 0 )
			HillLocations.Add( new Vector3( 0f, 0f, 16f ) );
		SpawnHillAndCrownVisuals();

		// 6. Wire Coin Rush / Chaos Weapon Drop slots
		if ( game == MinigameId.CoinRush || game == MinigameId.ChaosEvent )
		{
			var cIdx = 0;
			foreach ( var cm in inst.Components.GetAll<HubCoinSpawn>( FindMode.EverythingInSelfAndDescendants ) )
			{
				if ( !cm.IsValid() ) continue;
				SpawnSingleCoinSlot( cIdx++, cm.WorldPosition, cm.IsDiamond );
			}

			// Fallback: if no HubCoinSpawn markers were placed, auto-place coins around spawn points!
			if ( CoinSlots.Count == 0 )
			{
				SpawnSingleCoinSlot( cIdx++, new Vector3( 0f, 0f, 12f ), true );
				for ( var i = 0; i < Math.Min( SpawnPoints.Count, 12 ); i++ )
				{
					SpawnSingleCoinSlot( cIdx++, SpawnPoints[i].Position, i % 4 == 0 );
				}
			}
		}

		// 7. Wire Spinner Sweep laser beams if played on a Custom Map
		if ( game == MinigameId.SpinnerSweep )
		{
			SpinnerPivotLow = new GameObject( true, "SpinnerPivotLow" );
			SpinnerPivotLow.SetParent( _arenaRoot, false );
			SpinnerPivotLow.NetworkMode = NetworkMode.Never;
			SpinnerPivotLow.WorldPosition = new Vector3( 0, 0, 24 );
			SpawnVisualBox( "LowBeam", Vector3.Zero, new Vector3( 24.5f, 0.55f, 0.42f ), new Color( 1f, 0.14f, 0.24f, 1f ), SpinnerPivotLow );

			SpinnerPivotHigh = new GameObject( false, "SpinnerPivotHigh" );
			SpinnerPivotHigh.SetParent( _arenaRoot, false );
			SpinnerPivotHigh.NetworkMode = NetworkMode.Never;
			SpinnerPivotHigh.WorldPosition = new Vector3( 0, 0, 26 );
			SpawnVisualBox( "SecondBeam", Vector3.Zero, new Vector3( 24.5f, 0.48f, 0.38f ), new Color( 1f, 0.58f, 0.12f, 1f ), SpinnerPivotHigh );
		}

		// 8. Wire rising Lava Plane if Floor is Lava is played on a Custom Map
		if ( game == MinigameId.FloorIsLava )
		{
			LavaPlane = SpawnVisualBox( "LavaPlane", new Vector3( 0, 0, -45 ), new Vector3( 44, 44, 0.4f ), new Color( 1f, 0.28f, 0.04f, 0.92f ) );
		}

		return true;
	}

	// =========================================================================
	// IN-GAME YAML MAP & MULTI-LOBBY BUILDER (Synced to all clients)
	// =========================================================================
	private bool BuildYamlMap( string yamlPayload, MinigameId game )
	{
		var data = MapYamlStorage.DeserializeMap( yamlPayload );
		if ( data is null ) return false;

		ActiveKillZ = data.VoidY;
		var floorColor = ParseHexColor( data.FloorColor, new Color( 0.14f, 0.18f, 0.28f, 1f ) );

		if ( data.FloorRadius > 10f )
		{
			var floorScale = (data.FloorRadius * 2f) / 50f;
			SpawnBox( "YamlFloor", new Vector3( 0, 0, -25f ), new Vector3( floorScale, floorScale, 1f ), floorColor );
		}

		// Border (circle or box)
		if ( data.BorderRadius > 50f )
		{
			if ( string.Equals( data.BorderShape, "box", StringComparison.OrdinalIgnoreCase ) )
				BuildPerimeterWalls( data.BorderRadius, MathF.Max( 40f, data.BorderHeight ), new Color( 0.22f, 0.28f, 0.42f, 1f ) );
			else
				BuildCircleBorder( data.BorderRadius, MathF.Max( 40f, data.BorderHeight ), new Color( 0.22f, 0.30f, 0.46f, 1f ) );
		}

		// Custom Blocks / Platforms / Props / Lights
		for ( var i = 0; i < data.Blocks.Count; i++ )
			SpawnYamlBlock( $"YamlBlock_{i}", data.Blocks[i] );

		// Spawn Points (plus visible cyan markers when in Edit Mode)
		var isEditMode = GameHubManager.Instance?.IsEditMode == true;
		for ( var i = 0; i < data.Spawns.Count; i++ )
		{
			var sp = data.Spawns[i];
			var pos = new Vector3( sp.X, sp.Y, sp.Z );
			SpawnPoints.Add( new Transform( pos, Rotation.FromYaw( sp.Yaw ), 1f ) );
			if ( isEditMode )
			{
				SpawnVisualBox( $"EditSpawn_{i}", pos + Vector3.Up * 36f, new Vector3( 0.4f, 0.4f, 1.4f ), new Color( 0.1f, 0.92f, 1f, 0.85f ) );
			}
		}
		if ( SpawnPoints.Count == 0 )
			AddRingSpawns( 12, MathF.Min( 360f, MathF.Max( 180f, data.FloorRadius * 0.55f ) ), 24f );

		// Zones & Game Elements
		var cIdx = 0;
		var tIdx = 0;
		for ( var i = 0; i < data.Zones.Count; i++ )
		{
			var z = data.Zones[i];
			var zPos = new Vector3( z.X, z.Y, z.Z );
			switch ( z.Type )
			{
				case "hill":
					HillLocations.Add( zPos );
					if ( isEditMode )
						SpawnVisualBox( $"EditHill_{i}", zPos + Vector3.Up * 12f, new Vector3( z.Radius / 25f, z.Radius / 25f, 0.16f ), new Color( 0.98f, 0.82f, 0.16f, 0.7f ) );
					break;
				case "coin":
				case "diamond":
				case "weapon":
					if ( game == MinigameId.CoinRush || game == MinigameId.ChaosEvent || isEditMode )
						SpawnSingleCoinSlot( cIdx++, zPos, z.Type == "diamond" );
					break;
				case "jumppad":
					var launch = float.TryParse( z.Param, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var lv ) ? lv : 680f;
					SpawnJumpPad( $"YamlJumpPad_{i}", zPos, launch, MathF.Max( 120f, z.Radius ) );
					break;
				case "target":
					SpawnTargetPlate( tIdx++, zPos, 70f, tIdx * 1.1f );
					break;
				case "cover":
					SpawnBox( $"YamlCover_{i}", zPos + Vector3.Up * 42f, new Vector3( 2.8f, 0.8f, 1.7f ), new Color( 0.28f, 0.36f, 0.48f, 1f ) );
					break;
				case "bumper":
					var bump = SpawnBox( $"YamlBumper_{i}", zPos + Vector3.Up * 26f, new Vector3( 1.8f, 1.8f, 1.0f ), new Color( 0.98f, 0.35f, 0.65f, 1f ) );
					var pad = bump.AddComponent<HubJumpPad>();
					pad.LaunchSpeed = 520f;
					pad.TriggerRadius = MathF.Max( 75f, z.Radius );
					break;
			}
		}

		if ( HillLocations.Count == 0 )
			HillLocations.Add( new Vector3( 0, 0, 8f ) );

		SpawnHillAndCrownVisuals();

		if ( (game == MinigameId.CoinRush || game == MinigameId.ChaosEvent) && CoinSlots.Count == 0 )
		{
			SpawnSingleCoinSlot( cIdx++, new Vector3( 0f, 0f, 12f ), true );
			for ( var i = 0; i < Math.Min( SpawnPoints.Count, 12 ); i++ )
				SpawnSingleCoinSlot( cIdx++, SpawnPoints[i].Position, i % 4 == 0 );
		}

		if ( game == MinigameId.SpinnerSweep )
		{
			SpinnerPivotLow = new GameObject( true, "SpinnerPivotLow" );
			SpinnerPivotLow.SetParent( _arenaRoot, false );
			SpinnerPivotLow.NetworkMode = NetworkMode.Never;
			SpinnerPivotLow.WorldPosition = new Vector3( 0, 0, 24 );
			SpawnVisualBox( "LowBeam", Vector3.Zero, new Vector3( 24.5f, 0.55f, 0.42f ), new Color( 1f, 0.14f, 0.24f, 1f ), SpinnerPivotLow );

			SpinnerPivotHigh = new GameObject( false, "SpinnerPivotHigh" );
			SpinnerPivotHigh.SetParent( _arenaRoot, false );
			SpinnerPivotHigh.NetworkMode = NetworkMode.Never;
			SpinnerPivotHigh.WorldPosition = new Vector3( 0, 0, 26 );
			SpawnVisualBox( "SecondBeam", Vector3.Zero, new Vector3( 24.5f, 0.48f, 0.38f ), new Color( 1f, 0.58f, 0.12f, 1f ), SpinnerPivotHigh );
		}

		if ( game == MinigameId.FloorIsLava )
			LavaPlane = SpawnVisualBox( "LavaPlane", new Vector3( 0, 0, -45 ), new Vector3( 44, 44, 0.4f ), new Color( 1f, 0.28f, 0.04f, 0.92f ) );

		for ( var i = 0; i < data.Holograms.Count; i++ )
			SpawnCustomHologram( data.Holograms[i], i );

		return true;
	}

	private bool BuildYamlLobby( string lobbyPayload )
	{
		var data = MapYamlStorage.DeserializeLobby( lobbyPayload );
		if ( data is null ) return false;

		ActiveKillZ = data.VoidY;
		var floorColor = ParseHexColor( data.FloorColor, new Color( 0.12f, 0.16f, 0.26f, 1f ) );
		if ( data.FloorRadius > 10f )
		{
			var floorScale = (data.FloorRadius * 2f) / 50f;
			SpawnBox( "YamlLobbyFloor", new Vector3( 0, 0, -25f ), new Vector3( floorScale, floorScale, 1f ), floorColor );
		}

		if ( data.BorderRadius > 50f )
			BuildCircleBorder( data.BorderRadius, 140f, new Color( 0.20f, 0.28f, 0.44f, 1f ) );

		for ( var i = 0; i < data.Blocks.Count; i++ )
			SpawnYamlBlock( $"YamlLobbyBlock_{i}", data.Blocks[i] );

		if ( data.VotePads.Count > 0 )
		{
			foreach ( var vpData in data.VotePads )
			{
				var pos = new Vector3( vpData.X, vpData.Y, vpData.Z );
				var pad = SpawnBox(
					vpData.IsWardrobe ? "YamlWardrobePad" : $"YamlVotePad_{vpData.SlotIndex}",
					pos,
					new Vector3( 4.0f, 4.0f, 0.24f ),
					vpData.IsWardrobe ? new Color( 0.98f, 0.78f, 0.16f, 1f ) : new Color( 0.22f, 0.30f, 0.48f, 1f )
				);
				var vp = pad.AddComponent<VotingZonePad>();
				vp.IsWardrobePad = vpData.IsWardrobe;
				vp.SlotIndex = Math.Clamp( vpData.SlotIndex, 0, 3 );
				vp.TriggerRadius = 110f;

				var pLight = pad.AddComponent<PointLight>();
				pLight.LightColor = vpData.IsWardrobe ? new Color( 1f, 0.82f, 0.18f, 1f ) : Color.Cyan;
				pLight.Radius = 320f;
				pLight.Shadows = false;

				SpawnVoteSign(
					vpData.IsWardrobe ? "YamlWardrobeSign" : $"YamlVoteSign_{vpData.SlotIndex}",
					pos + new Vector3( 0f, 95f, 105f ),
					vp.SlotIndex,
					vpData.IsWardrobe
				);
			}
		}
		else
		{
			// Default 4 Vote Pads + Wardrobe if none placed yet
			var padXs = new[] { -480f, -160f, 160f, 480f };
			for ( var i = 0; i < 4; i++ )
			{
				var pos = new Vector3( padXs[i], 480f, 5f );
				var pad = SpawnBox( $"YamlVotePad_{i}", pos, new Vector3( 4.0f, 4.0f, 0.22f ), new Color( 0.22f, 0.30f, 0.48f, 1f ) );
				var vp = pad.AddComponent<VotingZonePad>();
				vp.SlotIndex = i;
				vp.TriggerRadius = 105f;
				SpawnVoteSign( $"YamlVoteSign_{i}", pos + new Vector3( 0f, 95f, 105f ), i, false );
			}
			var wPos = new Vector3( 560f, -80f, 6f );
			var wPad = SpawnBox( "YamlWardrobePad", wPos, new Vector3( 4.0f, 4.0f, 0.24f ), new Color( 0.98f, 0.78f, 0.16f, 1f ) );
			var wp = wPad.AddComponent<VotingZonePad>();
			wp.IsWardrobePad = true;
			wp.TriggerRadius = 110f;
			SpawnVoteSign( "YamlWardrobeSign", wPos + new Vector3( 95f, 0f, 105f ), 0, true );
		}

		var isEditMode = GameHubManager.Instance?.IsEditMode == true;
		for ( var i = 0; i < data.Spawns.Count; i++ )
		{
			var sp = data.Spawns[i];
			var sPos = new Vector3( sp.X, sp.Y, sp.Z );
			SpawnPoints.Add( new Transform( sPos, Rotation.FromYaw( sp.Yaw ), 1f ) );
			if ( isEditMode )
				SpawnVisualBox( $"EditLobbySpawn_{i}", sPos + Vector3.Up * 36f, new Vector3( 0.4f, 0.4f, 1.4f ), new Color( 0.1f, 0.92f, 1f, 0.85f ) );
		}
		if ( SpawnPoints.Count == 0 )
			AddRingSpawns( 12, 320f, 16f );

		for ( var i = 0; i < data.Holograms.Count; i++ )
			SpawnCustomHologram( data.Holograms[i], i );

		return true;
	}

	private void SpawnCustomHologram( YamlHologram h, int idx )
	{
		var go = new GameObject( true, $"CustomHolo_{idx}" );
		go.SetParent( _arenaRoot, false );
		go.NetworkMode = NetworkMode.Never;
		go.WorldPosition = new Vector3( h.X, h.Y, h.Z );
		go.LocalScale = new Vector3( 4.2f );

		var wp = go.AddComponent<WorldPanel>();
		wp.Billboard = TextRenderer.BillboardMode.Always;
		wp.PanelSize = new Vector2( 840f, 340f );
		wp.RenderScale = 1.0f;
		wp.Lighting = false;

		var holo = go.AddComponent<HoloSignPanel>();
		holo.Title = h.Title;
		holo.Subtitle = h.Subtitle;
		holo.AccentHex = string.IsNullOrWhiteSpace( h.AccentHex ) ? "#38bdf8" : h.AccentHex;
	}

	private void SpawnYamlBlock( string name, YamlBlock b )
	{
		var color = ParseHexColor( b.ColorHex, new Color( 0.24f, 0.30f, 0.42f, 1f ) );
		var scale = new Vector3( MathF.Max( 0.2f, b.SizeX / 50f ), MathF.Max( 0.2f, b.SizeY / 50f ), MathF.Max( 0.2f, b.SizeZ / 50f ) );
		var pos = new Vector3( b.X, b.Y, b.Z );
		var shape = (b.Shape ?? "box").Trim().ToLowerInvariant();

		var go = SpawnBox( name, pos, scale, color );
		if ( shape == "ramp" )
		{
			go.WorldRotation = new Angles( -22f, b.Yaw, 0f ).ToRotation();
		}
		else if ( shape == "sphere" )
		{
			go.WorldRotation = Rotation.FromYaw( b.Yaw );
			var mr = go.Components.Get<ModelRenderer>();
			if ( mr.IsValid() ) mr.Model = Model.Sphere;
		}
		else if ( shape == "light" )
		{
			go.WorldRotation = Rotation.FromYaw( b.Yaw );
			var mr = go.Components.Get<ModelRenderer>();
			if ( mr.IsValid() ) mr.Model = Model.Sphere;
			var pl = go.AddComponent<PointLight>();
			pl.LightColor = color;
			pl.Radius = 420f;
			pl.Shadows = false;
		}
		else if ( shape == "crate" )
		{
			go.WorldRotation = Rotation.FromYaw( b.Yaw );
			SpawnVisualBox( $"{name}_Trim", Vector3.Zero, new Vector3( 1.06f, 0.22f, 1.06f ), color * 0.65f, go );
		}
		else
		{
			go.WorldRotation = Rotation.FromYaw( b.Yaw );
		}
	}

	private void BuildCircleBorder( float radius, float height, Color tint )
	{
		const int segments = 24;
		var circumference = 2f * MathF.PI * radius;
		var segLen = (circumference / segments) * 1.08f;
		for ( var i = 0; i < segments; i++ )
		{
			var angle = (i / (float)segments) * MathF.PI * 2f;
			var pos = new Vector3( MathF.Cos( angle ) * radius, MathF.Sin( angle ) * radius, height * 0.45f );
			var wall = SpawnBox( $"BorderSeg_{i}", pos, new Vector3( 0.7f, segLen / 50f, height / 50f ), tint );
			wall.WorldRotation = Rotation.FromYaw( angle * (180f / MathF.PI) );
		}
	}

	private static Color ParseHexColor( string hex, Color fallback )
	{
		if ( string.IsNullOrWhiteSpace( hex ) ) return fallback;
		var h = hex.Trim().TrimStart( '#' );
		if ( h.Length != 6 ) return fallback;
		if ( int.TryParse( h.Substring( 0, 2 ), System.Globalization.NumberStyles.HexNumber, null, out var r )
			&& int.TryParse( h.Substring( 2, 2 ), System.Globalization.NumberStyles.HexNumber, null, out var g )
			&& int.TryParse( h.Substring( 4, 2 ), System.Globalization.NumberStyles.HexNumber, null, out var b ) )
		{
			return new Color( r / 255f, g / 255f, b / 255f, 1f );
		}
		return fallback;
	}

	private void SpawnSingleCoinSlot( int index, Vector3 pos, bool isDiamond )
	{
		var go = new GameObject( true, isDiamond ? $"Diamond_{index}" : $"Coin_{index}" );
		go.SetParent( _arenaRoot, false );
		go.NetworkMode = NetworkMode.Never;
		go.WorldPosition = pos + Vector3.Up * 34f;
		go.LocalScale = isDiamond ? new Vector3( 0.62f, 0.62f, 0.85f ) : new Vector3( 0.55f, 0.16f, 0.55f );

		var mr = go.AddComponent<ModelRenderer>();
		mr.Model = isDiamond ? Model.Cube : Model.Sphere;
		mr.MaterialOverride = _defaultMat;
		mr.Tint = isDiamond ? new Color( 0.18f, 0.92f, 1f, 1f ) : new Color( 1f, 0.84f, 0.12f, 1f );

		CoinSlots.Add( new ArenaCoinSlot
		{
			Index = index, Position = pos, IsDiamond = isDiamond,
			IsAvailable = true, Object = go, Renderer = mr
		} );
	}

	// =========================================================================
	// MAP 0: SIDETRON HUB PLAZA (Lobby + 4 Physical Voting Pads + Wardrobe + Practice)
	// =========================================================================
	private void BuildHubPlaza()
	{
		SpawnBox( "PlazaFloor", new Vector3( 0, 0, -25 ), new Vector3( 36, 36, 1 ), new Color( 0.12f, 0.16f, 0.26f, 1f ) );
		SpawnBox( "PlazaInnerDeck", new Vector3( 0, 0, -24 ), new Vector3( 14, 14, 1 ), new Color( 0.18f, 0.24f, 0.38f, 1f ) );
		BuildPerimeterWalls( 900f, 140f, new Color( 0.19f, 0.25f, 0.40f, 1f ) );

		// Neon Perimeter Trim Lights
		SpawnAccentLight( new Vector3( 0, 480, 180 ), new Color( 0.22f, 0.78f, 1f, 1f ), 900f );
		SpawnAccentLight( new Vector3( 0, -480, 180 ), new Color( 0.96f, 0.45f, 0.22f, 1f ), 900f );

		// Central Trophy Podium (1st / 2nd / 3rd)
		SpawnBox( "Podium1", new Vector3( 0, -60, 42 ), new Vector3( 3.2f, 3.2f, 1.68f ), new Color( 0.98f, 0.78f, 0.16f, 1f ) );
		SpawnBox( "Podium2", new Vector3( -160, -60, 26 ), new Vector3( 2.8f, 2.8f, 1.04f ), new Color( 0.80f, 0.85f, 0.92f, 1f ) );
		SpawnBox( "Podium3", new Vector3( 160, -60, 16 ), new Vector3( 2.8f, 2.8f, 0.64f ), new Color( 0.84f, 0.50f, 0.24f, 1f ) );

		// 4 PHYSICAL VOTING ZONE PADS along the North Plaza (Y = +480)
		var padXs = new[] { -480f, -160f, 160f, 480f };
		for ( var i = 0; i < 4; i++ )
		{
			var pos = new Vector3( padXs[i], 480f, 5f );
			var pad = SpawnBox( $"VotePad_{i}", pos, new Vector3( 4.0f, 4.0f, 0.22f ), new Color( 0.22f, 0.30f, 0.48f, 1f ) );
			var vp = pad.AddComponent<VotingZonePad>();
			vp.SlotIndex = i;
			vp.TriggerRadius = 105f;

			var pLight = pad.AddComponent<PointLight>();
			pLight.LightColor = Color.Cyan;
			pLight.Radius = 320f;
			pLight.Shadows = false;

			// Floating 3D WorldPanel signboard above each pad!
			SpawnVoteSign( $"VoteSign_{i}", pos + new Vector3( 0f, 95f, 105f ), i, isWardrobe: false );
		}

		// AVATAR WARDROBE PEDESTAL on the East Wing (X = +560, Y = -80)
		var wPos = new Vector3( 560f, -80f, 6f );
		var wPad = SpawnBox( "WardrobePad", wPos, new Vector3( 4.0f, 4.0f, 0.24f ), new Color( 0.98f, 0.78f, 0.16f, 1f ) );
		var wpComp = wPad.AddComponent<VotingZonePad>();
		wpComp.IsWardrobePad = true;
		wpComp.TriggerRadius = 110f;
		var wLight = wPad.AddComponent<PointLight>();
		wLight.LightColor = new Color( 1f, 0.82f, 0.18f, 1f );
		wLight.Radius = 380f;
		wLight.Shadows = false;
		SpawnVoteSign( "WardrobeSign", wPos + new Vector3( 95f, 0f, 105f ), 0, isWardrobe: true );

		// MINI LOBBY PARKOUR & JUMP PADS on West & South Wings
		SpawnJumpPad( "LobbyJumpW1", new Vector3( -580, -140, 6 ), 660f, 200f );
		SpawnJumpPad( "LobbyJumpS1", new Vector3( -260, -600, 6 ), 660f, 200f );
		SpawnJumpPad( "LobbyJumpS2", new Vector3( 260, -600, 6 ), 660f, 200f );

		var parkourTint = new Color( 0.24f, 0.80f, 0.64f, 1f );
		SpawnBox( "LobbyStep1", new Vector3( -580, 120, 70 ), new Vector3( 3.2f, 3.2f, 0.5f ), parkourTint );
		SpawnBox( "LobbyStep2", new Vector3( -420, -420, 130 ), new Vector3( 3.2f, 3.2f, 0.5f ), parkourTint );
		SpawnBox( "LobbyStep3", new Vector3( 0, -560, 185 ), new Vector3( 4.2f, 3.2f, 0.5f ), new Color( 0.98f, 0.62f, 0.18f, 1f ) );

		// 3 Floating Decorative Practice Targets along the South Wall
		for ( var i = 0; i < 3; i++ )
		{
			SpawnTargetPlate( i, new Vector3( -240f + i * 240f, -760f, 110f ), 85f, i * 1.4f );
		}

		AddRingSpawns( 12, 320f, 16f );
	}

	// =========================================================================
	// MAP 1: NEON COLOSSEUM (Multi-Tier Party & PvP Arena)
	// =========================================================================
	private void BuildNeonColosseum( MinigameId game )
	{
		SpawnBox( "ColosseumFloor", new Vector3( 0, 0, -25 ), new Vector3( 36, 36, 1 ), new Color( 0.14f, 0.17f, 0.25f, 1f ) );
		SpawnBox( "ColosseumCenterTile", new Vector3( 0, 0, -24 ), new Vector3( 12, 12, 1 ), new Color( 0.20f, 0.24f, 0.36f, 1f ) );
		BuildPerimeterWalls( 900f, 220f, new Color( 0.22f, 0.26f, 0.38f, 1f ) );

		// Center Dais + 4 Steps
		SpawnBox( "CenterDais", new Vector3( 0, 0, 40 ), new Vector3( 6, 6, 1.6f ), new Color( 0.95f, 0.52f, 0.16f, 1f ) );
		var stepTint = new Color( 0.80f, 0.38f, 0.14f, 1f );
		SpawnBox( "StepN", new Vector3( 0, 200, 20 ), new Vector3( 2.4f, 2, 0.8f ), stepTint );
		SpawnBox( "StepS", new Vector3( 0, -200, 20 ), new Vector3( 2.4f, 2, 0.8f ), stepTint );
		SpawnBox( "StepE", new Vector3( 200, 0, 20 ), new Vector3( 2, 2.4f, 0.8f ), stepTint );
		SpawnBox( "StepW", new Vector3( -200, 0, 20 ), new Vector3( 2, 2.4f, 0.8f ), stepTint );

		// 4 Cover Pillars with glowing neon bands
		var pillarTint = new Color( 0.24f, 0.44f, 0.78f, 1f );
		var bandTint = new Color( 0.16f, 0.90f, 0.98f, 1f );
		foreach ( var (px, py) in new[] { (420f, 420f), (-420f, 420f), (420f, -420f), (-420f, -420f) } )
		{
			SpawnBox( "Pillar", new Vector3( px, py, 105 ), new Vector3( 2.6f, 2.6f, 4.2f ), pillarTint );
			SpawnVisualBox( "NeonBand", new Vector3( px, py, 150 ), new Vector3( 2.8f, 2.8f, 0.28f ), bandTint );
		}

		// 4 Elevated Side Platforms + 4 Corner Jump Pads
		var platTint = new Color( 0.26f, 0.70f, 0.52f, 1f );
		SpawnBox( "PlatE", new Vector3( 660, 0, 60 ), new Vector3( 3.6f, 5.2f, 2.4f ), platTint );
		SpawnBox( "PlatW", new Vector3( -660, 0, 60 ), new Vector3( 3.6f, 5.2f, 2.4f ), platTint );
		SpawnBox( "PlatN", new Vector3( 0, 660, 60 ), new Vector3( 5.2f, 3.6f, 2.4f ), platTint );
		SpawnBox( "PlatS", new Vector3( 0, -660, 60 ), new Vector3( 5.2f, 3.6f, 2.4f ), platTint );

		SpawnJumpPad( "JumpNE", new Vector3( 680, 680, 6 ), 690f, 230f );
		SpawnJumpPad( "JumpNW", new Vector3( -680, 680, 6 ), 690f, 230f );
		SpawnJumpPad( "JumpSE", new Vector3( 680, -680, 6 ), 690f, 230f );
		SpawnJumpPad( "JumpSW", new Vector3( -680, -680, 6 ), 690f, 230f );

		SpawnAccentLight( new Vector3( 0, 0, 260 ), new Color( 1f, 0.72f, 0.3f, 1f ), 1100f );

		// Shared dynamic hooks for KOTH, Crown Chase, Coin Rush & Chaos Weapon Drops
		HillLocations.AddRange( new[]
		{
			new Vector3( 0, 0, 82 ),
			new Vector3( 0, 660, 122 ),
			new Vector3( 0, -660, 122 ),
			new Vector3( 660, 0, 122 ),
			new Vector3( -660, 0, 122 )
		} );
		SpawnHillAndCrownVisuals();

		if ( game == MinigameId.CoinRush || game == MinigameId.ChaosEvent )
			BuildStandardCoinSlots( elevatedZ: 120f );

		AddRingSpawns( 12, 500f, 16f );
	}

	// =========================================================================
	// MAP 2: SKYLINE TOWERS (Scharfschützen-Duell, Laser Tag, One in the Chamber)
	// =========================================================================
	private void BuildSkylineTowers( MinigameId game )
	{
		// Two facing elevated skyscraper rooftops across a dramatic abyss!
		var roofTint = new Color( 0.16f, 0.21f, 0.32f, 1f );
		var coverTint = new Color( 0.28f, 0.44f, 0.68f, 1f );
		var neonEdge = new Color( 0.14f, 0.88f, 1f, 1f );

		// West Rooftop (X = -560, 500x1200)
		SpawnBox( "RoofWest", new Vector3( -560, 0, -25 ), new Vector3( 10, 24, 1 ), roofTint );
		SpawnVisualBox( "EdgeWest", new Vector3( -310, 0, 4 ), new Vector3( 0.35f, 24, 0.16f ), neonEdge );

		// East Rooftop (X = +560, 500x1200)
		SpawnBox( "RoofEast", new Vector3( 560, 0, -25 ), new Vector3( 10, 24, 1 ), roofTint );
		SpawnVisualBox( "EdgeEast", new Vector3( 310, 0, 4 ), new Vector3( 0.35f, 24, 0.16f ), new Color( 0.98f, 0.36f, 0.56f, 1f ) );

		// Tactical waist-high & head-high cover walls on both rooftops
		foreach ( var side in new[] { -1f, 1f } )
		{
			var xFront = side * 380f;
			var xBack = side * 660f;
			SpawnBox( "CoverLow1", new Vector3( xFront, -320, 28 ), new Vector3( 1.2f, 4.2f, 1.1f ), coverTint );
			SpawnBox( "CoverLow2", new Vector3( xFront, 0, 38 ), new Vector3( 1.2f, 3.6f, 1.5f ), coverTint );
			SpawnBox( "CoverLow3", new Vector3( xFront, 320, 28 ), new Vector3( 1.2f, 4.2f, 1.1f ), coverTint );

			// Elevated sniper perch at the back of each roof
			SpawnBox( "SniperPerch", new Vector3( xBack, 0, 55 ), new Vector3( 3.2f, 6.0f, 2.2f ), new Color( 0.22f, 0.30f, 0.46f, 1f ) );
			SpawnJumpPad( "RoofPad", new Vector3( side * 560f, -460f, 6f ), 650f, 140f );
			SpawnJumpPad( "RoofPad2", new Vector3( side * 560f, 460f, 6f ), 650f, 140f );
		}

		// Central Narrow Risky Catwalk Bridge (connects rooftops for flankers in LaserTag/OITC)
		if ( game != MinigameId.SniperDuel )
		{
			SpawnBox( "CenterBridge", new Vector3( 0, 0, -15 ), new Vector3( 12.6f, 3.4f, 0.6f ), new Color( 0.30f, 0.36f, 0.50f, 1f ) );
			SpawnBox( "BridgeCover", new Vector3( 0, 0, 30 ), new Vector3( 1.4f, 2.2f, 1.2f ), coverTint );
		}
		else
		{
			// 4 Moving Golden Bonus Target Plates suspended over the chasm for Sniper Duel!
			SpawnTargetPlate( 0, new Vector3( 0, -240, 95 ), 180f, 0f );
			SpawnTargetPlate( 1, new Vector3( 0, 240, 140 ), 180f, 1.8f );
			SpawnTargetPlate( 2, new Vector3( 0, 0, 210 ), 260f, 3.1f );
			SpawnTargetPlate( 3, new Vector3( 0, 0, 65 ), 320f, 4.5f );
		}

		SpawnAccentLight( new Vector3( -540, 0, 260 ), neonEdge, 1100f );
		SpawnAccentLight( new Vector3( 540, 0, 260 ), new Color( 0.98f, 0.38f, 0.58f, 1f ), 1100f );

		// Alternating spawns on West and East rooftops facing across the chasm
		for ( var i = 0; i < 12; i++ )
		{
			var isWest = i % 2 == 0;
			var row = i / 2;
			var y = -380f + (row % 6) * 152f;
			var x = isWest ? -520f : 520f;
			var rot = isWest ? Rotation.Identity : new Angles( 0, 180, 0 ).ToRotation();
			SpawnPoints.Add( new Transform( new Vector3( x, y, 18f ), rot, 1f ) );
		}
	}

	// =========================================================================
	// MAP 3: PAINT GRID ARENA (Splat Paint 8x8, Color Panic 6x6, Tile Drop 3x5x5)
	// =========================================================================
	private void BuildPaintGridArena( MinigameId game, Random rng )
	{
		if ( game == MinigameId.TileDrop )
		{
			const int gridSize = 5;
			const float tileSize = 185f;
			const float spacing = 194f;
			var offset = (gridSize - 1) * spacing * 0.5f;
			var layerHeights = new[] { 460f, 230f, 0f };
			var layerColors = new[]
			{
				new Color( 0.16f, 0.84f, 0.94f, 1f ),
				new Color( 0.42f, 0.52f, 0.98f, 1f ),
				new Color( 0.78f, 0.34f, 0.92f, 1f )
			};

			var idx = 0;
			for ( var layer = 0; layer < layerHeights.Length; layer++ )
			{
				for ( var gx = 0; gx < gridSize; gx++ )
				{
					for ( var gy = 0; gy < gridSize; gy++ )
					{
						var x = gx * spacing - offset;
						var y = gy * spacing - offset;
						var z = layerHeights[layer];
						var go = SpawnBox( $"DropTile_{idx}", new Vector3( x, y, z - 12f ), new Vector3( tileSize / 50f, tileSize / 50f, 0.48f ), layerColors[layer] );
						DynamicTiles.Add( new ArenaTile
						{
							Index = idx++, ColorIndex = layer, LayerIndex = layer,
							Center = new Vector3( x, y, z ), HalfSize = tileSize * 0.5f,
							Object = go, Renderer = go.Components.Get<ModelRenderer>(), Collider = go.Components.Get<BoxCollider>(),
							BaseColor = layerColors[layer], IsActive = true
						} );
					}
				}
			}

			AddRingSpawns( 12, 320f, 478f );
			return;
		}

		if ( game == MinigameId.SplatPaint )
		{
			// 8x8 = 64 Paintable Neutral Floor Tiles enclosed by glowing neon walls!
			const int gridSize = 8;
			const float tileSize = 165f;
			const float spacing = 170f;
			var offset = (gridSize - 1) * spacing * 0.5f;
			var neutral = new Color( 0.84f, 0.87f, 0.92f, 1f );

			BuildPerimeterWalls( offset + tileSize * 0.5f + 16f, 160f, new Color( 0.18f, 0.22f, 0.34f, 1f ) );

			var idx = 0;
			for ( var gx = 0; gx < gridSize; gx++ )
			{
				for ( var gy = 0; gy < gridSize; gy++ )
				{
					var x = gx * spacing - offset;
					var y = gy * spacing - offset;
					var go = SpawnBox( $"PaintTile_{idx}", new Vector3( x, y, -15f ), new Vector3( tileSize / 50f, tileSize / 50f, 0.6f ), neutral );
					DynamicTiles.Add( new ArenaTile
					{
						Index = idx++, ColorIndex = -1, LayerIndex = 0,
						Center = new Vector3( x, y, 0f ), HalfSize = tileSize * 0.5f,
						Object = go, Renderer = go.Components.Get<ModelRenderer>(), Collider = go.Components.Get<BoxCollider>(),
						BaseColor = neutral, IsActive = true
					} );
				}
			}

			// 4 Low tactical cover blocks inside Splat arena
			var covTint = new Color( 0.24f, 0.28f, 0.40f, 1f );
			SpawnBox( "SplatCoverNE", new Vector3( 340, 340, 36 ), new Vector3( 2.0f, 2.0f, 1.4f ), covTint );
			SpawnBox( "SplatCoverNW", new Vector3( -340, 340, 36 ), new Vector3( 2.0f, 2.0f, 1.4f ), covTint );
			SpawnBox( "SplatCoverSE", new Vector3( 340, -340, 36 ), new Vector3( 2.0f, 2.0f, 1.4f ), covTint );
			SpawnBox( "SplatCoverSW", new Vector3( -340, -340, 36 ), new Vector3( 2.0f, 2.0f, 1.4f ), covTint );

			AddRingSpawns( 12, 460f, 18f );
			return;
		}

		// Default: Color Panic 6x6 colorful grid
		const int cpGrid = 6;
		const float cpTile = 200f;
		const float cpSpace = 206f;
		var cpOffset = (cpGrid - 1) * cpSpace * 0.5f;

		var bag = new List<int>( cpGrid * cpGrid );
		for ( var i = 0; i < cpGrid * cpGrid; i++ ) bag.Add( i % PanicPalette.Length );
		for ( var i = bag.Count - 1; i > 0; i-- )
		{
			var j = rng.Next( i + 1 );
			(bag[i], bag[j]) = (bag[j], bag[i]);
		}

		var cpIdx = 0;
		for ( var gx = 0; gx < cpGrid; gx++ )
		{
			for ( var gy = 0; gy < cpGrid; gy++ )
			{
				var cIdx = bag[cpIdx];
				var x = gx * cpSpace - cpOffset;
				var y = gy * cpSpace - cpOffset;
				var col = PanicPalette[cIdx];
				var go = SpawnBox( $"ColorTile_{cpIdx}", new Vector3( x, y, -15f ), new Vector3( cpTile / 50f, cpTile / 50f, 0.6f ), col );
				DynamicTiles.Add( new ArenaTile
				{
					Index = cpIdx++, ColorIndex = cIdx, LayerIndex = 0,
					Center = new Vector3( x, y, 0f ), HalfSize = cpTile * 0.5f,
					Object = go, Renderer = go.Components.Get<ModelRenderer>(), Collider = go.Components.Get<BoxCollider>(),
					BaseColor = col, IsActive = true
				} );
			}
		}

		AddRingSpawns( 12, 360f, 18f );
	}

	// =========================================================================
	// MAP 4: SHRINKING ISLAND (Shrinking LMS, Sumo Ring, Bumper Arena, Spinner Sweep)
	// =========================================================================
	private void BuildShrinkingIsland( MinigameId game )
	{
		if ( game == MinigameId.ShrinkingLMS )
		{
			// 5x5 Modular Grid classified into Inner Core (tier 0), Mid Ring (tier 1), Outer Ring (tier 2)
			const int grid = 5;
			const float tile = 210f;
			const float space = 216f;
			var offset = (grid - 1) * space * 0.5f;

			var idx = 0;
			for ( var gx = 0; gx < grid; gx++ )
			{
				for ( var gy = 0; gy < grid; gy++ )
				{
					var distRing = Math.Max( Math.Abs( gx - 2 ), Math.Abs( gy - 2 ) ); // 0 = center, 1 = mid, 2 = outer
					var col = distRing switch
					{
						0 => new Color( 0.98f, 0.80f, 0.16f, 1f ),
						1 => new Color( 0.26f, 0.62f, 0.94f, 1f ),
						_ => new Color( 0.86f, 0.24f, 0.52f, 1f )
					};
					var x = gx * space - offset;
					var y = gy * space - offset;
					var go = SpawnBox( $"ShrinkTile_{idx}", new Vector3( x, y, -15f ), new Vector3( tile / 50f, tile / 50f, 0.6f ), col );
					DynamicTiles.Add( new ArenaTile
					{
						Index = idx++, RingTier = distRing, LayerIndex = 0,
						Center = new Vector3( x, y, 0f ), HalfSize = tile * 0.5f,
						Object = go, Renderer = go.Components.Get<ModelRenderer>(), Collider = go.Components.Get<BoxCollider>(),
						BaseColor = col, IsActive = true
					} );
				}
			}

			AddRingSpawns( 12, 340f, 18f );
			return;
		}

		// Open suspended platform for Sumo Ring, Bumper Arena, Spinner Sweep
		var sizeScale = game == MinigameId.SpinnerSweep ? 24f : 20f;
		SpawnBox( "IslandMain", new Vector3( 0, 0, -25 ), new Vector3( sizeScale, sizeScale, 1 ), new Color( 0.18f, 0.15f, 0.28f, 1f ) );
		SpawnBox( "IslandInner", new Vector3( 0, 0, -24 ), new Vector3( sizeScale * 0.72f, sizeScale * 0.72f, 1 ), new Color( 0.26f, 0.20f, 0.40f, 1f ) );
		SpawnBox( "IslandCenter", new Vector3( 0, 0, -23 ), new Vector3( 5f, 5f, 1 ), new Color( 0.96f, 0.28f, 0.58f, 1f ) );

		if ( game == MinigameId.SpinnerSweep )
		{
			SpawnBox( "SpinnerHub", new Vector3( 0, 0, 75 ), new Vector3( 2.6f, 2.6f, 3.0f ), new Color( 0.94f, 0.24f, 0.42f, 1f ) );

			SpinnerPivotLow = new GameObject( true, "SpinnerPivotLow" );
			SpinnerPivotLow.SetParent( _arenaRoot, false );
			SpinnerPivotLow.NetworkMode = NetworkMode.Never;
			SpinnerPivotLow.WorldPosition = new Vector3( 0, 0, 24 );
			SpawnVisualBox( "LowBeam", Vector3.Zero, new Vector3( 24.5f, 0.55f, 0.42f ), new Color( 1f, 0.14f, 0.24f, 1f ), SpinnerPivotLow );

			SpinnerPivotHigh = new GameObject( false, "SpinnerPivotHigh" );
			SpinnerPivotHigh.SetParent( _arenaRoot, false );
			SpinnerPivotHigh.NetworkMode = NetworkMode.Never;
			SpinnerPivotHigh.WorldPosition = new Vector3( 0, 0, 26 );
			SpawnVisualBox( "SecondBeam", Vector3.Zero, new Vector3( 24.5f, 0.48f, 0.38f ), new Color( 1f, 0.58f, 0.12f, 1f ), SpinnerPivotHigh );

			AddRingSpawns( 12, 400f, 18f );
		}
		else
		{
			// Neon edge beacons for Sumo & Bumper Arena
			var edge = (sizeScale * 25f) - 24f;
			var warn = new Color( 0.98f, 0.34f, 0.56f, 1f );
			SpawnVisualBox( "WarnNE", new Vector3( edge, edge, 10 ), new Vector3( 0.9f, 0.9f, 0.4f ), warn );
			SpawnVisualBox( "WarnNW", new Vector3( -edge, edge, 10 ), new Vector3( 0.9f, 0.9f, 0.4f ), warn );
			SpawnVisualBox( "WarnSE", new Vector3( edge, -edge, 10 ), new Vector3( 0.9f, 0.9f, 0.4f ), warn );
			SpawnVisualBox( "WarnSW", new Vector3( -edge, -edge, 10 ), new Vector3( 0.9f, 0.9f, 0.4f ), warn );
			AddRingSpawns( 12, 300f, 18f );
		}
	}

	// =========================================================================
	// MAP 5: VOLCANO TOWER (Floor is Lava & Vertical Coin Rush)
	// =========================================================================
	private void BuildVolcanoTower( MinigameId game )
	{
		SpawnBox( "LavaBaseFloor", new Vector3( 0, 0, -25 ), new Vector3( 34, 34, 1 ), new Color( 0.18f, 0.14f, 0.14f, 1f ) );
		BuildPerimeterWalls( 850f, 650f, new Color( 0.22f, 0.16f, 0.18f, 1f ) );

		var t1 = new Color( 0.88f, 0.56f, 0.22f, 1f );
		SpawnBox( "Tier1_N", new Vector3( 0, 480, 50 ), new Vector3( 6, 4, 2 ), t1 );
		SpawnBox( "Tier1_S", new Vector3( 0, -480, 50 ), new Vector3( 6, 4, 2 ), t1 );
		SpawnBox( "Tier1_E", new Vector3( 480, 0, 50 ), new Vector3( 4, 6, 2 ), t1 );
		SpawnBox( "Tier1_W", new Vector3( -480, 0, 50 ), new Vector3( 4, 6, 2 ), t1 );

		SpawnJumpPad( "LavaPadNE", new Vector3( 620, 620, 6 ), 740f, 220f );
		SpawnJumpPad( "LavaPadNW", new Vector3( -620, 620, 6 ), 740f, 220f );
		SpawnJumpPad( "LavaPadSE", new Vector3( 620, -620, 6 ), 740f, 220f );
		SpawnJumpPad( "LavaPadSW", new Vector3( -620, -620, 6 ), 740f, 220f );

		var t2 = new Color( 0.94f, 0.72f, 0.18f, 1f );
		SpawnBox( "Tier2_NE", new Vector3( 360, 360, 205 ), new Vector3( 4.5f, 4.5f, 0.6f ), t2 );
		SpawnBox( "Tier2_NW", new Vector3( -360, 360, 205 ), new Vector3( 4.5f, 4.5f, 0.6f ), t2 );
		SpawnBox( "Tier2_SE", new Vector3( 360, -360, 205 ), new Vector3( 4.5f, 4.5f, 0.6f ), t2 );
		SpawnBox( "Tier2_SW", new Vector3( -360, -360, 205 ), new Vector3( 4.5f, 4.5f, 0.6f ), t2 );

		SpawnJumpPad( "LavaPadT2_N", new Vector3( 360, 360, 224 ), 740f, 180f );
		SpawnJumpPad( "LavaPadT2_S", new Vector3( -360, -360, 224 ), 740f, 180f );

		var t3 = new Color( 0.28f, 0.82f, 0.64f, 1f );
		SpawnBox( "Tier3_N", new Vector3( 0, 280, 345 ), new Vector3( 4, 3, 0.6f ), t3 );
		SpawnBox( "Tier3_S", new Vector3( 0, -280, 345 ), new Vector3( 4, 3, 0.6f ), t3 );
		SpawnBox( "Tier3_E", new Vector3( 280, 0, 345 ), new Vector3( 3, 4, 0.6f ), t3 );
		SpawnBox( "Tier3_W", new Vector3( -280, 0, 345 ), new Vector3( 3, 4, 0.6f ), t3 );

		SpawnJumpPad( "LavaPadT3_E", new Vector3( 280, 0, 364 ), 620f, 140f );
		SpawnJumpPad( "LavaPadT3_W", new Vector3( -280, 0, 364 ), 620f, 140f );

		SpawnBox( "Summit", new Vector3( 0, 0, 495 ), new Vector3( 5.5f, 5.5f, 0.6f ), new Color( 0.98f, 0.92f, 0.28f, 1f ) );

		if ( game == MinigameId.FloorIsLava )
		{
			LavaPlane = SpawnVisualBox( "RisingLava", new Vector3( 0, 0, -40 ), new Vector3( 35, 35, 0.4f ), new Color( 1f, 0.26f, 0.04f, 0.92f ) );
			var lavaLight = LavaPlane.AddComponent<PointLight>();
			lavaLight.LightColor = new Color( 1f, 0.32f, 0.05f, 1f );
			lavaLight.Radius = 1800f;
			lavaLight.Attenuation = 0.6f;
			lavaLight.Shadows = false;
		}
		else if ( game == MinigameId.CoinRush )
		{
			BuildStandardCoinSlots( elevatedZ: 222f );
		}

		AddRingSpawns( 12, 340f, 16f );
	}

	// =========================================================================
	// MAP 6: CYBER TRACK (Red Light, Green Light Sprint Boulevard)
	// =========================================================================
	private void BuildCyberTrack()
	{
		SpawnBox( "TrackFloor", new Vector3( 100, 0, -25 ), new Vector3( 48, 18, 1 ), new Color( 0.14f, 0.18f, 0.28f, 1f ) );

		var railTint = new Color( 0.22f, 0.26f, 0.40f, 1f );
		SpawnBox( "RailN", new Vector3( 100, 475, 65 ), new Vector3( 50, 1, 2.6f ), railTint );
		SpawnBox( "RailS", new Vector3( 100, -475, 65 ), new Vector3( 50, 1, 2.6f ), railTint );
		SpawnBox( "WallStart", new Vector3( -1125, 0, 65 ), new Vector3( 1, 18, 2.6f ), railTint );
		SpawnBox( "WallEnd", new Vector3( 1325, 0, 65 ), new Vector3( 1, 18, 2.6f ), railTint );

		SpawnBox( "StartStrip", new Vector3( -920, 0, -23.5f ), new Vector3( 1.2f, 17.5f, 1 ), new Color( 0.25f, 0.72f, 0.98f, 1f ) );
		SpawnBox( "FinishStrip", new Vector3( 1040, 0, -23.5f ), new Vector3( 6.0f, 17.5f, 1 ), new Color( 0.98f, 0.82f, 0.16f, 1f ) );

		// Overhead Neon Arches along the sprint boulevard
		var archTint = new Color( 0.20f, 0.82f, 0.96f, 1f );
		foreach ( var ax in new[] { -400f, 100f, 600f } )
		{
			SpawnVisualBox( "ArchBar", new Vector3( ax, 0, 260 ), new Vector3( 0.5f, 18.8f, 0.5f ), archTint );
		}

		var hurdleTint = new Color( 0.34f, 0.42f, 0.58f, 1f );
		SpawnBox( "Block1", new Vector3( -400, 180, 35 ), new Vector3( 1.6f, 3.2f, 1.4f ), hurdleTint );
		SpawnBox( "Block2", new Vector3( -400, -180, 35 ), new Vector3( 1.6f, 3.2f, 1.4f ), hurdleTint );
		SpawnBox( "Block3", new Vector3( 100, 0, 40 ), new Vector3( 1.8f, 4.2f, 1.6f ), hurdleTint );
		SpawnBox( "Block4", new Vector3( 560, 210, 35 ), new Vector3( 1.6f, 3.2f, 1.4f ), hurdleTint );
		SpawnBox( "Block5", new Vector3( 560, -210, 35 ), new Vector3( 1.6f, 3.2f, 1.4f ), hurdleTint );

		SpawnBox( "TrafficPost", new Vector3( 1250, 0, 180 ), new Vector3( 1.4f, 1.4f, 7.2f ), new Color( 0.14f, 0.14f, 0.18f, 1f ) );
		TrafficBulb = new GameObject( true, "TrafficBulb" );
		TrafficBulb.SetParent( _arenaRoot, false );
		TrafficBulb.NetworkMode = NetworkMode.Never;
		TrafficBulb.WorldPosition = new Vector3( 1220, 0, 360 );
		TrafficBulb.LocalScale = new Vector3( 2.6f );

		TrafficBulbRenderer = TrafficBulb.AddComponent<ModelRenderer>();
		TrafficBulbRenderer.Model = Model.Sphere;
		TrafficBulbRenderer.MaterialOverride = _defaultMat;
		TrafficBulbRenderer.Tint = Color.Green;

		TrafficBulbLight = TrafficBulb.AddComponent<PointLight>();
		TrafficBulbLight.LightColor = Color.Green;
		TrafficBulbLight.Radius = 2400f;
		TrafficBulbLight.Attenuation = 0.5f;
		TrafficBulbLight.Shadows = false;

		for ( var i = 0; i < 12; i++ )
		{
			var row = i / 6;
			var col = i % 6;
			SpawnPoints.Add( new Transform( new Vector3( -980f - row * 70f, -320f + col * 128f, 16f ), Rotation.Identity, 1f ) );
		}
	}

	// =========================================================================
	// MAP 7: BUNKER ARENA (Symmetrical CQB PvP: Laser Tag, OITC, Gun Game, Chaos)
	// =========================================================================
	private void BuildBunkerArena( MinigameId game )
	{
		SpawnBox( "BunkerFloor", new Vector3( 0, 0, -25 ), new Vector3( 32, 32, 1 ), new Color( 0.16f, 0.18f, 0.22f, 1f ) );
		BuildPerimeterWalls( 800f, 220f, new Color( 0.24f, 0.26f, 0.30f, 1f ) );

		// Central Crossfire Bridge + 2 Ramps/Steps
		SpawnBox( "MidBridge", new Vector3( 0, 0, 50 ), new Vector3( 5.5f, 5.5f, 2.0f ), new Color( 0.32f, 0.36f, 0.44f, 1f ) );
		SpawnBox( "MidStepN", new Vector3( 0, 185, 24 ), new Vector3( 3.0f, 2.0f, 0.96f ), new Color( 0.90f, 0.66f, 0.14f, 1f ) );
		SpawnBox( "MidStepS", new Vector3( 0, -185, 24 ), new Vector3( 3.0f, 2.0f, 0.96f ), new Color( 0.90f, 0.66f, 0.14f, 1f ) );

		// Symmetrical Tactical Cover Walls & Crates (clean sightlines + flanking)
		var crateTint = new Color( 0.34f, 0.40f, 0.48f, 1f );
		var stripeTint = new Color( 0.96f, 0.74f, 0.14f, 1f );
		foreach ( var (cx, cy) in new[] { (340f, 320f), (-340f, 320f), (340f, -320f), (-340f, -320f) } )
		{
			SpawnBox( "CoverWall", new Vector3( cx, cy, 55 ), new Vector3( 3.6f, 1.2f, 2.2f ), crateTint );
			SpawnVisualBox( "HazardStripe", new Vector3( cx, cy, 112 ), new Vector3( 3.6f, 1.2f, 0.16f ), stripeTint );
		}

		// Side Flank Cover Bunkers
		SpawnBox( "FlankE", new Vector3( 540, 0, 48 ), new Vector3( 1.6f, 5.2f, 1.9f ), crateTint );
		SpawnBox( "FlankW", new Vector3( -540, 0, 48 ), new Vector3( 1.6f, 5.2f, 1.9f ), crateTint );

		SpawnJumpPad( "BunkerPadNE", new Vector3( 620, 620, 6 ), 640f, 210f );
		SpawnJumpPad( "BunkerPadSW", new Vector3( -620, -620, 6 ), 640f, 210f );

		SpawnAccentLight( new Vector3( 0, 0, 240 ), new Color( 0.98f, 0.84f, 0.36f, 1f ), 1000f );
		SpawnAccentLight( new Vector3( 520, 0, 180 ), new Color( 0.22f, 0.76f, 1f, 1f ), 700f );
		SpawnAccentLight( new Vector3( -520, 0, 180 ), new Color( 0.98f, 0.32f, 0.56f, 1f ), 700f );

		HillLocations.AddRange( new[]
		{
			new Vector3( 0, 0, 102 ),
			new Vector3( 480, 480, 4 ),
			new Vector3( -480, 480, 4 ),
			new Vector3( 480, -480, 4 ),
			new Vector3( -480, -480, 4 )
		} );
		SpawnHillAndCrownVisuals();

		if ( game == MinigameId.ChaosEvent )
			BuildStandardCoinSlots( elevatedZ: 105f );

		AddRingSpawns( 12, 560f, 16f );
	}

	// =========================================================================
	// SHARED SUB-BUILDERS & HELPERS
	// =========================================================================

	private void SpawnHillAndCrownVisuals()
	{
		HillMarker = new GameObject( false, "HillZoneMarker" );
		HillMarker.SetParent( _arenaRoot, false );
		HillMarker.NetworkMode = NetworkMode.Never;
		SpawnVisualBox( "ZoneDisc", new Vector3( 0, 0, 4 ), new Vector3( 5.2f, 5.2f, 0.12f ), new Color( 1f, 0.82f, 0.12f, 0.72f ), HillMarker );
		SpawnVisualBox( "ZoneBeam", new Vector3( 0, 0, 160 ), new Vector3( 0.45f, 0.45f, 6.4f ), new Color( 1f, 0.88f, 0.25f, 0.35f ), HillMarker );
		var hLight = HillMarker.AddComponent<PointLight>();
		hLight.LightColor = new Color( 1f, 0.82f, 0.15f, 1f );
		hLight.Radius = 600f;
		hLight.Shadows = false;

		CrownPickup = new GameObject( false, "CrownPickup" );
		CrownPickup.SetParent( _arenaRoot, false );
		CrownPickup.NetworkMode = NetworkMode.Never;
		SpawnVisualBox( "CrownBase", Vector3.Zero, new Vector3( 0.75f, 0.75f, 0.45f ), new Color( 1f, 0.86f, 0.14f, 1f ), CrownPickup );
		var cLight = CrownPickup.AddComponent<PointLight>();
		cLight.LightColor = new Color( 1f, 0.86f, 0.16f, 1f );
		cLight.Radius = 420f;
		cLight.Shadows = false;
	}

	private void BuildStandardCoinSlots( float elevatedZ )
	{
		var slotDefs = new (Vector3 pos, bool diamond)[]
		{
			(new Vector3( 0, 0, elevatedZ ), true),
			(new Vector3( 0, 620, elevatedZ ), true),
			(new Vector3( 0, -620, elevatedZ ), true),
			(new Vector3( 620, 0, elevatedZ ), true),
			(new Vector3( -620, 0, elevatedZ ), true),
			(new Vector3( 300, 300, 0 ), false),
			(new Vector3( -300, 300, 0 ), false),
			(new Vector3( 300, -300, 0 ), false),
			(new Vector3( -300, -300, 0 ), false),
			(new Vector3( 0, 300, 0 ), false),
			(new Vector3( 0, -300, 0 ), false),
			(new Vector3( 300, 0, 0 ), false),
			(new Vector3( -300, 0, 0 ), false),
			(new Vector3( 620, 320, 0 ), false),
			(new Vector3( -620, 320, 0 ), false),
			(new Vector3( 620, -320, 0 ), false),
			(new Vector3( -620, -320, 0 ), false),
			(new Vector3( 0, 740, 0 ), false)
		};

		for ( var i = 0; i < slotDefs.Length; i++ )
		{
			var (pos, isDiamond) = slotDefs[i];
			var go = new GameObject( true, isDiamond ? $"Diamond_{i}" : $"Coin_{i}" );
			go.SetParent( _arenaRoot, false );
			go.NetworkMode = NetworkMode.Never;
			go.WorldPosition = pos + Vector3.Up * 34f;
			go.LocalScale = isDiamond ? new Vector3( 0.62f, 0.62f, 0.85f ) : new Vector3( 0.55f, 0.16f, 0.55f );

			var mr = go.AddComponent<ModelRenderer>();
			mr.Model = isDiamond ? Model.Cube : Model.Sphere;
			mr.MaterialOverride = _defaultMat;
			mr.Tint = isDiamond ? new Color( 0.18f, 0.92f, 1f, 1f ) : new Color( 1f, 0.84f, 0.12f, 1f );

			CoinSlots.Add( new ArenaCoinSlot
			{
				Index = i, Position = pos, IsDiamond = isDiamond,
				IsAvailable = true, Object = go, Renderer = mr
			} );
		}
	}

	private void SpawnTargetPlate( int index, Vector3 pos, float swayY, float phaseOffset )
	{
		var go = new GameObject( true, $"TargetPlate_{index}" );
		go.SetParent( _arenaRoot, false );
		go.NetworkMode = NetworkMode.Never;
		go.WorldPosition = pos;
		go.LocalScale = new Vector3( 0.35f, 1.6f, 1.6f );

		var mr = go.AddComponent<ModelRenderer>();
		mr.Model = Model.Cube;
		mr.MaterialOverride = _defaultMat;
		mr.Tint = new Color( 1f, 0.84f, 0.14f, 1f );

		var light = go.AddComponent<PointLight>();
		light.LightColor = new Color( 1f, 0.84f, 0.18f, 1f );
		light.Radius = 240f;
		light.Shadows = false;

		TargetPlates.Add( new ArenaTargetPlate
		{
			Index = index, BasePosition = pos, MoveAxisY = swayY, PhaseOffset = phaseOffset,
			IsActive = true, Object = go, Renderer = mr
		} );
	}

	private void SpawnVoteSign( string name, Vector3 pos, int slotIndex, bool isWardrobe )
	{
		var go = new GameObject( true, name );
		go.SetParent( _arenaRoot, false );
		go.NetworkMode = NetworkMode.Never;
		go.WorldPosition = pos;
		go.LocalScale = new Vector3( 4.5f );

		var wp = go.AddComponent<WorldPanel>();
		wp.Billboard = TextRenderer.BillboardMode.Always;
		wp.PanelSize = new Vector2( 740f, 380f );
		wp.RenderScale = 1.0f;
		wp.Lighting = false;

		var sign = go.AddComponent<VotePadSign>();
		sign.SlotIndex = slotIndex;
		sign.IsWardrobe = isWardrobe;
	}

	private void SpawnAccentLight( Vector3 pos, Color color, float radius )
	{
		var go = new GameObject( true, "AccentLight" );
		go.SetParent( _arenaRoot, false );
		go.NetworkMode = NetworkMode.Never;
		go.WorldPosition = pos;
		var l = go.AddComponent<PointLight>();
		l.LightColor = color;
		l.Radius = radius;
		l.Attenuation = 0.9f;
		l.Shadows = false;
	}

	private void BuildPerimeterWalls( float halfExtent, float height, Color tint )
	{
		var lengthScale = (halfExtent * 2f + 50f) / 50f;
		var heightScale = height / 50f;
		var z = height * 0.5f;

		SpawnBox( "WallN", new Vector3( 0, halfExtent + 25f, z ), new Vector3( lengthScale, 1, heightScale ), tint );
		SpawnBox( "WallS", new Vector3( 0, -(halfExtent + 25f), z ), new Vector3( lengthScale, 1, heightScale ), tint );
		SpawnBox( "WallE", new Vector3( halfExtent + 25f, 0, z ), new Vector3( 1, lengthScale - 1f, heightScale ), tint );
		SpawnBox( "WallW", new Vector3( -(halfExtent + 25f), 0, z ), new Vector3( 1, lengthScale - 1f, heightScale ), tint );
	}

	private GameObject SpawnBox( string name, Vector3 pos, Vector3 scale, Color tint )
	{
		var go = new GameObject( true, name );
		go.SetParent( _arenaRoot, false );
		go.NetworkMode = NetworkMode.Never;
		go.Tags.Add( "solid" );
		go.WorldPosition = pos;
		go.LocalScale = scale;

		var mr = go.AddComponent<ModelRenderer>();
		mr.Model = Model.Cube;
		mr.MaterialOverride = _defaultMat;
		mr.Tint = tint;

		var col = go.AddComponent<BoxCollider>();
		col.Scale = new Vector3( 50f, 50f, 50f );
		col.Static = true;

		return go;
	}

	private GameObject SpawnVisualBox( string name, Vector3 localPos, Vector3 scale, Color tint, GameObject parent = null )
	{
		var go = new GameObject( true, name );
		go.SetParent( parent ?? _arenaRoot, false );
		go.NetworkMode = NetworkMode.Never;
		go.LocalPosition = localPos;
		go.LocalScale = scale;

		var mr = go.AddComponent<ModelRenderer>();
		mr.Model = Model.Cube;
		mr.MaterialOverride = _defaultMat;
		mr.Tint = tint;

		return go;
	}

	private void SpawnJumpPad( string name, Vector3 pos, float launchSpeed, float forwardBoost )
	{
		var go = SpawnBox( name, pos, new Vector3( 2.2f, 2.2f, 0.24f ), new Color( 0.1f, 0.92f, 0.96f, 1f ) );
		var pad = go.AddComponent<HubJumpPad>();
		pad.LaunchSpeed = launchSpeed;
		pad.ForwardBoost = forwardBoost;
	}

	private void AddRingSpawns( int count, float radius, float z )
	{
		for ( var i = 0; i < count; i++ )
		{
			var angle = (i / (float)count) * MathF.PI * 2f;
			var pos = new Vector3( MathF.Cos( angle ) * radius, MathF.Sin( angle ) * radius, z );
			var rot = Rotation.LookAt( (-pos).WithZ( 0f ).Normal, Vector3.Up );
			SpawnPoints.Add( new Transform( pos, rot, 1f ) );
		}
	}

	public Transform GetSpawnTransform( int index )
	{
		if ( SpawnPoints.Count > 0 )
			return SpawnPoints[Math.Abs( index ) % SpawnPoints.Count];

		return new Transform( new Vector3( 0, 0, 24 ), Rotation.Identity, 1f );
	}
}
