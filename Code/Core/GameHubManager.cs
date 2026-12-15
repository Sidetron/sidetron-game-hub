using Sandbox.Citizen;
using Sandbox.Network;
using System.Threading.Tasks;
using SidetronGameHub.UI;

namespace SidetronGameHub;

/// <summary>
/// Central host-authoritative manager for Sidetron Game Hub:
/// - Lobby Waiting + Spectate / Join-Next-Round preference
/// - Game Voting among remaining unplayed games in the 10-game Championship Cycle
/// - 5-Minute Multi-Round Game Blocks per minigame
/// - Global Scoreboard points & wins tracking across all 10 games
/// - Grand Championship Finale after 10 games -> automatic fresh cycle
/// </summary>
[Title( "Game Hub Manager" )]
[Category( "Sidetron Game Hub" )]
[Icon( "sports_esports" )]
public sealed class GameHubManager : Component, Component.INetworkListener
{
	public static GameHubManager Instance { get; private set; }

	[Property, Group( "Lobby" )] public bool AutoStartServer { get; set; } = true;
	[Property, Group( "Lobby" )] public int MinPlayersToStart { get; set; } = 2;

	[Property, Group( "Timing (Seconds)" )] public float VoteDuration { get; set; } = 18.0f;
	[Property, Group( "Timing (Seconds)" )] public float GameBlockDuration { get; set; } = 300.0f; // 5 minutes per minigame
	[Property, Group( "Timing (Seconds)" )] public float RoundCountdownDuration { get; set; } = 3.5f;
	[Property, Group( "Timing (Seconds)" )] public float RoundOverDuration { get; set; } = 4.5f;
	[Property, Group( "Timing (Seconds)" )] public float GameOverDuration { get; set; } = 7.0f;
	[Property, Group( "Timing (Seconds)" )] public float TournamentOverDuration { get; set; } = 12.0f;

	// ---- Synchronized Hub & Championship State ----
	[Sync( SyncFlags.FromHost )] public HubPhase Phase { get; set; } = HubPhase.LobbyWaiting;
	[Sync( SyncFlags.FromHost )] public MinigameId ActiveArenaGame { get; set; } = MinigameId.None;
	[Sync( SyncFlags.FromHost )] public MinigameId ActiveGame { get; set; } = MinigameId.None;
	[Sync( SyncFlags.FromHost )] public int ArenaSeed { get; set; } = 1337;
	[Sync( SyncFlags.FromHost )] public int ArenaRevision { get; set; }

	[Sync( SyncFlags.FromHost )] public TimeUntil PhaseTimer { get; set; }
	[Sync( SyncFlags.FromHost )] public TimeUntil GameBlockTimer { get; set; }
	[Sync( SyncFlags.FromHost )] public TimeUntil RoundTimer { get; set; }

	[Sync( SyncFlags.FromHost )] public int TournamentNumber { get; set; } = 1;
	[Sync( SyncFlags.FromHost )] public int GamesCompletedInCycle { get; set; }
	[Sync( SyncFlags.FromHost )] public int CurrentRoundNumber { get; set; }
	[Sync( SyncFlags.FromHost )] public int PlayedGamesBitmask { get; set; }

	// Up to 4 voting options offered before each game
	[Sync( SyncFlags.FromHost )] public int VoteOption1 { get; set; }
	[Sync( SyncFlags.FromHost )] public int VoteOption2 { get; set; }
	[Sync( SyncFlags.FromHost )] public int VoteOption3 { get; set; }
	[Sync( SyncFlags.FromHost )] public int VoteOption4 { get; set; }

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
	[Sync( SyncFlags.FromHost )] public float CurrentFuseDuration { get; set; } = 16.0f;
	[Sync( SyncFlags.FromHost )] public float LavaHeight { get; set; } = -35f;
	[Sync( SyncFlags.FromHost )] public int TargetColorIndex { get; set; }
	[Sync( SyncFlags.FromHost )] public bool PanicTilesDropped { get; set; }
	[Sync( SyncFlags.FromHost )] public TimeUntil PanicTimer { get; set; }
	[Sync( SyncFlags.FromHost )] public int TrafficLightState { get; set; }
	[Sync( SyncFlags.FromHost )] public TimeUntil TrafficLightTimer { get; set; }
	[Sync( SyncFlags.FromHost )] public float SpinnerAngle { get; set; }
	[Sync( SyncFlags.FromHost )] public float SpinnerSpeed { get; set; } = 60f;

