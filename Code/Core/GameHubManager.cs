using Sandbox.Citizen;
using Sandbox.Network;
using System.Threading.Tasks;
using SidetronGameHub.UI;

namespace SidetronGameHub;

/// <summary>
/// Central host-authoritative manager for Sidetron Game Hub v2:
/// - Clean round state machine (Waiting -> Voting -> Intro -> Playing -> RoundEnd -> GameOver -> TournamentOver)
/// - 18 Minigames (10 classics + 8 PvP/Chaos modes) paired with 8 standalone detailed maps
/// - Physical Lobby Voting Zones + Interactive Map+Game Voting UI
/// - Persistent Global Points & Avatar Cosmetics (Skins, 3D Hats, Trails) via FileSystem.Data
/// - Modular Weapon equipping & cleanup, Lobby Target Practice, and Practice Bots
/// </summary>
[Title( "Game Hub Manager" )]
[Category( "Sidetron Game Hub" )]
[Icon( "sports_esports" )]
public sealed class GameHubManager : Component, Component.INetworkListener
{
	public static GameHubManager Instance { get; private set; }

	[Property, Group( "Lobby" )] public bool AutoStartServer { get; set; } = true;
	[Property, Group( "Lobby" )] public int MinPlayersToStart { get; set; } = 2;
	[Property, Group( "Championship" )] public int GamesPerCycle { get; set; } = 10;

	[Property, Group( "Custom Maps" ), Title( "Eigene Lobby-Map (Optional)" )]
	public PrefabFile CustomLobbyPrefab { get; set; }

	[Property, Group( "Custom Maps" ), Title( "Eigene Arena-Maps (Prefabs)" )]
	public List<PrefabFile> CustomMaps { get; set; } = new();

	[Property, Group( "Custom Maps" ), Title( "Custom Maps automatisch aus Assets laden" )]
	public bool AutoDiscoverCustomMaps { get; set; } = true;

	[Property, Group( "Timing (Seconds)" )] public float VoteDuration { get; set; } = 18.0f;
	[Property, Group( "Timing (Seconds)" )] public float GameBlockDuration { get; set; } = 300.0f; // 5 minutes per game
	[Property, Group( "Timing (Seconds)" )] public float RoundCountdownDuration { get; set; } = 3.5f;
	[Property, Group( "Timing (Seconds)" )] public float RoundOverDuration { get; set; } = 4.0f;
	[Property, Group( "Timing (Seconds)" )] public float GameOverDuration { get; set; } = 6.5f;
	[Property, Group( "Timing (Seconds)" )] public float TournamentOverDuration { get; set; } = 12.0f;
	[Property, Group( "Timing (Seconds)" ), Title( "Spawn-Schutz in Waffenspielen (s)" )] public float WeaponSpawnProtectionDuration { get; set; } = 3.0f;

	// ---- Synchronized Hub & Championship State ----
	[Sync( SyncFlags.FromHost )] public HubPhase Phase { get; set; } = HubPhase.Waiting;
	[Sync( SyncFlags.FromHost )] public MinigameId ActiveArenaGame { get; set; } = MinigameId.None;
	[Sync( SyncFlags.FromHost )] public MinigameId ActiveGame { get; set; } = MinigameId.None;
	[Sync( SyncFlags.FromHost )] public MapId ActiveMap { get; set; } = MapId.HubPlaza;
	[Sync( SyncFlags.FromHost )] public string ActiveCustomMapPath { get; set; } = string.Empty;
	[Sync( SyncFlags.FromHost )] public int ArenaSeed { get; set; } = 1337;
	[Sync( SyncFlags.FromHost )] public int ArenaRevision { get; set; }

	[Sync( SyncFlags.FromHost )] public TimeUntil PhaseTimer { get; set; }
	[Sync( SyncFlags.FromHost )] public TimeUntil GameBlockTimer { get; set; }
	[Sync( SyncFlags.FromHost )] public TimeUntil RoundTimer { get; set; }

	[Sync( SyncFlags.FromHost )] public int TournamentNumber { get; set; } = 1;
	[Sync( SyncFlags.FromHost )] public int GamesCompletedInCycle { get; set; }
	[Sync( SyncFlags.FromHost )] public int CurrentRoundNumber { get; set; }
	[Sync( SyncFlags.FromHost )] public int PlayedGamesBitmask { get; set; }

	// 4 Map+Game Voting Slots (supports both built-in MapId and Custom Map Prefabs)
	[Sync( SyncFlags.FromHost )] public int VoteOption1 { get; set; }
	[Sync( SyncFlags.FromHost )] public int VoteOption2 { get; set; }
	[Sync( SyncFlags.FromHost )] public int VoteOption3 { get; set; }
	[Sync( SyncFlags.FromHost )] public int VoteOption4 { get; set; }
	[Sync( SyncFlags.FromHost )] public int VoteMap1 { get; set; }
	[Sync( SyncFlags.FromHost )] public int VoteMap2 { get; set; }
	[Sync( SyncFlags.FromHost )] public int VoteMap3 { get; set; }
	[Sync( SyncFlags.FromHost )] public int VoteMap4 { get; set; }
	[Sync( SyncFlags.FromHost )] public string VoteCustomMap1 { get; set; } = string.Empty;
	[Sync( SyncFlags.FromHost )] public string VoteCustomMap2 { get; set; } = string.Empty;
	[Sync( SyncFlags.FromHost )] public string VoteCustomMap3 { get; set; } = string.Empty;
	[Sync( SyncFlags.FromHost )] public string VoteCustomMap4 { get; set; } = string.Empty;

	// Live HUD & Minigame-Specific Synced Telemetry
	[Sync( SyncFlags.FromHost )] public string LiveObjectiveText { get; set; } = string.Empty;
	[Sync( SyncFlags.FromHost )] public string LiveSubText { get; set; } = string.Empty;
	[Sync( SyncFlags.FromHost )] public string BannerText { get; set; } = string.Empty;
	[Sync( SyncFlags.FromHost )] public TimeUntil BannerTimer { get; set; }
	[Sync( SyncFlags.FromHost )] public string RoundWinnerName { get; set; } = string.Empty;
	[Sync( SyncFlags.FromHost )] public string GameChampionName { get; set; } = string.Empty;
	[Sync( SyncFlags.FromHost )] public string TournamentChampionName { get; set; } = string.Empty;

	[Sync( SyncFlags.FromHost )] public Guid ObjectiveHolderId { get; set; }
	[Sync( SyncFlags.FromHost )] public string ObjectiveHolderName { get; set; } = string.Empty;
	[Sync( SyncFlags.FromHost )] public Vector3 ObjectivePosition { get; set; }

	[Sync( SyncFlags.FromHost )] public TimeUntil BombTimer { get; set; }
	[Sync( SyncFlags.FromHost )] public float CurrentFuseDuration { get; set; } = 13.0f;
	[Sync( SyncFlags.FromHost )] public float LavaHeight { get; set; } = -35f;
	[Sync( SyncFlags.FromHost )] public int TargetColorIndex { get; set; }
	[Sync( SyncFlags.FromHost )] public bool PanicTilesDropped { get; set; }
	[Sync( SyncFlags.FromHost )] public TimeUntil PanicTimer { get; set; }
	[Sync( SyncFlags.FromHost )] public int TrafficLightState { get; set; }
	[Sync( SyncFlags.FromHost )] public TimeUntil TrafficLightTimer { get; set; }
	[Sync( SyncFlags.FromHost )] public float SpinnerAngle { get; set; }
	[Sync( SyncFlags.FromHost )] public float SpinnerSpeed { get; set; } = 72f;
	[Sync( SyncFlags.FromHost )] public ChaosModifier ActiveChaosModifier { get; set; } = ChaosModifier.None;

