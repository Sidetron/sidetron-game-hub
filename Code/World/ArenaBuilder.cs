namespace SidetronGameHub;

/// <summary>
/// Represents a single interactive floor tile in Color Panic or Tile Drop.
/// </summary>
public sealed class ArenaTile
{
	public int Index { get; init; }
	public int ColorIndex { get; set; }
	public int LayerIndex { get; init; }
	public Vector3 Center { get; init; }
	public float HalfSize { get; init; }
	public GameObject Object { get; init; }
	public ModelRenderer Renderer { get; init; }
	public BoxCollider Collider { get; init; }
	public Color BaseColor { get; set; }
	public bool IsActive { get; set; } = true;
	public bool IsCrumbling { get; set; }
	public TimeUntil CrumbleTimer { get; set; }
}

/// <summary>
/// Represents a collectible Gold Coin or Diamond slot in Coin Rush.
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
/// Deterministically builds the Hub Plaza or any of the 10 distinct minigame arenas
/// locally on host and every client using built-in s&box core assets.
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
	public int BuiltRevision { get; private set; } = -1;

	public List<Transform> SpawnPoints { get; } = new();
	public List<ArenaTile> DynamicTiles { get; } = new();
	public List<ArenaCoinSlot> CoinSlots { get; } = new();
	public List<Vector3> HillLocations { get; } = new();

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

		// Hide static editor preview floor once live dynamic arena takes over
		var preview = Scene.Children.FirstOrDefault( c => c.Name == "EditorPreviewPlatform" );
		if ( preview.IsValid() )
			preview.Enabled = false;
	}

	protected override void OnUpdate()
	{
		if ( Scene.IsEditor )
			return;

		var gm = GameHubManager.Instance;
		if ( !gm.IsValid() )
			return;

		if ( BuiltGame != gm.ActiveArenaGame || BuiltRevision != gm.ArenaRevision )
		{
			RebuildArena( gm.ActiveArenaGame, gm.ArenaSeed, gm.ArenaRevision );
		}

		UpdateDynamicVisuals( gm );
	}

	public void RebuildArena( MinigameId game, int seed, int revision )
	{
		BuiltGame = game;
		BuiltRevision = revision;

		if ( _arenaRoot.IsValid() )
			_arenaRoot.Destroy();

		SpawnPoints.Clear();
		DynamicTiles.Clear();
		CoinSlots.Clear();
		HillLocations.Clear();
		LavaPlane = null;
		TrafficBulb = null;
		TrafficBulbRenderer = null;
		TrafficBulbLight = null;
		HillMarker = null;
		CrownPickup = null;
		SpinnerPivotLow = null;
		SpinnerPivotHigh = null;

		_arenaRoot = new GameObject( true, $"DynamicArena_{game}" );
		_arenaRoot.NetworkMode = NetworkMode.Never;

		var rng = new Random( seed == 0 ? 1337 : seed );

		switch ( game )
		{
			case MinigameId.BombTag:
				BuildBombTagArena();
				break;
			case MinigameId.FloorIsLava:
				BuildFloorIsLavaArena();
				break;
			case MinigameId.ColorPanic:
				BuildColorPanicArena( rng );
				break;
			case MinigameId.TileDrop:
				BuildTileDropArena();
				break;
			case MinigameId.RedLightGreenLight:
				BuildRedLightArena();
				break;
			case MinigameId.KingOfTheHill:
				BuildKothArena();
				break;
			case MinigameId.CrownChase:
				BuildCrownChaseArena();
				break;
			case MinigameId.SumoRing:
				BuildSumoRingArena();
				break;
			case MinigameId.CoinRush:
				BuildCoinRushArena();
				break;
			case MinigameId.SpinnerSweep:
				BuildSpinnerSweepArena();
				break;
			default:
				BuildLobbyPlaza();
				break;
		}
	}

	private void UpdateDynamicVisuals( GameHubManager gm )
	{
		// 1. Floor is Lava: rising glowing lava plane + ambient embers
		if ( LavaPlane.IsValid() )
		{
			LavaPlane.WorldPosition = new Vector3( 0f, 0f, gm.LavaHeight - 10f );
			if ( gm.Phase == HubPhase.RoundPlaying && Random.Shared.Float( 0f, 1f ) < Time.Delta * 14f )
			{
				var rx = Random.Shared.Float( -720f, 720f );
				var ry = Random.Shared.Float( -720f, 720f );
				HubVfx.SpawnFloatingSpark( Scene, new Vector3( rx, ry, gm.LavaHeight + 8f ), new Color( 1f, 0.45f, 0.08f, 1f ), 140f );
			}
		}

		// 2. Red Light, Green Light: giant traffic light beacon
		if ( TrafficBulbRenderer.IsValid() && TrafficBulbLight.IsValid() )
		{
			var color = gm.TrafficLightState switch
			{
				1 => new Color( 0.98f, 0.80f, 0.10f, 1f ), // Yellow
				2 => new Color( 0.98f, 0.14f, 0.14f, 1f ), // Red
				_ => new Color( 0.15f, 0.96f, 0.36f, 1f )  // Green
			};
			TrafficBulbRenderer.Tint = color;
			TrafficBulbLight.LightColor = color;
		}

		// 3. King of the Hill: pulsing capture zone
		if ( HillMarker.IsValid() )
		{
			HillMarker.WorldPosition = gm.ObjectivePosition;
			var pulse = 1f + MathF.Sin( Time.Now * 5f ) * 0.04f;
			HillMarker.LocalScale = new Vector3( pulse, pulse, 1f );
		}

		// 4. Crown Chase: spinning crown pickup when nobody holds it
		if ( CrownPickup.IsValid() )
		{
			var unheld = gm.ObjectiveHolderId == Guid.Empty && gm.Phase == HubPhase.RoundPlaying;
			CrownPickup.Enabled = unheld;
			if ( unheld )
			{
				CrownPickup.WorldPosition = gm.ObjectivePosition + Vector3.Up * (42f + MathF.Sin( Time.Now * 4f ) * 10f);
				CrownPickup.WorldRotation = new Angles( 0f, Time.Now * 120f, 0f ).ToRotation();
			}
		}

		// 5. Coin Rush: animate available coins & diamonds
		foreach ( var slot in CoinSlots )
		{
			if ( !slot.Object.IsValid() )
				continue;

			slot.Object.Enabled = slot.IsAvailable;
			if ( slot.IsAvailable )
			{
				var bob = MathF.Sin( Time.Now * 4.5f + slot.Index ) * 8f;
				slot.Object.WorldPosition = slot.Position + Vector3.Up * (34f + bob);
				slot.Object.WorldRotation = new Angles( 0f, Time.Now * 140f + slot.Index * 30f, 0f ).ToRotation();
			}
		}

		// 6. Spinner Sweep: rotate sweeper beams
		if ( SpinnerPivotLow.IsValid() )
		{
			SpinnerPivotLow.WorldRotation = new Angles( 0f, gm.SpinnerAngle, 0f ).ToRotation();
		}

		if ( SpinnerPivotHigh.IsValid() )
		{
			SpinnerPivotHigh.Enabled = gm.SpinnerSpeed >= 105f;
			SpinnerPivotHigh.WorldRotation = new Angles( 0f, -gm.SpinnerAngle * 0.72f + 90f, 0f ).ToRotation();
		}
	}

	public void ApplyTileState( int index, bool active, bool crumbling )
	{
		if ( index < 0 || index >= DynamicTiles.Count )
			return;

		var tile = DynamicTiles[index];
		tile.IsActive = active;
		tile.IsCrumbling = crumbling;

		if ( tile.Object.IsValid() )
		{
			tile.Object.Enabled = active;
		}

		if ( tile.Renderer.IsValid() )
		{
			tile.Renderer.Tint = crumbling
				? new Color( 1f, 0.25f, 0.1f, 1f )
				: tile.BaseColor;
		}
	}

	public void SetCoinSlotAvailable( int index, bool available )
	{
		if ( index < 0 || index >= CoinSlots.Count )
			return;

		CoinSlots[index].IsAvailable = available;
	}

	// =========================================================================
	// ARENA BUILDERS (Hub Plaza + 10 Distinct Minigames)
	// =========================================================================

	private void BuildLobbyPlaza()
	{
		// Main Lobby Plaza Floor
		SpawnBox( "LobbyFloor", new Vector3( 0, 0, -25 ), new Vector3( 32, 32, 1 ), new Color( 0.13f, 0.17f, 0.27f, 1f ) );
		SpawnBox( "LobbyCenterAccent", new Vector3( 0, 0, -24 ), new Vector3( 12, 12, 1 ), new Color( 0.19f, 0.26f, 0.42f, 1f ) );

		// Low perimeter neon curbs
		var wallTint = new Color( 0.2f, 0.28f, 0.46f, 1f );
		SpawnBox( "WallN", new Vector3( 0, 825, 65 ), new Vector3( 34, 1, 2.6f ), wallTint );
		SpawnBox( "WallS", new Vector3( 0, -825, 65 ), new Vector3( 34, 1, 2.6f ), wallTint );
		SpawnBox( "WallE", new Vector3( 825, 0, 65 ), new Vector3( 1, 32, 2.6f ), wallTint );
		SpawnBox( "WallW", new Vector3( -825, 0, 65 ), new Vector3( 1, 32, 2.6f ), wallTint );

		// Central Sidetron Podium (1st / 2nd / 3rd steps)
		SpawnBox( "Podium1st", new Vector3( 0, 0, 40 ), new Vector3( 3.2f, 3.2f, 1.6f ), new Color( 0.98f, 0.78f, 0.16f, 1f ) );
		SpawnBox( "Podium2nd", new Vector3( -160, 0, 26 ), new Vector3( 2.8f, 2.8f, 1.04f ), new Color( 0.78f, 0.83f, 0.90f, 1f ) );
		SpawnBox( "Podium3rd", new Vector3( 160, 0, 16 ), new Vector3( 2.8f, 2.8f, 0.64f ), new Color( 0.82f, 0.50f, 0.24f, 1f ) );

		// 4 Fun Lobby Jump Pads + Decorative Neon Pillars
		var corners = new (float x, float y, Color c)[]
		{
			(560, 560, new Color( 0.22f, 0.75f, 0.98f, 1f )),
			(-560, 560, new Color( 0.66f, 0.34f, 0.96f, 1f )),
			(560, -560, new Color( 0.98f, 0.44f, 0.22f, 1f )),
			(-560, -560, new Color( 0.22f, 0.88f, 0.52f, 1f ))
		};

		foreach ( var (x, y, c) in corners )
		{
			SpawnBox( "LobbyTower", new Vector3( x * 1.2f, y * 1.2f, 140 ), new Vector3( 2.2f, 2.2f, 5.6f ), c );
			SpawnJumpPad( "LobbyJumpPad", new Vector3( x * 0.85f, y * 0.85f, 6 ), 660f, 200f );
		}

		AddRingSpawns( 12, 380f, 16f );
	}

	private void BuildBombTagArena()
	{
		SpawnBox( "Floor", new Vector3( 0, 0, -25 ), new Vector3( 36, 36, 1 ), new Color( 0.15f, 0.18f, 0.26f, 1f ) );
		BuildPerimeterWalls( 900f, 200f, new Color( 0.24f, 0.28f, 0.38f, 1f ) );

		// Center Dais + 4 Steps
		SpawnBox( "CenterDais", new Vector3( 0, 0, 40 ), new Vector3( 6, 6, 1.6f ), new Color( 0.95f, 0.52f, 0.16f, 1f ) );
		var stepTint = new Color( 0.82f, 0.40f, 0.14f, 1f );
		SpawnBox( "StepN", new Vector3( 0, 200, 20 ), new Vector3( 2.4f, 2, 0.8f ), stepTint );
		SpawnBox( "StepS", new Vector3( 0, -200, 20 ), new Vector3( 2.4f, 2, 0.8f ), stepTint );
		SpawnBox( "StepE", new Vector3( 200, 0, 20 ), new Vector3( 2, 2.4f, 0.8f ), stepTint );
		SpawnBox( "StepW", new Vector3( -200, 0, 20 ), new Vector3( 2, 2.4f, 0.8f ), stepTint );

		// 4 Cover Pillars
		var pillarTint = new Color( 0.26f, 0.48f, 0.80f, 1f );
		SpawnBox( "PillarNE", new Vector3( 420, 420, 100 ), new Vector3( 2.5f, 2.5f, 4 ), pillarTint );
		SpawnBox( "PillarNW", new Vector3( -420, 420, 100 ), new Vector3( 2.5f, 2.5f, 4 ), pillarTint );
		SpawnBox( "PillarSE", new Vector3( 420, -420, 100 ), new Vector3( 2.5f, 2.5f, 4 ), pillarTint );
		SpawnBox( "PillarSW", new Vector3( -420, -420, 100 ), new Vector3( 2.5f, 2.5f, 4 ), pillarTint );

		// 4 Side Platforms + 4 Corner Jump Pads
		var platTint = new Color( 0.28f, 0.72f, 0.52f, 1f );
		SpawnBox( "PlatE", new Vector3( 660, 0, 60 ), new Vector3( 3.5f, 5, 2.4f ), platTint );
		SpawnBox( "PlatW", new Vector3( -660, 0, 60 ), new Vector3( 3.5f, 5, 2.4f ), platTint );
		SpawnBox( "PlatN", new Vector3( 0, 660, 60 ), new Vector3( 5, 3.5f, 2.4f ), platTint );
		SpawnBox( "PlatS", new Vector3( 0, -660, 60 ), new Vector3( 5, 3.5f, 2.4f ), platTint );

		SpawnJumpPad( "JumpNE", new Vector3( 680, 680, 6 ), 680f, 240f );
		SpawnJumpPad( "JumpNW", new Vector3( -680, 680, 6 ), 680f, 240f );
		SpawnJumpPad( "JumpSE", new Vector3( 680, -680, 6 ), 680f, 240f );
		SpawnJumpPad( "JumpSW", new Vector3( -680, -680, 6 ), 680f, 240f );

		AddRingSpawns( 12, 500f, 16f );
	}

	private void BuildFloorIsLavaArena()
	{
		// Base floor (gets submerged first)
		SpawnBox( "LavaBaseFloor", new Vector3( 0, 0, -25 ), new Vector3( 34, 34, 1 ), new Color( 0.18f, 0.14f, 0.14f, 1f ) );
		BuildPerimeterWalls( 850f, 650f, new Color( 0.22f, 0.16f, 0.18f, 1f ) );

		// Tier 1 Platforms (Z = 80..110)
		var t1 = new Color( 0.88f, 0.56f, 0.22f, 1f );
		SpawnBox( "Tier1_N", new Vector3( 0, 480, 50 ), new Vector3( 6, 4, 2 ), t1 );
		SpawnBox( "Tier1_S", new Vector3( 0, -480, 50 ), new Vector3( 6, 4, 2 ), t1 );
		SpawnBox( "Tier1_E", new Vector3( 480, 0, 50 ), new Vector3( 4, 6, 2 ), t1 );
		SpawnBox( "Tier1_W", new Vector3( -480, 0, 50 ), new Vector3( 4, 6, 2 ), t1 );

		// Corner Jump Pads on base floor to launch to Tier 2
		SpawnJumpPad( "LavaPadNE", new Vector3( 620, 620, 6 ), 740f, 220f );
		SpawnJumpPad( "LavaPadNW", new Vector3( -620, 620, 6 ), 740f, 220f );
		SpawnJumpPad( "LavaPadSE", new Vector3( 620, -620, 6 ), 740f, 220f );
		SpawnJumpPad( "LavaPadSW", new Vector3( -620, -620, 6 ), 740f, 220f );

		// Tier 2 Platforms (top at Z = 220)
		var t2 = new Color( 0.94f, 0.72f, 0.18f, 1f );
		SpawnBox( "Tier2_NE", new Vector3( 360, 360, 205 ), new Vector3( 4.5f, 4.5f, 0.6f ), t2 );
		SpawnBox( "Tier2_NW", new Vector3( -360, 360, 205 ), new Vector3( 4.5f, 4.5f, 0.6f ), t2 );
		SpawnBox( "Tier2_SE", new Vector3( 360, -360, 205 ), new Vector3( 4.5f, 4.5f, 0.6f ), t2 );
		SpawnBox( "Tier2_SW", new Vector3( -360, -360, 205 ), new Vector3( 4.5f, 4.5f, 0.6f ), t2 );

		// Tier 2 Jump Pads up to Tier 3 / Summit
		SpawnJumpPad( "LavaPadT2_N", new Vector3( 360, 360, 224 ), 740f, 180f );
		SpawnJumpPad( "LavaPadT2_S", new Vector3( -360, -360, 224 ), 740f, 180f );

		// Tier 3 Floating Stepping Platforms (top at Z = 360)
		var t3 = new Color( 0.28f, 0.82f, 0.64f, 1f );
		SpawnBox( "Tier3_N", new Vector3( 0, 280, 345 ), new Vector3( 4, 3, 0.6f ), t3 );
		SpawnBox( "Tier3_S", new Vector3( 0, -280, 345 ), new Vector3( 4, 3, 0.6f ), t3 );
		SpawnBox( "Tier3_E", new Vector3( 280, 0, 345 ), new Vector3( 3, 4, 0.6f ), t3 );
		SpawnBox( "Tier3_W", new Vector3( -280, 0, 345 ), new Vector3( 3, 4, 0.6f ), t3 );

		// Tier 3 Jump Pads to Summit
		SpawnJumpPad( "LavaPadT3_E", new Vector3( 280, 0, 364 ), 620f, 140f );
		SpawnJumpPad( "LavaPadT3_W", new Vector3( -280, 0, 364 ), 620f, 140f );

		// Summit Platform (top at Z = 510)
		SpawnBox( "Summit", new Vector3( 0, 0, 495 ), new Vector3( 5.5f, 5.5f, 0.6f ), new Color( 0.98f, 0.92f, 0.28f, 1f ) );

		// Rising Lava Visual Sheet (no collider — damage checked by Z height)
		LavaPlane = SpawnVisualBox( "RisingLava", new Vector3( 0, 0, -40 ), new Vector3( 35, 35, 0.4f ), new Color( 1f, 0.26f, 0.04f, 0.92f ) );
		var lavaLight = LavaPlane.AddComponent<PointLight>();
		lavaLight.LightColor = new Color( 1f, 0.32f, 0.05f, 1f );
		lavaLight.Radius = 1800f;
		lavaLight.Attenuation = 0.6f;
		lavaLight.Shadows = false;

		AddRingSpawns( 12, 340f, 16f );
	}

	private void BuildColorPanicArena( Random rng )
	{
		// 6x6 Grid of giant colorful tiles (each 200x200, spacing 206)
		const int gridSize = 6;
		const float tileSize = 200f;
		const float spacing = 206f;
		var offset = (gridSize - 1) * spacing * 0.5f;

		// Ensure all 6 colors appear evenly (6 tiles of each color shuffled)
		var colorBag = new List<int>( gridSize * gridSize );
		for ( var i = 0; i < gridSize * gridSize; i++ )
			colorBag.Add( i % PanicPalette.Length );

		for ( var i = colorBag.Count - 1; i > 0; i-- )
		{
			var j = rng.Next( i + 1 );
			(colorBag[i], colorBag[j]) = (colorBag[j], colorBag[i]);
		}

		var idx = 0;
		for ( var gx = 0; gx < gridSize; gx++ )
		{
			for ( var gy = 0; gy < gridSize; gy++ )
			{
				var colorIdx = colorBag[idx];
				var x = gx * spacing - offset;
				var y = gy * spacing - offset;
				var tileColor = PanicPalette[colorIdx];

				var go = SpawnBox( $"ColorTile_{idx}", new Vector3( x, y, -15 ), new Vector3( tileSize / 50f, tileSize / 50f, 0.6f ), tileColor );
				DynamicTiles.Add( new ArenaTile
				{
					Index = idx,
					ColorIndex = colorIdx,
					LayerIndex = 0,
					Center = new Vector3( x, y, 0f ),
					HalfSize = tileSize * 0.5f,
					Object = go,
					Renderer = go.Components.Get<ModelRenderer>(),
					Collider = go.Components.Get<BoxCollider>(),
					BaseColor = tileColor,
					IsActive = true
				} );
				idx++;
			}
		}

		AddRingSpawns( 12, 360f, 18f );
	}

	private void BuildTileDropArena()
	{
		// 3 stacked breakable floors: 5x5 tiles per layer (75 tiles total)
		const int gridSize = 5;
		const float tileSize = 185f;
		const float spacing = 194f;
		var offset = (gridSize - 1) * spacing * 0.5f;

		var layerHeights = new[] { 460f, 230f, 0f };
		var layerColors = new[]
		{
			new Color( 0.16f, 0.84f, 0.94f, 1f ), // Top: Cyan
			new Color( 0.42f, 0.52f, 0.98f, 1f ), // Mid: Indigo
			new Color( 0.78f, 0.34f, 0.92f, 1f )  // Bottom: Magenta
		};

		var idx = 0;
		for ( var layer = 0; layer < layerHeights.Length; layer++ )
		{
			var z = layerHeights[layer];
			var col = layerColors[layer];

			for ( var gx = 0; gx < gridSize; gx++ )
			{
				for ( var gy = 0; gy < gridSize; gy++ )
				{
					var x = gx * spacing - offset;
					var y = gy * spacing - offset;
					var go = SpawnBox( $"DropTile_{idx}", new Vector3( x, y, z - 12f ), new Vector3( tileSize / 50f, tileSize / 50f, 0.48f ), col );

					DynamicTiles.Add( new ArenaTile
					{
						Index = idx,
						ColorIndex = layer,
						LayerIndex = layer,
						Center = new Vector3( x, y, z ),
						HalfSize = tileSize * 0.5f,
						Object = go,
						Renderer = go.Components.Get<ModelRenderer>(),
						Collider = go.Components.Get<BoxCollider>(),
						BaseColor = col,
						IsActive = true
					} );
					idx++;
				}
			}
		}

		// Spawn players on the top layer (Z = 478)
		AddRingSpawns( 12, 320f, 478f );
	}

	private void BuildRedLightArena()
	{
		// Long 2400-unit race track along +X from X = -1100 to X = +1300
		SpawnBox( "TrackFloor", new Vector3( 100, 0, -25 ), new Vector3( 48, 18, 1 ), new Color( 0.16f, 0.20f, 0.28f, 1f ) );

		// Side walls
		var railTint = new Color( 0.24f, 0.28f, 0.40f, 1f );
		SpawnBox( "RailN", new Vector3( 100, 475, 65 ), new Vector3( 50, 1, 2.6f ), railTint );
		SpawnBox( "RailS", new Vector3( 100, -475, 65 ), new Vector3( 50, 1, 2.6f ), railTint );
		SpawnBox( "WallStart", new Vector3( -1125, 0, 65 ), new Vector3( 1, 18, 2.6f ), railTint );
		SpawnBox( "WallEnd", new Vector3( 1325, 0, 65 ), new Vector3( 1, 18, 2.6f ), railTint );

		// Start line strip (X = -920) & Golden Finish Zone (X = +980..+1260)
		SpawnBox( "StartStrip", new Vector3( -920, 0, -23.5f ), new Vector3( 1.2f, 17.5f, 1 ), new Color( 0.25f, 0.72f, 0.98f, 1f ) );
		SpawnBox( "FinishStrip", new Vector3( 1040, 0, -23.5f ), new Vector3( 6.0f, 17.5f, 1 ), new Color( 0.98f, 0.82f, 0.16f, 1f ) );

		// Fun low hurdles / cover blocks along the track
		var hurdleTint = new Color( 0.34f, 0.42f, 0.58f, 1f );
		SpawnBox( "Block1", new Vector3( -400, 180, 35 ), new Vector3( 1.6f, 3.2f, 1.4f ), hurdleTint );
		SpawnBox( "Block2", new Vector3( -400, -180, 35 ), new Vector3( 1.6f, 3.2f, 1.4f ), hurdleTint );
		SpawnBox( "Block3", new Vector3( 100, 0, 40 ), new Vector3( 1.8f, 4.2f, 1.6f ), hurdleTint );
		SpawnBox( "Block4", new Vector3( 560, 210, 35 ), new Vector3( 1.6f, 3.2f, 1.4f ), hurdleTint );
		SpawnBox( "Block5", new Vector3( 560, -210, 35 ), new Vector3( 1.6f, 3.2f, 1.4f ), hurdleTint );

		// Giant Traffic Light Monument past the finish line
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

		// Spawn line at X = -980 facing +X (yaw = 0)
		for ( var i = 0; i < 12; i++ )
		{
			var row = i / 6;
			var col = i % 6;
			var y = -320f + col * 128f;
			var x = -980f - row * 70f;
			SpawnPoints.Add( new Transform( new Vector3( x, y, 16f ), Rotation.Identity, 1f ) );
		}
	}

	private void BuildKothArena()
	{
		SpawnBox( "KothFloor", new Vector3( 0, 0, -25 ), new Vector3( 32, 32, 1 ), new Color( 0.15f, 0.17f, 0.25f, 1f ) );
		BuildPerimeterWalls( 800f, 180f, new Color( 0.22f, 0.26f, 0.36f, 1f ) );

		// 5 Raised Hill Platforms (Center + N/S/E/W)
		var hillTint = new Color( 0.32f, 0.38f, 0.52f, 1f );
		var spots = new Vector3[]
		{
			new( 0, 0, 32 ),
			new( 0, 480, 32 ),
			new( 0, -480, 32 ),
			new( 480, 0, 32 ),
			new( -480, 0, 32 )
		};

		foreach ( var s in spots )
		{
			SpawnBox( "HillPad", new Vector3( s.x, s.y, 16 ), new Vector3( 5.6f, 5.6f, 0.64f ), hillTint );
			HillLocations.Add( s );
		}

		// Glowing Capture Zone Beacon
		HillMarker = new GameObject( true, "HillZoneMarker" );
		HillMarker.SetParent( _arenaRoot, false );
		HillMarker.NetworkMode = NetworkMode.Never;
		HillMarker.WorldPosition = spots[0];

		var disc = SpawnVisualBox( "ZoneDisc", new Vector3( 0, 0, 4 ), new Vector3( 5.2f, 5.2f, 0.12f ), new Color( 1f, 0.82f, 0.12f, 0.72f ), HillMarker );
		var beam = SpawnVisualBox( "ZoneBeam", new Vector3( 0, 0, 160 ), new Vector3( 0.45f, 0.45f, 6.4f ), new Color( 1f, 0.88f, 0.25f, 0.35f ), HillMarker );

		var light = HillMarker.AddComponent<PointLight>();
		light.LightColor = new Color( 1f, 0.82f, 0.15f, 1f );
		light.Radius = 600f;
		light.Attenuation = 1.0f;
		light.Shadows = false;

		AddRingSpawns( 12, 580f, 16f );
	}

	private void BuildCrownChaseArena()
	{
		SpawnBox( "CrownFloor", new Vector3( 0, 0, -25 ), new Vector3( 36, 36, 1 ), new Color( 0.14f, 0.19f, 0.26f, 1f ) );
		BuildPerimeterWalls( 900f, 220f, new Color( 0.24f, 0.30f, 0.42f, 1f ) );

		// Elevated bridges & platforms
		var platTint = new Color( 0.32f, 0.62f, 0.88f, 1f );
		SpawnBox( "CenterCrownStand", new Vector3( 0, 0, 30 ), new Vector3( 5, 5, 1.2f ), new Color( 0.94f, 0.76f, 0.2f, 1f ) );
		SpawnBox( "BridgeNE", new Vector3( 450, 450, 80 ), new Vector3( 5, 5, 0.6f ), platTint );
		SpawnBox( "BridgeNW", new Vector3( -450, 450, 80 ), new Vector3( 5, 5, 0.6f ), platTint );
		SpawnBox( "BridgeSE", new Vector3( 450, -450, 80 ), new Vector3( 5, 5, 0.6f ), platTint );
		SpawnBox( "BridgeSW", new Vector3( -450, -450, 80 ), new Vector3( 5, 5, 0.6f ), platTint );

		SpawnJumpPad( "CrownPadN", new Vector3( 0, 620, 6 ), 690f, 220f );
		SpawnJumpPad( "CrownPadS", new Vector3( 0, -620, 6 ), 690f, 220f );
		SpawnJumpPad( "CrownPadE", new Vector3( 620, 0, 6 ), 690f, 220f );
		SpawnJumpPad( "CrownPadW", new Vector3( -620, 0, 6 ), 690f, 220f );

		// Pickup Crown visual in center
		CrownPickup = new GameObject( true, "CrownPickup" );
		CrownPickup.SetParent( _arenaRoot, false );
		CrownPickup.NetworkMode = NetworkMode.Never;
		CrownPickup.WorldPosition = new Vector3( 0, 0, 96 );
		SpawnVisualBox( "CrownBase", Vector3.Zero, new Vector3( 0.75f, 0.75f, 0.45f ), new Color( 1f, 0.86f, 0.14f, 1f ), CrownPickup );
		var light = CrownPickup.AddComponent<PointLight>();
		light.LightColor = new Color( 1f, 0.86f, 0.16f, 1f );
		light.Radius = 420f;
		light.Shadows = false;

		AddRingSpawns( 12, 520f, 16f );
	}

	private void BuildSumoRingArena()
	{
		// Suspended Sumo Ring platform over the open void (no walls!)
		SpawnBox( "SumoRingMain", new Vector3( 0, 0, -25 ), new Vector3( 19, 19, 1 ), new Color( 0.20f, 0.16f, 0.28f, 1f ) );
		SpawnBox( "SumoInnerRing", new Vector3( 0, 0, -24 ), new Vector3( 14, 14, 1 ), new Color( 0.28f, 0.20f, 0.38f, 1f ) );
		SpawnBox( "SumoCenterDot", new Vector3( 0, 0, -23 ), new Vector3( 4.5f, 4.5f, 1 ), new Color( 0.96f, 0.28f, 0.58f, 1f ) );

		// Visual corner danger markers
		var warn = new Color( 0.98f, 0.34f, 0.56f, 1f );
		SpawnVisualBox( "WarnNE", new Vector3( 450, 450, 8 ), new Vector3( 0.8f, 0.8f, 0.32f ), warn );
		SpawnVisualBox( "WarnNW", new Vector3( -450, 450, 8 ), new Vector3( 0.8f, 0.8f, 0.32f ), warn );
		SpawnVisualBox( "WarnSE", new Vector3( 450, -450, 8 ), new Vector3( 0.8f, 0.8f, 0.32f ), warn );
		SpawnVisualBox( "WarnSW", new Vector3( -450, -450, 8 ), new Vector3( 0.8f, 0.8f, 0.32f ), warn );

		AddRingSpawns( 12, 290f, 18f );
	}

	private void BuildCoinRushArena()
	{
		SpawnBox( "CoinFloor", new Vector3( 0, 0, -25 ), new Vector3( 36, 36, 1 ), new Color( 0.13f, 0.19f, 0.28f, 1f ) );
		BuildPerimeterWalls( 900f, 200f, new Color( 0.20f, 0.30f, 0.44f, 1f ) );

		// Multi-tier treasure ledges
		var ledgeTint = new Color( 0.20f, 0.62f, 0.78f, 1f );
		SpawnBox( "TreasureCenter", new Vector3( 0, 0, 50 ), new Vector3( 5, 5, 2 ), new Color( 0.92f, 0.72f, 0.16f, 1f ) );
		SpawnBox( "TreasureN", new Vector3( 0, 560, 70 ), new Vector3( 6, 3.5f, 0.6f ), ledgeTint );
		SpawnBox( "TreasureS", new Vector3( 0, -560, 70 ), new Vector3( 6, 3.5f, 0.6f ), ledgeTint );
		SpawnBox( "TreasureE", new Vector3( 560, 0, 70 ), new Vector3( 3.5f, 6, 0.6f ), ledgeTint );
		SpawnBox( "TreasureW", new Vector3( -560, 0, 70 ), new Vector3( 3.5f, 6, 0.6f ), ledgeTint );

		SpawnJumpPad( "CoinPadNE", new Vector3( 640, 640, 6 ), 660f, 220f );
		SpawnJumpPad( "CoinPadNW", new Vector3( -640, 640, 6 ), 660f, 220f );
		SpawnJumpPad( "CoinPadSE", new Vector3( 640, -640, 6 ), 660f, 220f );
		SpawnJumpPad( "CoinPadSW", new Vector3( -640, -640, 6 ), 660f, 220f );

		// 18 Deterministic Coin & Diamond Slots
		var slotDefs = new (Vector3 pos, bool diamond)[]
		{
			(new Vector3( 0, 0, 100 ), true),       // Center Diamond
			(new Vector3( 0, 560, 86 ), true),      // North Ledge Diamond
			(new Vector3( 0, -560, 86 ), true),     // South Ledge Diamond
			(new Vector3( 560, 0, 86 ), true),      // East Ledge Diamond
			(new Vector3( -560, 0, 86 ), true),     // West Ledge Diamond
			(new Vector3( 300, 300, 0 ), false),
			(new Vector3( -300, 300, 0 ), false),
			(new Vector3( 300, -300, 0 ), false),
			(new Vector3( -300, -300, 0 ), false),
			(new Vector3( 0, 280, 0 ), false),
			(new Vector3( 0, -280, 0 ), false),
			(new Vector3( 280, 0, 0 ), false),
			(new Vector3( -280, 0, 0 ), false),
			(new Vector3( 640, 320, 0 ), false),
			(new Vector3( -640, 320, 0 ), false),
			(new Vector3( 640, -320, 0 ), false),
			(new Vector3( -640, -320, 0 ), false),
			(new Vector3( 0, 760, 0 ), false)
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
				Index = i,
				Position = pos,
				IsDiamond = isDiamond,
				IsAvailable = true,
				Object = go,
				Renderer = mr
			} );
		}

		AddRingSpawns( 12, 460f, 16f );
	}

	private void BuildSpinnerSweepArena()
	{
		// Suspended 1200x1200 battle platform over the void
		SpawnBox( "SpinnerFloor", new Vector3( 0, 0, -25 ), new Vector3( 24, 24, 1 ), new Color( 0.14f, 0.16f, 0.24f, 1f ) );
		SpawnBox( "SpinnerRingAccent", new Vector3( 0, 0, -24 ), new Vector3( 16, 16, 1 ), new Color( 0.20f, 0.22f, 0.34f, 1f ) );

		// Central Spinner Hub Pillar
		SpawnBox( "SpinnerHub", new Vector3( 0, 0, 75 ), new Vector3( 2.6f, 2.6f, 3.0f ), new Color( 0.94f, 0.24f, 0.42f, 1f ) );

		// Low Rotating Sweeper Beam (Z = 24 — players jump over it!)
		SpinnerPivotLow = new GameObject( true, "SpinnerPivotLow" );
		SpinnerPivotLow.SetParent( _arenaRoot, false );
		SpinnerPivotLow.NetworkMode = NetworkMode.Never;
		SpinnerPivotLow.WorldPosition = new Vector3( 0, 0, 24 );
		SpawnVisualBox( "LowBeam", Vector3.Zero, new Vector3( 24.5f, 0.55f, 0.42f ), new Color( 1f, 0.14f, 0.24f, 1f ), SpinnerPivotLow );

		// High/Secondary Counter-Rotating Beam (activates when speed ramps up!)
		SpinnerPivotHigh = new GameObject( false, "SpinnerPivotHigh" );
		SpinnerPivotHigh.SetParent( _arenaRoot, false );
		SpinnerPivotHigh.NetworkMode = NetworkMode.Never;
		SpinnerPivotHigh.WorldPosition = new Vector3( 0, 0, 26 );
		SpawnVisualBox( "SecondBeam", Vector3.Zero, new Vector3( 24.5f, 0.48f, 0.38f ), new Color( 1f, 0.58f, 0.12f, 1f ), SpinnerPivotHigh );

		AddRingSpawns( 12, 400f, 18f );
	}

	// =========================================================================
	// GEOMETRY HELPERS
	// =========================================================================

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