	[Sync( SyncFlags.FromHost )] public int ReadyPlayerCount { get; set; }
	[Sync( SyncFlags.FromHost )] public int AliveInRoundCount { get; set; }
	[Sync( SyncFlags.FromHost )] public int TotalPlayerCount { get; set; }
	[Sync( SyncFlags.FromHost )] public int BotCount { get; set; }

	private readonly Dictionary<MinigameId, IMinigameMode> _modes = new();
	private IMinigameMode _currentMode;

	private static readonly Color[] Palette =
	{
		new( 0.24f, 0.72f, 0.98f, 1f ),
		new( 0.26f, 0.86f, 0.54f, 1f ),
		new( 0.98f, 0.78f, 0.18f, 1f ),
		new( 0.72f, 0.44f, 0.98f, 1f ),
		new( 0.98f, 0.42f, 0.66f, 1f ),
		new( 0.18f, 0.90f, 0.86f, 1f ),
		new( 0.98f, 0.54f, 0.22f, 1f ),
		new( 0.64f, 0.92f, 0.26f, 1f )
	};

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
	}

	protected override void OnEnabled()
	{
		Instance = this;
		if ( _modes.Count == 0 )
			RegisterModes();
	}

	protected override void OnDestroy()
	{
		if ( Instance == this )
			Instance = null;
	}

	private void RegisterModes()
	{
		IMinigameMode[] all =
		{
			new BombTagMode(),
			new FloorIsLavaMode(),
			new ColorPanicMode(),
			new TileDropMode(),
			new RedLightGreenLightMode(),
			new KingOfTheHillMode(),
			new CrownChaseMode(),
			new SumoRingMode(),
			new CoinRushMode(),
			new SpinnerSweepMode()
		};

		foreach ( var m in all )
			_modes[m.Id] = m;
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
		var spawn = arena.IsValid() ? arena.GetSpawnTransform( TotalPlayerCount ) : new Transform( new Vector3( 0, 0, 24 ), Rotation.Identity, 1f );

		var playerGo = BuildPlayerObject( channel.DisplayName, isBot: false );
		playerGo.WorldTransform = spawn;
		playerGo.NetworkSpawn( channel );

		var player = playerGo.Components.Get<HubPlayer>();
		if ( player.IsValid() )
		{
			player.WantsToPlay = true;
			var inLobby = Phase == HubPhase.LobbyWaiting || Phase == HubPhase.GameVoting || Phase == HubPhase.TournamentOver;
			player.IsInRound = inLobby;
			player.IsSpectating = !inLobby;
			player.TeleportTo( spawn.Position, spawn.Rotation );
		}

		Log.Info( $"[SidetronGameHub] Player joined: {channel.DisplayName}" );
	}

	public void OnDisconnected( Connection channel )
	{
		if ( !Networking.IsHost )
			return;

		if ( Phase == HubPhase.RoundPlaying && _currentMode is not null )
		{
			_currentMode.OnPlayerDisconnected( this, GetAliveRoundPlayers() );
		}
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

		switch ( Phase )
		{
			case HubPhase.LobbyWaiting:
				TickLobbyWaiting( allPlayers, readyPlayers );
				break;

			case HubPhase.GameVoting:
				TickGameVoting( allPlayers, readyPlayers );
				break;

			case HubPhase.RoundCountdown:
				TickRoundCountdown( readyPlayers );
				break;

			case HubPhase.RoundPlaying:
				TickRoundPlaying( aliveInRound );
				break;

			case HubPhase.RoundOver:
				TickRoundOver( allPlayers, readyPlayers );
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
	// HUB PHASE STATE MACHINE
	// =========================================================================

	private void TickLobbyWaiting( List<HubPlayer> all, List<HubPlayer> ready )
	{
		if ( ActiveArenaGame != MinigameId.None )
			SwitchArena( MinigameId.None );

		// In Lobby Plaza, players who want to play can freely run around; spectators watch
		foreach ( var p in all )
		{
			p.HasBomb = false;
			p.HasCrown = false;
			p.SpeedMultiplier = 1.0f;
			p.IsSpectating = !p.WantsToPlay;
			p.IsInRound = p.WantsToPlay;
		}

		if ( ready.Count >= MinPlayersToStart )
		{
			BeginGameVoting( all );
		}
	}

	private void BeginGameVoting( List<HubPlayer> all )
	{
		SwitchArena( MinigameId.None );
		ActiveGame = MinigameId.None;
		_currentMode = null;
		Phase = HubPhase.GameVoting;
		PhaseTimer = VoteDuration;
		LiveObjectiveText = "STIMME FÜR DAS NÄCHSTE MINIGAME AB!";
		LiveSubText = $"Spiel {GamesCompletedInCycle + 1} von {MinigameCatalog.All.Count} · Klicke auf dein Lieblingsspiel!";

		foreach ( var p in all )
		{
			p.VotedGame = MinigameId.None;
			p.HasBomb = false;
			p.HasCrown = false;
			p.HasFinishedRace = false;
			p.SpeedMultiplier = 1.0f;
			p.IsSpectating = !p.WantsToPlay;
			p.IsInRound = p.WantsToPlay;
		}

		RespawnPlayers( all.Where( p => p.WantsToPlay ).ToList() );
		PopulateVoteOptions();
		SetBanner( "ABSTIMMUNG GESTARTET — WÄHLE DAS NÄCHSTE SPIEL!", 2.6f );
	}

	private void PopulateVoteOptions()
	{
		var unplayed = MinigameCatalog.All
			.Where( m => !IsGamePlayed( m.Id ) )
			.Select( m => (int)m.Id )
			.OrderBy( _ => Random.Shared.Int( 0, 10000 ) )
			.Take( 4 )
			.ToList();

		VoteOption1 = unplayed.Count > 0 ? unplayed[0] : 0;
		VoteOption2 = unplayed.Count > 1 ? unplayed[1] : 0;
		VoteOption3 = unplayed.Count > 2 ? unplayed[2] : 0;
		VoteOption4 = unplayed.Count > 3 ? unplayed[3] : 0;
	}

	private void TickGameVoting( List<HubPlayer> all, List<HubPlayer> ready )
	{
		if ( ready.Count < MinPlayersToStart )
		{
			Phase = HubPhase.LobbyWaiting;
			return;
		}

		// Sync live spectate toggle while in lobby
		foreach ( var p in all )
			p.IsSpectating = !p.WantsToPlay;

		// If only 1 unplayed game remains or all human players voted, speed up finish
		var options = GetVoteOptions();
		if ( options.Count == 1 && PhaseTimer.Relative > 4.0f )
			PhaseTimer = 4.0f;

		var humans = all.Where( p => !p.IsBot ).ToList();
		if ( humans.Count > 0 && humans.All( h => h.VotedGame != MinigameId.None ) && PhaseTimer.Relative > 3.0f )
		{
			PhaseTimer = 3.0f;
		}

		if ( PhaseTimer <= 0f )
		{
			var winner = ResolveVotedGame( all, options );
			StartMinigameBlock( winner, all );
		}
	}

	private MinigameId ResolveVotedGame( List<HubPlayer> all, List<MinigameId> options )
	{
		if ( options.Count == 0 )
			return MinigameId.BombTag;

		var tally = options.ToDictionary( id => id, _ => 0 );
		foreach ( var p in all )
		{
			if ( tally.ContainsKey( p.VotedGame ) )
				tally[p.VotedGame]++;
		}

		var maxVotes = tally.Values.Max();
		var top = tally.Where( kv => kv.Value == maxVotes ).Select( kv => kv.Key ).ToList();
		return Random.Shared.FromList( top );
	}

	private void StartMinigameBlock( MinigameId game, List<HubPlayer> all )
	{
		ActiveGame = game;
		CurrentRoundNumber = 0;
		GameBlockTimer = GameBlockDuration; // 5 minutes!
		_modes.TryGetValue( game, out _currentMode );

		foreach ( var p in all )
		{
			p.CurrentGamePoints = 0;
			p.RoundPoints = 0;
			p.VotedGame = MinigameId.None;
		}

		StartNextRoundInBlock( all );
	}

	private void StartNextRoundInBlock( List<HubPlayer> all )
	{
		CurrentRoundNumber++;
		SwitchArena( ActiveGame );

		Phase = HubPhase.RoundCountdown;
		PhaseTimer = RoundCountdownDuration;
		RoundWinnerName = string.Empty;
		ObjectiveHolderId = Guid.Empty;
		ObjectiveHolderName = string.Empty;
		ObjectivePosition = Vector3.Zero;

		var ready = all.Where( p => p.WantsToPlay ).ToList();
		foreach ( var p in all )
		{
			p.RoundPoints = 0;
			p.HasBomb = false;
			p.HasCrown = false;
			p.HasFinishedRace = false;
			p.SpeedMultiplier = 1.0f;
			p.IsInRound = p.WantsToPlay;
			p.IsSpectating = !p.WantsToPlay;
		}

		RespawnPlayers( ready );

		var info = MinigameCatalog.Get( ActiveGame );
		LiveObjectiveText = $"{info.Title.ToUpperInvariant()} — RUNDE {CurrentRoundNumber}";
		LiveSubText = info.Tip;
		SetBanner( $"{info.Title.ToUpperInvariant()} · RUNDE {CurrentRoundNumber}", 2.5f );
	}

	private void TickRoundCountdown( List<HubPlayer> ready )
	{
		if ( ready.Count < MinPlayersToStart )
		{
			Phase = HubPhase.LobbyWaiting;
			SwitchArena( MinigameId.None );
			return;
		}

		if ( PhaseTimer <= 0f )
		{
			Phase = HubPhase.RoundPlaying;
			var activePlayers = GetAliveRoundPlayers();
			_currentMode?.OnRoundStart( this, activePlayers );
		}
	}

	private void TickRoundPlaying( List<HubPlayer> aliveInRound )
	{
		if ( _currentMode is null )
		{
			FinishRound( aliveInRound.FirstOrDefault(), 100 );
			return;
		}

		_currentMode.OnRoundTick( this, aliveInRound, Time.Delta );
	}

	public void FinishRound( HubPlayer winner, int winBonus )
	{
		if ( Phase != HubPhase.RoundPlaying )
			return;

		foreach ( var p in GetAllPlayers() )
		{
			p.HasBomb = false;
			p.HasCrown = false;
			p.SpeedMultiplier = 1.0f;
		}

		ObjectiveHolderId = Guid.Empty;
		ObjectiveHolderName = string.Empty;
		Phase = HubPhase.RoundOver;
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
	}

	private void TickRoundOver( List<HubPlayer> all, List<HubPlayer> ready )
	{
		if ( PhaseTimer > 0f )
			return;

		if ( ready.Count < MinPlayersToStart )
		{
			Phase = HubPhase.LobbyWaiting;
			SwitchArena( MinigameId.None );
			return;
		}

		// Has the 5-minute game block expired? Move to GameOver podium -> Next Vote!
		if ( GameBlockTimer <= 0f )
		{
			ConcludeCurrentGameBlock( all );
		}
		else
		{
			StartNextRoundInBlock( all );
		}
	}

	private void ConcludeCurrentGameBlock( List<HubPlayer> all )
	{
		MarkGamePlayed( ActiveGame );
		GamesCompletedInCycle = CountPlayedGames();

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

		// All 10 games completed? Grand Championship Finale!
		if ( GamesCompletedInCycle >= MinigameCatalog.All.Count )
		{
			ConcludeTournamentCycle( all );
			return;
		}

		if ( ready.Count >= MinPlayersToStart )
		{
			BeginGameVoting( all );
		}
		else
		{
			Phase = HubPhase.LobbyWaiting;
			SwitchArena( MinigameId.None );
		}
	}

	private void ConcludeTournamentCycle( List<HubPlayer> all )
	{
		SwitchArena( MinigameId.None );
		ActiveGame = MinigameId.None;
		_currentMode = null;

		var grandChamp = all.OrderByDescending( p => p.GlobalPoints ).ThenByDescending( p => p.GameWins ).FirstOrDefault();
		if ( grandChamp.IsValid() )
		{
			grandChamp.TournamentWins++;
			TournamentChampionName = grandChamp.PlayerName;
		}
		else
		{
			TournamentChampionName = "Sidetron Champion";
		}

		Phase = HubPhase.TournamentOver;
		PhaseTimer = TournamentOverDuration;
		RespawnPlayers( all );
		SetBanner( $"MEISTERSCHAFT #{TournamentNumber} SIEGER: {TournamentChampionName}!", TournamentOverDuration );
		BroadcastConfetti( new Vector3( 0, 0, 150 ), 42 );
		BroadcastConfetti( new Vector3( -200, 120, 140 ), 30 );
		BroadcastConfetti( new Vector3( 200, -120, 140 ), 30 );
	}

	private void TickTournamentOver( List<HubPlayer> all )
	{
		if ( PhaseTimer > 0f )
			return;

		// Start a brand-new 10-game championship cycle!
		TournamentNumber++;
		PlayedGamesBitmask = 0;
		GamesCompletedInCycle = 0;

		foreach ( var p in all )
		{
			p.GlobalPoints = 0;
			p.CurrentGamePoints = 0;
			p.RoundPoints = 0;
		}

		var ready = all.Where( p => p.WantsToPlay ).ToList();
		if ( ready.Count >= MinPlayersToStart )
			BeginGameVoting( all );
		else
			Phase = HubPhase.LobbyWaiting;
	}

	// =========================================================================
	// GAMEPLAY HELPERS
	// =========================================================================

	public void AwardPoints( HubPlayer player, int amount )
	{
		if ( !Networking.IsHost || !player.IsValid() || amount == 0 )
			return;

		player.RoundPoints += amount;
		player.CurrentGamePoints += amount;
		player.GlobalPoints += amount;
	}

	public void EliminatePlayer( HubPlayer player, string reasonBanner )
	{
		if ( !Networking.IsHost || !player.IsValid() || !player.IsInRound )
			return;

		player.IsInRound = false;
		player.IsSpectating = true;
		player.HasBomb = false;
		player.HasCrown = false;
		player.SpeedMultiplier = 1.0f;

		BroadcastUiSfx( HubAudioManager.SfxEliminate );

		if ( !string.IsNullOrEmpty( reasonBanner ) )
			SetBanner( reasonBanner, 2.0f );
	}

	public void SetBanner( string text, float duration )
	{
		BannerText = text;
		BannerTimer = duration;
	}

	private void SwitchArena( MinigameId game )
	{
		ActiveArenaGame = game;
		ArenaSeed = Random.Shared.Int( 1000, 999999 );
		ArenaRevision++;

		// Immediately rebuild on host so spawn points are ready on the same tick
		ArenaBuilder.Instance?.RebuildArena( ActiveArenaGame, ArenaSeed, ArenaRevision );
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

	private int CountPlayedGames()
	{
		var count = 0;
		foreach ( var info in MinigameCatalog.All )
		{
			if ( IsGamePlayed( info.Id ) )
				count++;
		}
		return count;
	}

	public List<MinigameId> GetVoteOptions()
	{
		var list = new List<MinigameId>( 4 );
		if ( VoteOption1 > 0 ) list.Add( (MinigameId)VoteOption1 );
		if ( VoteOption2 > 0 ) list.Add( (MinigameId)VoteOption2 );
		if ( VoteOption3 > 0 ) list.Add( (MinigameId)VoteOption3 );
		if ( VoteOption4 > 0 ) list.Add( (MinigameId)VoteOption4 );
		return list;
	}

	public int GetVotesForGame( MinigameId id )
	{
		return GetAllPlayers().Count( p => p.VotedGame == id );
	}

	public List<HubPlayer> GetAllPlayers()
	{
		return Scene.GetAllComponents<HubPlayer>()
			.Where( p => p.IsValid() )
			.OrderByDescending( p => p.GlobalPoints )
			.ThenByDescending( p => p.GameWins )
			.ThenBy( p => p.PlayerName )
			.ToList();
	}

	public List<HubPlayer> GetAliveRoundPlayers()
	{
		return Scene.GetAllComponents<HubPlayer>()
			.Where( p => p.IsValid() && p.IsInRound && !p.IsSpectating )
			.ToList();
	}

	private GameObject BuildPlayerObject( string displayName, bool isBot )
	{
		var color = Palette[_nextColorIndex % Palette.Length];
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
		player.IsBot = isBot;
		player.PlayerColor = color;
		player.WantsToPlay = true;

		if ( isBot )
			root.AddComponent<HubBotBrain>();

		// Citizen body
		var bodyGo = new GameObject( true, "Body" );
		bodyGo.SetParent( root, false );
		var skinned = bodyGo.AddComponent<SkinnedModelRenderer>();
		skinned.Model = Model.Load( "models/citizen/citizen.vmdl" );
		skinned.Tint = color;
		var anim = bodyGo.AddComponent<CitizenAnimationHelper>();
		anim.Target = skinned;

		// Overhead Bomb visual (Bomb Tag)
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

		// Overhead Crown visual (Crown Chase)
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

		// 3D Overhead Nameplate
		var uiGo = new GameObject( true, "OverheadUI" );
		uiGo.SetParent( root, false );
		uiGo.LocalPosition = new Vector3( 0, 0, 84 );
		var wp = uiGo.AddComponent<WorldPanel>();
		wp.Billboard = TextRenderer.BillboardMode.Always;
		wp.PanelSize = new Vector2( 380f, 110f );
		wp.RenderScale = 0.22f;
		wp.Lighting = false;
		uiGo.AddComponent<PlayerOverheadPanel>();

		return root;
	}

	// =========================================================================
	// NETWORK RPCs (Client -> Host & Host -> Broadcast)
	// =========================================================================

	[Rpc.Host]
	public void RequestVote( Guid playerId, int gameId )
	{
		if ( !Networking.IsHost || Phase != HubPhase.GameVoting )
			return;

		var target = (MinigameId)gameId;
		if ( !GetVoteOptions().Contains( target ) )
			return;

		var player = GetAllPlayers().FirstOrDefault( p => p.GameObject.Id == playerId );
		if ( !player.IsValid() )
			return;

		player.VotedGame = target;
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

		// If toggling to Spectate mid-round, immediately move to spectator mode
		if ( !wantsToPlay && player.IsInRound )
		{
			player.IsInRound = false;
			player.IsSpectating = true;
			player.HasBomb = false;
			player.HasCrown = false;
		}
		else if ( wantsToPlay && (Phase == HubPhase.LobbyWaiting || Phase == HubPhase.GameVoting) )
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
		if ( !Networking.IsHost || Phase != HubPhase.RoundPlaying || _currentMode is null )
			return;

		var active = GetAliveRoundPlayers();
		var actor = active.FirstOrDefault( p => p.GameObject.Id == actorId );
		if ( !actor.IsValid() )
			return;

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
		var botGo = BuildPlayerObject( name, isBot: true );
		botGo.WorldTransform = spawn;
		botGo.NetworkSpawn();

		var bot = botGo.Components.Get<HubPlayer>();
		if ( bot.IsValid() )
		{
			var inLobby = Phase == HubPhase.LobbyWaiting || Phase == HubPhase.GameVoting || Phase == HubPhase.TournamentOver;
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
		{
			ConcludeCurrentGameBlock( all );
		}
		else if ( all.Count( p => p.WantsToPlay ) >= MinPlayersToStart )
		{
			BeginGameVoting( all );
		}
	}

	[Rpc.Host]
	public void RequestForceGame( int gameId )
	{
		if ( !Networking.IsHost || !Rpc.Caller.IsHost )
			return;

		var target = (MinigameId)gameId;
		if ( !_modes.ContainsKey( target ) )
			return;

		StartMinigameBlock( target, GetAllPlayers() );
	}

	// ---- Broadcast Sync RPCs for Arena Visuals & FX ----

	[Rpc.Broadcast]
	public void BroadcastTileState( int tileIndex, bool active, bool crumbling )
	{
		ArenaBuilder.Instance?.ApplyTileState( tileIndex, active, crumbling );
	}

	[Rpc.Broadcast]
	public void BroadcastCoinSlot( int slotIndex, bool available )
	{
		ArenaBuilder.Instance?.SetCoinSlotAvailable( slotIndex, available );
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

	[ConCmd( "hub_play", Help = "Startet direkt eines der 10 Minigames (1-10, Host)." )]
	public static void ConCmdPlay( int gameId ) => Instance?.RequestForceGame( gameId );
}