	[Sync( SyncFlags.FromHost )] public int ReadyPlayerCount { get; set; }
	[Sync( SyncFlags.FromHost )] public int AliveInRoundCount { get; set; }
	[Sync( SyncFlags.FromHost )] public int TotalPlayerCount { get; set; }
	[Sync( SyncFlags.FromHost )] public int BotCount { get; set; }
	[Sync( SyncFlags.FromHost )] public string ActiveCustomMapPayload { get; set; } = string.Empty;
	[Sync( SyncFlags.FromHost )] public string ActiveLobbyYamlPayload { get; set; } = string.Empty;
	[Sync( SyncFlags.FromHost )] public bool IsEditMode { get; set; }
	[Sync( SyncFlags.FromHost )] public string LastAdminFeedback { get; set; } = string.Empty;

	private readonly Dictionary<MinigameId, IMinigameMode> _modes = new();
	private readonly Dictionary<string, PlayerProfileData> _profiles = new();
	private IMinigameMode _currentMode;

	private static readonly string[] BotNames =
	{
		"Bot Otto", "Bot Pixel", "Bot Turbo", "Bot Spark",
		"Bot Ziggy", "Bot Nova", "Bot Blaze", "Bot Keks"
	};

	private int _nextColorIndex;
	private int _nextBotNumber;

	protected override void OnAwake()
	{
		Instance = this;
		RegisterModes();
		CustomMapRegistry.Refresh( CustomMaps, CustomLobbyPrefab, AutoDiscoverCustomMaps );
	}

	protected override void OnEnabled()
	{
		Instance = this;
		if ( _modes.Count == 0 )
			RegisterModes();
		CustomMapRegistry.Refresh( CustomMaps, CustomLobbyPrefab, AutoDiscoverCustomMaps );
	}

	protected override void OnDestroy()
	{
		if ( Instance == this )
			Instance = null;
	}

	private void RegisterModes()
	{
		ModuleRegistry.ReloadAll();
		_modes.Clear();
		foreach ( var kv in ModuleRegistry.All )
		{
			_modes[kv.Key] = kv.Value.Instance;
		}

		if ( Networking.IsHost || !Networking.IsActive )
		{
			GamesPerCycle = ModuleConfigStore.Engine.GamesPerCycle;
			VoteDuration = ModuleConfigStore.Engine.VoteDuration;
			GameBlockDuration = ModuleConfigStore.Engine.GameBlockDuration;
			MinPlayersToStart = ModuleConfigStore.Engine.MinPlayersToStart;
			ApplyActiveLobbyFromConfig();
		}
	}

	protected override async Task OnLoad()
	{
		if ( Scene.IsEditor )
			return;

		if ( AutoStartServer && !Networking.IsActive )
		{
			LoadingScreen.Title = "Starting Sidetron Game Hub";
			await Task.DelayRealtimeSeconds( 0.1f );
			Networking.CreateLobby( new LobbyConfig
			{
				MaxPlayers = 16,
				Privacy = LobbyPrivacy.Public,
				Name = "Sidetron Game Hub"
			} );
		}
	}

	public void OnActive( Connection channel )
	{
		if ( !Networking.IsHost )
			return;

		var arena = ArenaBuilder.Instance;
		var spawn = arena.IsValid()
			? arena.GetSpawnTransform( TotalPlayerCount )
			: new Transform( new Vector3( 0, 0, 24 ), Rotation.Identity, 1f );

		var profileKey = channel.SteamId != 0 ? channel.SteamId.ToString() : channel.DisplayName;
		var profile = GetOrLoadProfile( profileKey );

		var playerGo = BuildPlayerObject( channel.DisplayName, profileKey, profile, isBot: false );
		playerGo.WorldTransform = spawn;
		playerGo.NetworkSpawn( channel );

		var player = playerGo.Components.Get<HubPlayer>();
		if ( player.IsValid() )
		{
			player.WantsToPlay = true;
			var inLobby = Phase == HubPhase.Waiting || Phase == HubPhase.Voting || Phase == HubPhase.TournamentOver;
			player.IsInRound = inLobby;
			player.IsSpectating = !inLobby;
			player.TeleportTo( spawn.Position, spawn.Rotation );
		}

		Log.Info( $"[SidetronGameHub] Player joined: {channel.DisplayName} (Lifetime Points: {profile.LifetimeGlobalPoints})" );
	}

	public void OnDisconnected( Connection channel )
	{
		if ( !Networking.IsHost )
			return;

		if ( Phase == HubPhase.Playing && _currentMode is not null )
			_currentMode.OnPlayerDisconnected( this, GetAliveRoundPlayers() );
	}

	public void OnBecameHost( Connection previousHost )
	{
		if ( ActiveGame != MinigameId.None && _modes.TryGetValue( ActiveGame, out var mode ) )
			_currentMode = mode;
		Log.Info( "[SidetronGameHub] Host migration completed — resuming championship loop." );
	}

	protected override void OnFixedUpdate()
	{
		if ( Scene.IsEditor || !Networking.IsHost )
			return;

		var allPlayers = GetAllPlayers();
		var readyPlayers = allPlayers.Where( p => p.WantsToPlay ).ToList();
		var aliveInRound = allPlayers.Where( p => p.IsInRound && !p.IsSpectating ).ToList();

		TotalPlayerCount = allPlayers.Count;
		ReadyPlayerCount = readyPlayers.Count;
		AliveInRoundCount = aliveInRound.Count;
		BotCount = allPlayers.Count( p => p.IsBot );

		// Tick lobby practice target respawns while in Hub Plaza
		if ( ActiveMap == MapId.HubPlaza && ArenaBuilder.Instance.IsValid() )
		{
			foreach ( var tp in ArenaBuilder.Instance.TargetPlates )
			{
				if ( !tp.IsActive && tp.RespawnTimer <= 0f )
				{
					tp.IsActive = true;
					BroadcastTargetPlate( tp.Index, true );
				}
			}
		}

		if ( IsEditMode )
		{
			RescueLobbyVoidPlayers( allPlayers );
			return;
		}

		switch ( Phase )
		{
			case HubPhase.Waiting:
				TickWaiting( allPlayers, readyPlayers );
				break;

			case HubPhase.Voting:
				TickVoting( allPlayers, readyPlayers );
				break;

			case HubPhase.Intro:
				TickIntro( readyPlayers );
				break;

			case HubPhase.Playing:
				TickPlaying( aliveInRound );
				break;

			case HubPhase.RoundEnd:
				TickRoundEnd( allPlayers, readyPlayers );
				break;

			case HubPhase.GameOver:
				TickGameOver( allPlayers, readyPlayers );
				break;

			case HubPhase.TournamentOver:
				TickTournamentOver( allPlayers );
				break;
		}
	}

	// =========================================================================
	// CLEAN STATE MACHINE (Waiting -> Voting -> Intro -> Playing -> RoundEnd)
	// =========================================================================

	private void TickWaiting( List<HubPlayer> all, List<HubPlayer> ready )
	{
		if ( ActiveMap != MapId.HubPlaza || ActiveArenaGame != MinigameId.None )
			SwitchArena( MinigameId.None, MapId.HubPlaza );

		foreach ( var p in all )
		{
			ResetPlayerRoundEquipment( p );
			p.IsSpectating = !p.WantsToPlay;
			p.IsInRound = p.WantsToPlay;
		}

		RescueLobbyVoidPlayers( all );

		if ( ready.Count >= MinPlayersToStart )
			BeginVoting( all );
	}

	private void BeginVoting( List<HubPlayer> all )
	{
		SwitchArena( MinigameId.None, MapId.HubPlaza );
		ActiveGame = MinigameId.None;
		ActiveChaosModifier = ChaosModifier.None;
		_currentMode = null;
		Phase = HubPhase.Voting;
		PhaseTimer = VoteDuration;

		LiveObjectiveText = "WÄHLE DAS NÄCHSTE SPIEL + MAP!";
		LiveSubText = "Betritt ein leuchtendes Voting-Feld oder klicke im Menü!";

		foreach ( var p in all )
		{
			ResetPlayerRoundEquipment( p );
			p.VotedSlot = -1;
			p.IsSpectating = !p.WantsToPlay;
			p.IsInRound = p.WantsToPlay;
		}

		RespawnPlayers( all.Where( p => p.WantsToPlay ).ToList() );
		PopulateVoteOptions();
		SetBanner( "ABSTIMMUNG: WÄHLE MINIGAME + MAP!", 2.5f );
	}

	public void RefreshVotingOptions() => PopulateVoteOptions();

	private void PopulateVoteOptions()
	{
		CustomMapRegistry.Refresh( CustomMaps, CustomLobbyPrefab, AutoDiscoverCustomMaps );
		ModuleRegistry.EnsureInitialized();

		var enabledPool = MinigameCatalog.All
			.Where( m => ModuleRegistry.IsEnabled( m.Id ) )
			.ToList();

		if ( enabledPool.Count == 0 )
			enabledPool = MinigameCatalog.All.ToList();

		var unplayed = enabledPool
			.Where( m => !IsGamePlayed( m.Id ) )
			.OrderBy( _ => Random.Shared.Int( 0, 10000 ) )
			.Take( 4 )
			.ToList();

		if ( unplayed.Count == 0 )
		{
			PlayedGamesBitmask = 0;
			unplayed = enabledPool.OrderBy( _ => Random.Shared.Int( 0, 10000 ) ).Take( 4 ).ToList();
		}

		(MapId Map, string CustomPath) PickMapOrCustom( MinigameId game )
		{
			var maps = ModuleRegistry.GetMapsForGame( game );
			if ( maps.Count > 0 )
			{
				var picked = Random.Shared.FromList( maps );
				return (picked.Map, picked.CustomSpec);
			}
			return (MinigameCatalog.PickMapForGame( game ), string.Empty);
		}

		VoteOption1 = unplayed.Count > 0 ? (int)unplayed[0].Id : 0;
		VoteOption2 = unplayed.Count > 1 ? (int)unplayed[1].Id : 0;
		VoteOption3 = unplayed.Count > 2 ? (int)unplayed[2].Id : 0;
		VoteOption4 = unplayed.Count > 3 ? (int)unplayed[3].Id : 0;

		(MapId Map, string CustomPath) m1 = unplayed.Count > 0 ? PickMapOrCustom( unplayed[0].Id ) : (MapId.HubPlaza, string.Empty);
		(MapId Map, string CustomPath) m2 = unplayed.Count > 1 ? PickMapOrCustom( unplayed[1].Id ) : (MapId.HubPlaza, string.Empty);
		(MapId Map, string CustomPath) m3 = unplayed.Count > 2 ? PickMapOrCustom( unplayed[2].Id ) : (MapId.HubPlaza, string.Empty);
		(MapId Map, string CustomPath) m4 = unplayed.Count > 3 ? PickMapOrCustom( unplayed[3].Id ) : (MapId.HubPlaza, string.Empty);

		VoteMap1 = (int)m1.Map;
		VoteMap2 = (int)m2.Map;
		VoteMap3 = (int)m3.Map;
		VoteMap4 = (int)m4.Map;
		VoteCustomMap1 = m1.CustomPath;
		VoteCustomMap2 = m2.CustomPath;
		VoteCustomMap3 = m3.CustomPath;
		VoteCustomMap4 = m4.CustomPath;
	}

	private void TickVoting( List<HubPlayer> all, List<HubPlayer> ready )
	{
		if ( ready.Count < MinPlayersToStart )
		{
			Phase = HubPhase.Waiting;
			return;
		}

		foreach ( var p in all )
			p.IsSpectating = !p.WantsToPlay;

		RescueLobbyVoidPlayers( all );

		var options = GetVoteOptions();
		if ( options.Count == 1 && PhaseTimer.Relative > 4.0f )
			PhaseTimer = 4.0f;

		var humans = all.Where( p => !p.IsBot ).ToList();
		if ( humans.Count > 0 && humans.All( h => h.VotedSlot >= 0 ) && PhaseTimer.Relative > 3.0f )
			PhaseTimer = 3.0f;

		if ( PhaseTimer <= 0f )
		{
			var chosen = ResolveVotedOption( all, options );
			StartMinigameBlock( chosen.Game, chosen.Map, chosen.CustomMapPath, all );
		}
	}

	private (MinigameId Game, MapId Map, string CustomMapPath) ResolveVotedOption( List<HubPlayer> all, List<(MinigameId Game, MapId Map, string CustomMapPath)> options )
	{
		if ( options.Count == 0 )
			return (MinigameId.BombTag, MapId.NeonColosseum, string.Empty);

		var counts = new int[options.Count];
		foreach ( var p in all )
		{
			if ( p.VotedSlot >= 0 && p.VotedSlot < counts.Length )
				counts[p.VotedSlot]++;
		}

		var maxVotes = counts.Max();
		var winningSlots = Enumerable.Range( 0, counts.Length ).Where( i => counts[i] == maxVotes ).ToList();
		var pickedSlot = Random.Shared.FromList( winningSlots );
		return options[pickedSlot];
	}

	private void StartMinigameBlock( MinigameId game, MapId map, string customMapPath, List<HubPlayer> all )
	{
		ActiveGame = game;
		ActiveMap = map;
		ActiveCustomMapPath = customMapPath ?? string.Empty;
		CurrentRoundNumber = 0;
		GameBlockTimer = GameBlockDuration;
		_modes.TryGetValue( game, out _currentMode );

		foreach ( var p in all )
		{
			p.CurrentGamePoints = 0;
			p.RoundPoints = 0;
			p.VotedSlot = -1;
		}

		StartNextRoundInBlock( all );
	}

	private void StartNextRoundInBlock( List<HubPlayer> all )
	{
		CurrentRoundNumber++;
		ActiveChaosModifier = ChaosModifier.None;
		SwitchArena( ActiveGame, ActiveMap, ActiveCustomMapPath );

		Phase = HubPhase.Intro;
		PhaseTimer = RoundCountdownDuration;
		RoundWinnerName = string.Empty;
		ObjectiveHolderId = Guid.Empty;
		ObjectiveHolderName = string.Empty;
		ObjectivePosition = Vector3.Zero;

		var ready = all.Where( p => p.WantsToPlay ).ToList();
		foreach ( var p in all )
		{
			ResetPlayerRoundEquipment( p );
			p.RoundPoints = 0;
			p.Eliminations = 0;
			p.IsInRound = p.WantsToPlay;
			p.IsSpectating = !p.WantsToPlay;
		}

		RespawnPlayers( ready );

		var info = MinigameCatalog.Get( ActiveGame );
		LiveObjectiveText = $"{info.Title.ToUpperInvariant()} — RUNDE {CurrentRoundNumber}";
		LiveSubText = info.RuleLine;
		SetBanner( $"{info.Title.ToUpperInvariant()} · RUNDE {CurrentRoundNumber}", 2.2f );
	}

	private void TickIntro( List<HubPlayer> ready )
	{
		if ( ready.Count < MinPlayersToStart )
		{
			Phase = HubPhase.Waiting;
			SwitchArena( MinigameId.None, MapId.HubPlaza );
			return;
		}

		if ( PhaseTimer <= 0f )
		{
			Phase = HubPhase.Playing;
			var activePlayers = GetAliveRoundPlayers();
			_currentMode?.OnRoundStart( this, activePlayers );

			var isWeaponGame = activePlayers.Any( p => p.EquippedWeapon != WeaponId.None ) || ActiveGame == MinigameId.ChaosEvent;
			if ( isWeaponGame && WeaponSpawnProtectionDuration > 0f )
			{
				var startDur = MathF.Min( WeaponSpawnProtectionDuration, 2.5f );
				foreach ( var p in activePlayers )
					GrantSpawnProtection( p, startDur );
			}
		}
	}

	private void TickPlaying( List<HubPlayer> aliveInRound )
	{
		if ( _currentMode is null )
		{
			FinishRound( aliveInRound.FirstOrDefault(), 100 );
			return;
		}

		_currentMode.OnRoundTick( this, aliveInRound, Time.Delta );

		if ( Phase == HubPhase.Playing )
			EnforceUniversalVoidKill();
	}

	private void RescueLobbyVoidPlayers( List<HubPlayer> all )
	{
		var killZ = ArenaBuilder.CurrentKillZ;
		var arena = ArenaBuilder.Instance;
		foreach ( var p in all )
		{
			if ( !p.IsValid() || p.IsSpectating || p.IsFlyMode )
				continue;

			if ( p.WorldPosition.z < killZ )
			{
				var sp = arena.IsValid()
					? arena.GetSpawnTransform( Random.Shared.Int( 0, 11 ) )
					: new Transform( new Vector3( 0, 0, 24 ), Rotation.Identity, 1f );
				p.TeleportTo( sp.Position, sp.Rotation );
			}
		}
	}

	private void EnforceUniversalVoidKill()
	{
		var killZ = ArenaBuilder.CurrentKillZ;
		var alive = GetAliveRoundPlayers();
		var isRespawnMode = ActiveArenaGame is MinigameId.ChaosEvent or MinigameId.GunGameSprint or MinigameId.LaserTag;
		var anyEliminated = false;

		foreach ( var p in alive )
		{
			if ( p.WorldPosition.z >= killZ )
				continue;

			if ( isRespawnMode )
			{
				BroadcastUiSfx( HubAudioManager.SfxEliminate );
				SetBanner( $"{p.PlayerName} ist ins Void gestürzt!", 1.5f );
				p.Health = 100;
				var sp = ArenaBuilder.Instance.IsValid()
					? ArenaBuilder.Instance.GetSpawnTransform( Random.Shared.Int( 0, 11 ) )
					: new Transform( new Vector3( 0, 0, 24 ), Rotation.Identity, 1f );
				p.TeleportTo( sp.Position, sp.Rotation );
				GrantSpawnProtection( p );
			}
			else
			{
				if ( p.HasCrown )
				{
					ObjectiveHolderId = Guid.Empty;
					ObjectiveHolderName = string.Empty;
					ObjectivePosition = new Vector3( 0, 0, 62 );
				}
				if ( p.HasBomb )
				{
					ObjectiveHolderId = Guid.Empty;
				}

				EliminatePlayer( p, $"{p.PlayerName} ist ins Void gestürzt!" );
				anyEliminated = true;
			}
		}

		if ( anyEliminated && Phase == HubPhase.Playing && !isRespawnMode )
		{
			var remaining = GetAliveRoundPlayers();
			if ( remaining.Count <= 1 && ReadyPlayerCount >= 2 )
			{
				var winner = remaining.FirstOrDefault()
					?? GetAllPlayers().Where( p => p.WantsToPlay ).OrderByDescending( p => p.RoundPoints ).FirstOrDefault();
				FinishRound( winner, 200 );
			}
		}
	}

	public void FinishRound( HubPlayer winner, int winBonus )
	{
		if ( Phase != HubPhase.Playing )
			return;

		ActiveChaosModifier = ChaosModifier.None;

		foreach ( var p in GetAllPlayers() )
			ResetPlayerRoundEquipment( p );

		ObjectiveHolderId = Guid.Empty;
		ObjectiveHolderName = string.Empty;
		Phase = HubPhase.RoundEnd;
		PhaseTimer = RoundOverDuration;

		if ( winner.IsValid() )
		{
			winner.RoundWins++;
			AwardPoints( winner, winBonus );
			RoundWinnerName = winner.PlayerName;
			SetBanner( $"RUNDENSIEG: {winner.PlayerName} (+{winBonus} Pkt)!", RoundOverDuration );
			BroadcastBurstFx( winner.WorldPosition + Vector3.Up * 75f, new Color( 1f, 0.86f, 0.18f, 1f ), new Color( 0.2f, 0.85f, 1f, 0.6f ), 4.2f, shake: false );
			BroadcastConfetti( winner.WorldPosition + Vector3.Up * 85f, 28 );
		}
		else
		{
			RoundWinnerName = "Unentschieden";
			SetBanner( "UNENTSCHIEDEN!", RoundOverDuration );
		}

		SaveAllHumanProfiles();
	}

	private void TickRoundEnd( List<HubPlayer> all, List<HubPlayer> ready )
	{
		if ( PhaseTimer > 0f )
			return;

		if ( ready.Count < MinPlayersToStart )
		{
			Phase = HubPhase.Waiting;
			SwitchArena( MinigameId.None, MapId.HubPlaza );
			return;
		}

		if ( GameBlockTimer <= 0f )
			ConcludeCurrentGameBlock( all );
		else
			StartNextRoundInBlock( all );
	}

	private void ConcludeCurrentGameBlock( List<HubPlayer> all )
	{
		MarkGamePlayed( ActiveGame );
		GamesCompletedInCycle++;

		var gameChamp = all.OrderByDescending( p => p.CurrentGamePoints ).ThenByDescending( p => p.GlobalPoints ).FirstOrDefault();
		if ( gameChamp.IsValid() && gameChamp.CurrentGamePoints > 0 )
		{
			gameChamp.GameWins++;
			AwardPoints( gameChamp, 300 );
			GameChampionName = gameChamp.PlayerName;
		}
		else
		{
			GameChampionName = gameChamp.IsValid() ? gameChamp.PlayerName : "Niemand";
		}

		SaveAllHumanProfiles();

		Phase = HubPhase.GameOver;
		PhaseTimer = GameOverDuration;
		var info = MinigameCatalog.Get( ActiveGame );
		SetBanner( $"{info.Title} BEENDET! CHAMPION: {GameChampionName} (+300)", GameOverDuration );
		BroadcastConfetti( new Vector3( 0, 0, 140 ), 34 );
		BroadcastConfetti( new Vector3( 220, 140, 120 ), 24 );
		BroadcastConfetti( new Vector3( -220, -140, 120 ), 24 );
	}

	private void TickGameOver( List<HubPlayer> all, List<HubPlayer> ready )
	{
		if ( PhaseTimer > 0f )
			return;

		if ( GamesCompletedInCycle >= GamesPerCycle )
		{
			ConcludeTournamentCycle( all );
			return;
		}

		if ( ready.Count >= MinPlayersToStart )
			BeginVoting( all );
		else
		{
			Phase = HubPhase.Waiting;
			SwitchArena( MinigameId.None, MapId.HubPlaza );
		}
	}

	private void ConcludeTournamentCycle( List<HubPlayer> all )
	{
		SwitchArena( MinigameId.None, MapId.HubPlaza );
		ActiveGame = MinigameId.None;
		ActiveChaosModifier = ChaosModifier.None;
		_currentMode = null;

		var grandChamp = all.OrderByDescending( p => p.GlobalPoints ).ThenByDescending( p => p.GameWins ).FirstOrDefault();
		if ( grandChamp.IsValid() )
		{
			grandChamp.TournamentWins++;
			AwardPoints( grandChamp, 500 );
			TournamentChampionName = grandChamp.PlayerName;
		}
		else
		{
			TournamentChampionName = "Sidetron Champion";
		}

		SaveAllHumanProfiles();

		Phase = HubPhase.TournamentOver;
		PhaseTimer = TournamentOverDuration;
		RespawnPlayers( all );
		SetBanner( $"MEISTERSCHAFT #{TournamentNumber} SIEGER: {TournamentChampionName} (+500)!", TournamentOverDuration );
		BroadcastConfetti( new Vector3( 0, 0, 150 ), 42 );
		BroadcastConfetti( new Vector3( -200, 120, 140 ), 30 );
		BroadcastConfetti( new Vector3( 200, -120, 140 ), 30 );
	}

	private void TickTournamentOver( List<HubPlayer> all )
	{
		if ( PhaseTimer > 0f )
			return;

		TournamentNumber++;
		PlayedGamesBitmask = 0;
		GamesCompletedInCycle = 0;

		foreach ( var p in all )
		{
			p.GlobalPoints = 0; // Reset session points for fresh season (LifetimePoints stays persisted!)
			p.CurrentGamePoints = 0;
			p.RoundPoints = 0;
		}

		var ready = all.Where( p => p.WantsToPlay ).ToList();
		if ( ready.Count >= MinPlayersToStart )
			BeginVoting( all );
		else
			Phase = HubPhase.Waiting;
	}

	// =========================================================================
	// PROFILES, POINTS & COSMETICS HELPERS
	// =========================================================================

	private PlayerProfileData GetOrLoadProfile( string key )
	{
		if ( _profiles.TryGetValue( key, out var cached ) )
			return cached;

		var loaded = ProfileStorage.Load( key );
		_profiles[key] = loaded;
		return loaded;
	}

	private void SaveAllHumanProfiles()
	{
		foreach ( var p in GetAllPlayers() )
		{
			if ( p.IsBot || string.IsNullOrEmpty( p.ProfileKey ) )
				continue;

			var prof = GetOrLoadProfile( p.ProfileKey );
			prof.LifetimeGlobalPoints = Math.Max( prof.LifetimeGlobalPoints, p.LifetimePoints );
			prof.TotalWins = Math.Max( prof.TotalWins, p.GameWins + p.RoundWins );
			prof.EquippedSkinId = p.EquippedSkinId;
			prof.EquippedHatId = p.EquippedHatId;
			prof.EquippedTrailId = p.EquippedTrailId;
			ProfileStorage.Save( p.ProfileKey, prof );
		}
	}

	public void AwardPoints( HubPlayer player, int amount )
	{
		if ( !Networking.IsHost || !player.IsValid() || amount == 0 )
			return;

		player.RoundPoints += amount;
		player.CurrentGamePoints += amount;
		player.GlobalPoints += amount;
		player.LifetimePoints += amount;
	}

	public void EliminatePlayer( HubPlayer player, string reasonBanner )
	{
		if ( !Networking.IsHost || !player.IsValid() || !player.IsInRound )
			return;

		player.IsInRound = false;
		player.IsSpectating = true;
		ResetPlayerRoundEquipment( player );
		BroadcastUiSfx( HubAudioManager.SfxEliminate );

		if ( !string.IsNullOrEmpty( reasonBanner ) )
			SetBanner( reasonBanner, 2.0f );
	}

	public void GrantSpawnProtection( HubPlayer player, float duration = -1f )
	{
		if ( !Networking.IsHost || !player.IsValid() )
			return;

		var dur = duration > 0f ? duration : WeaponSpawnProtectionDuration;
		if ( dur <= 0f )
			return;

		player.SpawnProtectionUntil = dur;
		BroadcastEnergyRing( player.WorldPosition + Vector3.Up * 38f, new Color( 0.16f, 0.90f, 1f, 0.9f ), 3.4f );
	}

	private static void ResetPlayerRoundEquipment( HubPlayer p )
	{
		p.EquippedWeapon = WeaponId.None;
		p.Health = 100;
		p.Ammo = 1;
		p.GunGameTier = 0;
		p.HasBomb = false;
		p.HasCrown = false;
		p.HasFinishedRace = false;
		p.SpeedMultiplier = 1.0f;
		p.GravityMultiplier = 1.0f;
		p.SpawnProtectionUntil = 0f;
	}

	public void SetBanner( string text, float duration )
	{
		BannerText = text;
		BannerTimer = duration;
	}

	private void SwitchArena( MinigameId game, MapId map, string customMapPath = "" )
	{
		ActiveArenaGame = game;
		ActiveMap = map;
		ActiveCustomMapPath = customMapPath ?? string.Empty;
		IsEditMode = false;

		if ( ActiveCustomMapPath.StartsWith( "yaml:", StringComparison.OrdinalIgnoreCase ) )
		{
			var yMap = MapYamlStorage.GetMap( ActiveCustomMapPath );
			ActiveCustomMapPayload = yMap is not null ? MapYamlStorage.SerializeMap( yMap ) : string.Empty;
		}
		else
		{
			ActiveCustomMapPayload = string.Empty;
		}

		ArenaSeed = Random.Shared.Int( 1000, 999999 );
		ArenaRevision++;
		ArenaBuilder.Instance?.RebuildArena( ActiveArenaGame, ActiveMap, ActiveCustomMapPath, ArenaSeed, ArenaRevision, ActiveCustomMapPayload, ActiveLobbyYamlPayload );
	}

	public void ApplyActiveLobbyFromConfig()
	{
		var lobbyId = ModuleConfigStore.Engine.ActiveLobbyId;
		if ( !string.IsNullOrWhiteSpace( lobbyId ) && !lobbyId.Equals( "default", StringComparison.OrdinalIgnoreCase ) )
		{
			var yLobby = MapYamlStorage.GetLobby( lobbyId );
			ActiveLobbyYamlPayload = yLobby is not null ? MapYamlStorage.SerializeLobby( yLobby ) : string.Empty;
		}
		else
		{
			ActiveLobbyYamlPayload = string.Empty;
		}

		if ( ActiveMap == MapId.HubPlaza && string.IsNullOrWhiteSpace( ActiveCustomMapPath ) )
		{
			ArenaRevision++;
			ArenaBuilder.Instance?.RebuildArena( ActiveArenaGame, ActiveMap, ActiveCustomMapPath, ArenaSeed, ArenaRevision, ActiveCustomMapPayload, ActiveLobbyYamlPayload );
		}
	}

	public void ForceYamlMapPreview( YamlMapData map, MinigameId game, bool editMode )
	{
		if ( map is null ) return;
		ActiveArenaGame = game;
		ActiveMap = MapId.HubPlaza;
		ActiveCustomMapPath = $"yaml:{map.Id}";
		ActiveCustomMapPayload = MapYamlStorage.SerializeMap( map );
		IsEditMode = editMode;
		ArenaRevision++;
		ArenaBuilder.Instance?.RebuildArena( ActiveArenaGame, ActiveMap, ActiveCustomMapPath, ArenaSeed, ArenaRevision, ActiveCustomMapPayload, ActiveLobbyYamlPayload );
		if ( editMode )
			SetBanner( $"EDIT-MODUS: {map.Name} ({map.Spawns.Count} Spawns, {map.Zones.Count} Zonen, {map.Blocks.Count} Blöcke)", 4.0f );
	}

	public void ExitEditMode()
	{
		IsEditMode = false;
		SwitchArena( MinigameId.None, MapId.HubPlaza );
		RespawnPlayers( GetAllPlayers() );
	}

	public MapInfo GetMapDisplayInfo( MapId map, string customMapPath )
	{
		if ( !string.IsNullOrWhiteSpace( customMapPath ) )
		{
			if ( customMapPath.StartsWith( "yaml:", StringComparison.OrdinalIgnoreCase ) )
			{
				var yMap = MapYamlStorage.GetMap( customMapPath );
				if ( yMap is not null )
					return new MapInfo( map, yMap.Name, $"YAML Map · {yMap.Spawns.Count} Spawns · {yMap.Zones.Count} Zonen", "#38bdf8" );
			}
			var custom = CustomMapRegistry.Find( customMapPath );
			if ( custom is not null )
				return new MapInfo( map, custom.Title, custom.Theme, custom.AccentHex );
		}

		if ( map == MapId.HubPlaza )
		{
			var lobbyId = ModuleConfigStore.Engine.ActiveLobbyId;
			if ( !string.IsNullOrWhiteSpace( lobbyId ) && !lobbyId.Equals( "default", StringComparison.OrdinalIgnoreCase ) )
			{
				var yLobby = MapYamlStorage.GetLobby( lobbyId );
				if ( yLobby is not null )
					return new MapInfo( MapId.HubPlaza, yLobby.Name, "Custom YAML Lobby", "#38bdf8" );
			}

			var customLobby = CustomMapRegistry.GetCustomLobby( CustomLobbyPrefab );
			if ( customLobby is not null )
				return new MapInfo( MapId.HubPlaza, customLobby.Title, customLobby.Theme, customLobby.AccentHex );
		}

		return MapCatalog.Get( map );
	}

	private void RespawnPlayers( List<HubPlayer> players )
	{
		var arena = ArenaBuilder.Instance;
		for ( var i = 0; i < players.Count; i++ )
		{
			var spawn = arena.IsValid()
				? arena.GetSpawnTransform( i )
				: new Transform( new Vector3( 0, 0, 24 ), Rotation.Identity, 1f );

			players[i].TeleportTo( spawn.Position, spawn.Rotation );
		}
	}

	public bool IsGamePlayed( MinigameId id )
	{
		if ( id == MinigameId.None ) return true;
		return (PlayedGamesBitmask & (1 << (int)id)) != 0;
	}

	private void MarkGamePlayed( MinigameId id )
	{
		if ( id == MinigameId.None ) return;
		PlayedGamesBitmask |= (1 << (int)id);
	}

	public List<(MinigameId Game, MapId Map, string CustomMapPath)> GetVoteOptions()
	{
		var list = new List<(MinigameId, MapId, string)>( 4 );
		if ( VoteOption1 > 0 ) list.Add( ((MinigameId)VoteOption1, (MapId)VoteMap1, VoteCustomMap1 ?? string.Empty) );
		if ( VoteOption2 > 0 ) list.Add( ((MinigameId)VoteOption2, (MapId)VoteMap2, VoteCustomMap2 ?? string.Empty) );
		if ( VoteOption3 > 0 ) list.Add( ((MinigameId)VoteOption3, (MapId)VoteMap3, VoteCustomMap3 ?? string.Empty) );
		if ( VoteOption4 > 0 ) list.Add( ((MinigameId)VoteOption4, (MapId)VoteMap4, VoteCustomMap4 ?? string.Empty) );
		return list;
	}

	public int GetVotesForSlot( int slot )
	{
		return GetAllPlayers().Count( p => p.VotedSlot == slot );
	}

	public List<HubPlayer> GetAllPlayers()
	{
		return Scene.GetAllComponents<HubPlayer>()
			.Where( p => p.IsValid() )
			.OrderByDescending( p => p.GlobalPoints )
			.ThenByDescending( p => p.LifetimePoints )
			.ThenBy( p => p.PlayerName )
			.ToList();
	}

	public List<HubPlayer> GetAliveRoundPlayers()
	{
		return Scene.GetAllComponents<HubPlayer>()
			.Where( p => p.IsValid() && p.IsInRound && !p.IsSpectating )
			.ToList();
	}

	private GameObject BuildPlayerObject( string displayName, string profileKey, PlayerProfileData profile, bool isBot )
	{
		var skin = isBot
			? CosmeticsCatalog.Skins[_nextColorIndex % CosmeticsCatalog.Skins.Count]
			: CosmeticsCatalog.GetSkin( profile?.EquippedSkinId );
		_nextColorIndex++;

		var root = new GameObject( true, isBot ? $"Bot - {displayName}" : $"Player - {displayName}" );
		root.Tags.Add( "player" );
		root.NetworkMode = NetworkMode.Object;

		var cc = root.AddComponent<CharacterController>();
		cc.Radius = 16f;
		cc.Height = 68f;
		cc.StepHeight = 22f;
		cc.GroundAngle = 48f;
		cc.IgnoreLayers.Add( "player" );
		cc.IgnoreLayers.Add( "spectator" );

		var player = root.AddComponent<HubPlayer>();
		player.PlayerName = displayName;
		player.ProfileKey = profileKey;
		player.IsBot = isBot;
		player.PlayerColor = skin.PrimaryColor;
		player.EquippedSkinId = skin.Id;
		player.EquippedHatId = isBot ? CosmeticsCatalog.Hats[Random.Shared.Int( 0, 4 )].Id : (profile?.EquippedHatId ?? "hat_none");
		player.EquippedTrailId = isBot ? "trail_none" : (profile?.EquippedTrailId ?? "trail_none");
		player.LifetimePoints = profile?.LifetimeGlobalPoints ?? 0;
		player.WantsToPlay = true;

		if ( isBot )
			root.AddComponent<HubBotBrain>();

		// Citizen body
		var bodyGo = new GameObject( true, "Body" );
		bodyGo.SetParent( root, false );
		var skinned = bodyGo.AddComponent<SkinnedModelRenderer>();
		skinned.Model = Model.Load( "models/citizen/citizen.vmdl" );
		skinned.Tint = skin.PrimaryColor;
		var anim = bodyGo.AddComponent<CitizenAnimationHelper>();
		anim.Target = skinned;

		// Overhead Bomb visual
		var bombGo = new GameObject( false, "BombVisual" );
		bombGo.SetParent( root, false );
		bombGo.LocalPosition = new Vector3( 0, 0, 96 );
		bombGo.LocalScale = new Vector3( 0.45f );
		var bombMesh = bombGo.AddComponent<ModelRenderer>();
		bombMesh.Model = Model.Sphere;
		bombMesh.MaterialOverride = Material.Load( "materials/default.vmat" );
		bombMesh.Tint = Color.Red;
		var bombLight = bombGo.AddComponent<PointLight>();
		bombLight.LightColor = new Color( 1f, 0.2f, 0.05f, 1f );
		bombLight.Radius = 260f;
		bombLight.Shadows = false;

		// Overhead Crown visual
		var crownGo = new GameObject( false, "CrownVisual" );
		crownGo.SetParent( root, false );
		crownGo.LocalPosition = new Vector3( 0, 0, 88 );
		crownGo.LocalScale = new Vector3( 0.55f, 0.55f, 0.34f );
		var crownMesh = crownGo.AddComponent<ModelRenderer>();
		crownMesh.Model = Model.Cube;
		crownMesh.MaterialOverride = Material.Load( "materials/default.vmat" );
		crownMesh.Tint = new Color( 1f, 0.86f, 0.12f, 1f );
		var crownLight = crownGo.AddComponent<PointLight>();
		crownLight.LightColor = new Color( 1f, 0.86f, 0.16f, 1f );
		crownLight.Radius = 260f;
		crownLight.Shadows = false;

		// 3D Overhead Nameplate & HP Bar
		var uiGo = new GameObject( true, "OverheadUI" );
		uiGo.SetParent( root, false );
		uiGo.LocalPosition = new Vector3( 0, 0, 96 );
		uiGo.LocalScale = new Vector3( 2.4f );
		var wp = uiGo.AddComponent<WorldPanel>();
		wp.Billboard = TextRenderer.BillboardMode.Always;
		wp.PanelSize = new Vector2( 460f, 180f );
		wp.RenderScale = 1.0f;
		wp.Lighting = false;
		uiGo.AddComponent<PlayerOverheadPanel>();

		return root;
	}

	// =========================================================================
	// NETWORK RPCs (Client -> Host & Host -> Broadcast)
	// =========================================================================

	[Rpc.Host]
	public void RequestVoteSlot( Guid playerId, int slotIndex )
	{
		if ( !Networking.IsHost || Phase != HubPhase.Voting )
			return;

		var options = GetVoteOptions();
		if ( slotIndex < 0 || slotIndex >= options.Count )
			return;

		var player = GetAllPlayers().FirstOrDefault( p => p.GameObject.Id == playerId );
		if ( !player.IsValid() )
			return;

		player.VotedSlot = slotIndex;
	}

	[Rpc.Host]
	public void RequestEquipCosmetic( Guid playerId, string cosmeticId )
	{
		if ( !Networking.IsHost )
			return;

		var item = CosmeticsCatalog.Find( cosmeticId );
		if ( item is null )
			return;

		var player = GetAllPlayers().FirstOrDefault( p => p.GameObject.Id == playerId );
		if ( !player.IsValid() )
			return;

		// Verify player has reached the Lifetime Global Points threshold!
		if ( player.LifetimePoints < item.UnlockPoints )
			return;

		switch ( item.Slot )
		{
			case CosmeticSlot.Skin:
				player.EquippedSkinId = item.Id;
				player.PlayerColor = item.PrimaryColor;
				break;
			case CosmeticSlot.Hat:
				player.EquippedHatId = item.Id;
				break;
			case CosmeticSlot.Trail:
				player.EquippedTrailId = item.Id;
				break;
		}

		SaveAllHumanProfiles();
		BroadcastWorldSfx( HubAudioManager.SfxUnlockItem, player.WorldPosition );
		BroadcastPickupSparkle( player.WorldPosition + Vector3.Up * 64f, item.PrimaryColor, 14 );
	}

	[Rpc.Host]
	public void RequestLobbyPracticeShot( Guid playerId, Vector3 aimDir )
	{
		if ( !Networking.IsHost || ActiveMap != MapId.HubPlaza )
			return;

		var player = GetAllPlayers().FirstOrDefault( p => p.GameObject.Id == playerId );
		if ( !player.IsValid() )
			return;

		var spec = WeaponCatalog.Get( WeaponId.LaserRifle );
		var hit = PvpCombatHelper.FireWeaponRay( this, player, aimDir, spec, new List<HubPlayer>(), player.PlayerColor );
		if ( hit.HitTarget is not null )
		{
			hit.HitTarget.IsActive = false;
			hit.HitTarget.RespawnTimer = 3.0f;
			BroadcastTargetPlate( hit.HitTarget.Index, false );
			BroadcastWorldSfx( HubAudioManager.SfxCoin, hit.EndPos, 1.2f );
			BroadcastPickupSparkle( hit.EndPos, Color.Yellow, 10 );
			player.NotifyHitFeedback( 3, 0, "ZIELSCHEIBE!" );
		}
	}

	[Rpc.Host]
	public void RequestSetWantsToPlay( Guid playerId, bool wantsToPlay )
	{
		if ( !Networking.IsHost )
			return;

		var player = GetAllPlayers().FirstOrDefault( p => p.GameObject.Id == playerId );
		if ( !player.IsValid() )
			return;

		player.WantsToPlay = wantsToPlay;

		if ( !wantsToPlay && player.IsInRound )
		{
			player.IsInRound = false;
			player.IsSpectating = true;
			ResetPlayerRoundEquipment( player );
		}
		else if ( wantsToPlay && (Phase == HubPhase.Waiting || Phase == HubPhase.Voting) )
		{
			player.IsSpectating = false;
			player.IsInRound = true;
			var arena = ArenaBuilder.Instance;
			var spawn = arena.IsValid() ? arena.GetSpawnTransform( 0 ) : new Transform( new Vector3( 0, 0, 24 ), Rotation.Identity, 1f );
			player.TeleportTo( spawn.Position, spawn.Rotation );
		}
	}

	[Rpc.Host]
	public void RequestPlayerAction( Guid actorId, Vector3 aimDir )
	{
		if ( !Networking.IsHost || Phase != HubPhase.Playing || _currentMode is null )
			return;

		var active = GetAliveRoundPlayers();
		var actor = active.FirstOrDefault( p => p.GameObject.Id == actorId );
		if ( !actor.IsValid() )
			return;

		// Fair PvP: attacking while spawn-protected ends your own shield immediately
		if ( actor.IsSpawnProtected )
			actor.SpawnProtectionUntil = 0f;

		_currentMode.OnPlayerAction( this, actor, aimDir, active );
	}

	[Rpc.Host]
	public void RequestAddBot()
	{
		if ( !Networking.IsHost || !Rpc.Caller.IsHost || TotalPlayerCount >= 12 )
			return;

		var name = BotNames[_nextBotNumber % BotNames.Length];
		if ( _nextBotNumber >= BotNames.Length )
			name = $"{name} {_nextBotNumber + 1}";
		_nextBotNumber++;

		var arena = ArenaBuilder.Instance;
		var spawn = arena.IsValid() ? arena.GetSpawnTransform( TotalPlayerCount ) : new Transform( new Vector3( 0, 0, 24 ), Rotation.Identity, 1f );
		var botGo = BuildPlayerObject( name, $"bot_{_nextBotNumber}", null, isBot: true );
		botGo.WorldTransform = spawn;
		botGo.NetworkSpawn();

		var bot = botGo.Components.Get<HubPlayer>();
		if ( bot.IsValid() )
		{
			var inLobby = Phase == HubPhase.Waiting || Phase == HubPhase.Voting || Phase == HubPhase.TournamentOver;
			bot.WantsToPlay = true;
			bot.IsInRound = inLobby;
			bot.IsSpectating = !inLobby;
		}
	}

	[Rpc.Host]
	public void RequestRemoveBot()
	{
		if ( !Networking.IsHost || !Rpc.Caller.IsHost )
			return;

		var bot = GetAllPlayers().LastOrDefault( p => p.IsBot );
		if ( bot.IsValid() )
			bot.GameObject.Destroy();
	}

	[Rpc.Host]
	public void RequestSkipToNextVote()
	{
		if ( !Networking.IsHost || !Rpc.Caller.IsHost )
			return;

		var all = GetAllPlayers();
		if ( ActiveGame != MinigameId.None )
			ConcludeCurrentGameBlock( all );
		else if ( all.Count( p => p.WantsToPlay ) >= MinPlayersToStart )
			BeginVoting( all );
	}

	[Rpc.Host]
	public void RequestForceGame( int gameId )
	{
		if ( !Networking.IsHost || !Rpc.Caller.IsHost )
			return;

		var target = (MinigameId)gameId;
		if ( !_modes.ContainsKey( target ) )
			return;

		var map = MinigameCatalog.PickMapForGame( target );
		StartMinigameBlock( target, map, string.Empty, GetAllPlayers() );
	}

	[Rpc.Host]
	public void RequestForceCustomMap( int customMapIndex, int gameId )
	{
		if ( !Networking.IsHost || !Rpc.Caller.IsHost )
			return;

		CustomMapRegistry.Refresh( CustomMaps, CustomLobbyPrefab, AutoDiscoverCustomMaps );
		var arenaCustoms = CustomMapRegistry.All.Where( c => !c.IsCustomLobby ).ToList();
		if ( customMapIndex < 1 || customMapIndex > arenaCustoms.Count )
		{
			Log.Info( $"[Sidetron Hub] Ungültiger Custom-Map-Index {customMapIndex}. Verfügbar: 1..{arenaCustoms.Count} (nutze 'hub_maps')." );
			return;
		}

		var entry = arenaCustoms[customMapIndex - 1];
		var target = (MinigameId)gameId;
		if ( !_modes.ContainsKey( target ) )
			target = entry.CompatibleGames.Count > 0 ? entry.CompatibleGames[0] : MinigameId.BombTag;

		StartMinigameBlock( target, MinigameCatalog.PickMapForGame( target ), entry.ResourcePath, GetAllPlayers() );
	}

	// ---- Broadcast Sync RPCs for Arena, Weapons, Audio & VFX ----

	[Rpc.Broadcast]
	public void BroadcastTileState( int tileIndex, bool active, bool crumbling )
	{
		ArenaBuilder.Instance?.ApplyTileState( tileIndex, active, crumbling );
	}

	[Rpc.Broadcast]
	public void BroadcastTilePaint( int tileIndex, Color color, Guid ownerId )
	{
		ArenaBuilder.Instance?.ApplyTilePaint( tileIndex, color, ownerId );
	}

	[Rpc.Broadcast]
	public void BroadcastCoinSlot( int slotIndex, bool available )
	{
		ArenaBuilder.Instance?.SetCoinSlotAvailable( slotIndex, available );
	}

	[Rpc.Broadcast]
	public void BroadcastTargetPlate( int index, bool active )
	{
		ArenaBuilder.Instance?.SetTargetPlateActive( index, active );
	}

	[Rpc.Broadcast( NetFlags.Unreliable )]
	public void BroadcastWeaponBeam( Vector3 start, Vector3 end, Color color, float thickness = 0.12f )
	{
		var go = new GameObject( true, "WeaponBeamFX" );
		go.NetworkMode = NetworkMode.Never;
		var beam = go.AddComponent<BeamTracerFx>();
		beam.StartPos = start;
		beam.EndPos = end;
		beam.BeamColor = color;
		beam.Thickness = thickness;
	}

	[Rpc.Broadcast]
	public void BroadcastBurstFx( Vector3 position, Color primary, Color secondary, float maxScale = 4.5f, bool shake = true )
	{
		var go = new GameObject( true, "HubExplosionFX" );
		go.NetworkMode = NetworkMode.Never;
		go.WorldPosition = position;
		var fx = go.AddComponent<HubExplosionFx>();
		fx.PrimaryColor = primary;
		fx.SecondaryColor = secondary;
		fx.MaxScale = maxScale;
		fx.ShakeCamera = shake;
	}

	[Rpc.Broadcast( NetFlags.Unreliable )]
	public void BroadcastWorldSfx( string soundPath, Vector3 position, float pitch = 1.0f )
	{
		HubAudioManager.PlayWorld( soundPath, position, pitch );
	}

	[Rpc.Broadcast( NetFlags.Unreliable )]
	public void BroadcastUiSfx( string soundPath, float pitch = 1.0f )
	{
		HubAudioManager.PlayUi( soundPath, pitch );
	}

	[Rpc.Broadcast( NetFlags.Unreliable )]
	public void BroadcastConfetti( Vector3 position, int count = 26 )
	{
		HubVfx.SpawnConfetti( Scene, position, count );
	}

	[Rpc.Broadcast( NetFlags.Unreliable )]
	public void BroadcastEnergyRing( Vector3 position, Color color, float maxScale = 4.2f )
	{
		HubVfx.SpawnEnergyRing( Scene, position, color, maxScale );
	}

	[Rpc.Broadcast( NetFlags.Unreliable )]
	public void BroadcastPickupSparkle( Vector3 position, Color color, int count = 10 )
	{
		HubVfx.SpawnPickupSparkle( Scene, position, color, count );
	}

	// ---- Developer Console Commands (Host) ----

	[ConCmd( "hub_addbot", Help = "Spawnt einen Übungs-Bot im Sidetron Game Hub (Host)." )]
	public static void ConCmdAddBot() => Instance?.RequestAddBot();

	[ConCmd( "hub_removebot", Help = "Entfernt einen Übungs-Bot (Host)." )]
	public static void ConCmdRemoveBot() => Instance?.RequestRemoveBot();

	[ConCmd( "hub_nextgame", Help = "Beendet das aktuelle Spiel und startet das nächste Voting (Host)." )]
	public static void ConCmdNextGame() => Instance?.RequestSkipToNextVote();

	[ConCmd( "hub_play", Help = "Startet direkt eines der 18 Minigames (1-18, Host)." )]
	public static void ConCmdPlay( int gameId ) => Instance?.RequestForceGame( gameId );

	[ConCmd( "hub_maps", Help = "Listet alle gefundenen Custom Maps und ihre Index-Nummern auf." )]
	public static void ConCmdListMaps()
	{
		if ( Instance.IsValid() )
			CustomMapRegistry.Refresh( Instance.CustomMaps, Instance.CustomLobbyPrefab, Instance.AutoDiscoverCustomMaps );

		var customs = CustomMapRegistry.All.Where( c => !c.IsCustomLobby ).ToList();
		Log.Info( $"=== Sidetron Custom Maps ({customs.Count}) ===" );
		for ( var i = 0; i < customs.Count; i++ )
		{
			Log.Info( $"  [{i + 1}] {customs[i].Title} ({customs[i].ResourcePath}) — {customs[i].CompatibleGames.Count} Modi" );
		}
		var lobby = CustomMapRegistry.GetCustomLobby( Instance?.CustomLobbyPrefab );
		if ( lobby is not null )
			Log.Info( $"  [LOBBY] {lobby.Title} ({lobby.ResourcePath})" );
	}

	[ConCmd( "hub_playcustom", Help = "Startet eine Custom Map per Index + optional Minigame-ID (z.B. 'hub_playcustom 1 17')." )]
	public static void ConCmdPlayCustom( int mapIndex, int gameId = 0 ) => Instance?.RequestForceCustomMap( mapIndex, gameId );

	[Rpc.Host]
	public void SubmitAdminCommand( string rawCommand )
	{
		if ( !Networking.IsHost ) return;
		var caller = Rpc.Caller;
		var actor = caller is not null ? GetAllPlayers().FirstOrDefault( p => p.Network.Owner == caller ) : null;
		var result = AdminCommandSystem.Execute( this, caller, actor, rawCommand );
		LastAdminFeedback = result;
		Log.Info( $"[SidetronAdmin] {result}" );
	}

	[Rpc.Host]
	public void PlaceBuildItemRpc( string preset, Vector3 pos, float yaw, string colorHex, string holoText )
	{
		if ( !Networking.IsHost ) return;
		var result = AdminCommandSystem.PlaceBuildItem( this, Rpc.Caller, preset, pos, yaw, colorHex, holoText );
		LastAdminFeedback = result;
	}

	[ConCmd( "hub_cmd", Help = "Führt einen Sidetron Admin-Befehl aus (z.B. 'hub_cmd /map create arena1')." )]
	public static void ConCmdAdminExec( string a1 = "", string a2 = "", string a3 = "", string a4 = "", string a5 = "", string a6 = "" )
	{
		var joined = string.Join( " ", new[] { a1, a2, a3, a4, a5, a6 }.Where( s => !string.IsNullOrWhiteSpace( s ) ) );
		ExecuteConsoleAdmin( string.IsNullOrWhiteSpace( joined ) ? "/help" : joined );
	}

	[ConCmd( "hub_map", Help = "Map-Builder Befehl (z.B. 'hub_map create arena1', 'hub_map addspawn', 'hub_map save')." )]
	public static void ConCmdMap( string sub = "list", string a1 = "", string a2 = "", string a3 = "", string a4 = "" )
	{
		var joined = string.Join( " ", new[] { "/map", sub, a1, a2, a3, a4 }.Where( s => !string.IsNullOrWhiteSpace( s ) ) );
		ExecuteConsoleAdmin( joined );
	}

	[ConCmd( "hub_game", Help = "Modul-Engine Befehl (z.B. 'hub_game list', 'hub_game info crown_chase', 'hub_game set crown_chase duration 45')." )]
	public static void ConCmdGame( string sub = "list", string a1 = "", string a2 = "", string a3 = "", string a4 = "" )
	{
		var joined = string.Join( " ", new[] { "/game", sub, a1, a2, a3, a4 }.Where( s => !string.IsNullOrWhiteSpace( s ) ) );
		ExecuteConsoleAdmin( joined );
	}

	[ConCmd( "hub_lobby", Help = "Lobby-System Befehl (z.B. 'hub_lobby list', 'hub_lobby create vip', 'hub_lobby switch vip')." )]
	public static void ConCmdLobby( string sub = "list", string a1 = "", string a2 = "", string a3 = "", string a4 = "" )
	{
		var joined = string.Join( " ", new[] { "/lobby", sub, a1, a2, a3, a4 }.Where( s => !string.IsNullOrWhiteSpace( s ) ) );
		ExecuteConsoleAdmin( joined );
	}

	private static void ExecuteConsoleAdmin( string command )
	{
		if ( Instance is null || !Instance.IsValid() ) return;
		if ( Networking.IsHost || !Networking.IsActive )
		{
			var localPlayer = HubPlayer.Local;
			var result = AdminCommandSystem.Execute( Instance, null, localPlayer, command );
			Instance.LastAdminFeedback = result;
			Log.Info( result );
		}
		else
		{
			Instance.SubmitAdminCommand( command );
		}
	}

	[ConCmd( "hub_admin_add", Help = "Fügt eine SteamID64 als Server-Admin hinzu (Server-Konsole)." )]
	public static void ConCmdAdminAdd( string steamId64 )
	{
		if ( !Networking.IsHost && Networking.IsActive ) return;
		var res = AdminCommandSystem.Execute( Instance, null, null, $"/admin add {steamId64}" );
		Log.Info( res );
	}
}
