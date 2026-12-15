namespace SidetronGameHub;

/// <summary>
/// Client-side music and sound-effect manager for Sidetron Game Hub.
/// Crossfades between Lobby Groove and Minigame Action loops, plays Victory Fanfares,
/// handles escalating Bomb Tag ticks, countdown beeps, and supports Music Mute (M).
/// </summary>
[Title( "Hub Audio Manager" )]
[Category( "Sidetron Game Hub" )]
[Icon( "music_note" )]
public sealed class HubAudioManager : Component
{
	public static HubAudioManager Instance { get; private set; }

	public const string MusicLobby = "sounds/music/hub_lobby_loop.sound";
	public const string MusicAction = "sounds/music/minigame_action_loop.sound";
	public const string MusicVictory = "sounds/music/victory_fanfare.sound";

	public const string SfxCountdownTick = "sounds/sfx/countdown_tick.sound";
	public const string SfxCountdownGo = "sounds/sfx/countdown_go.sound";
	public const string SfxBombTick = "sounds/sfx/bomb_tick.sound";
	public const string SfxBombPass = "sounds/sfx/bomb_pass.sound";
	public const string SfxExplosion = "sounds/sfx/explosion.sound";
	public const string SfxJump = "sounds/sfx/jump.sound";
	public const string SfxDash = "sounds/sfx/dash.sound";
	public const string SfxJumpPad = "sounds/sfx/jumppad.sound";
	public const string SfxShove = "sounds/sfx/shove.sound";
	public const string SfxCoin = "sounds/sfx/coin_pickup.sound";
	public const string SfxDiamond = "sounds/sfx/diamond_pickup.sound";
	public const string SfxEliminate = "sounds/sfx/eliminate.sound";
	public const string SfxVoteClick = "sounds/sfx/vote_click.sound";
	public const string SfxGreenLight = "sounds/sfx/green_light.sound";
	public const string SfxRedLight = "sounds/sfx/red_light.sound";
	public const string SfxSniperShot = "sounds/sfx/sniper_shot.sound";
	public const string SfxLaserShot = "sounds/sfx/laser_shot.sound";
	public const string SfxPaintSplat = "sounds/sfx/paint_splat.sound";
	public const string SfxHammerBonk = "sounds/sfx/hammer_bonk.sound";
	public const string SfxUnlockItem = "sounds/sfx/unlock_item.sound";
	public const string SfxHitmarker = "sounds/sfx/hitmarker.sound";
	public const string SfxKillConfirm = "sounds/sfx/kill_confirm.sound";
	public const string SfxDamageHit = "sounds/sfx/damage_hit.sound";

	[Property, Range( 0f, 1f )] public float MusicVolume { get; set; } = 0.42f;
	[Property, Range( 0f, 1f )] public float SfxVolume { get; set; } = 0.90f;

	public bool IsMusicMuted { get; private set; }

	private SoundHandle _musicHandle;
	private string _activeMusicTrack = string.Empty;
	private HubPhase _lastPhase = HubPhase.Waiting;
	private int _lastCountdownSec = -1;
	private int _lastTrafficState = -1;
	private TimeUntil _nextBombTick;

	protected override void OnAwake()
	{
		Instance = this;
	}

	protected override void OnEnabled()
	{
		Instance = this;
	}

	protected override void OnDestroy()
	{
		StopMusicImmediate();
		if ( Instance == this )
			Instance = null;
	}

	protected override void OnUpdate()
	{
		if ( Scene.IsEditor )
			return;

		if ( Input.Pressed( "MuteMusic" ) )
		{
			ToggleMusicMute();
		}

		var gm = GameHubManager.Instance;
		if ( !gm.IsValid() )
			return;

		UpdatePhaseTransitionAudio( gm );
		UpdateBackgroundMusic( gm );
		UpdateCountdownAudio( gm );
		UpdateMinigameDynamicAudio( gm );
	}

	public void ToggleMusicMute()
	{
		IsMusicMuted = !IsMusicMuted;
		PlayUi( SfxVoteClick, IsMusicMuted ? 0.85f : 1.15f );

		if ( IsMusicMuted )
		{
			StopMusicImmediate();
		}
		else
		{
			_activeMusicTrack = string.Empty; // Force immediate restart on next update
		}
	}

	private void UpdatePhaseTransitionAudio( GameHubManager gm )
	{
		if ( gm.Phase == _lastPhase )
			return;

		var prev = _lastPhase;
		_lastPhase = gm.Phase;
		_lastCountdownSec = -1;
		_lastTrafficState = -1;

		if ( gm.Phase == HubPhase.Playing && prev == HubPhase.Intro )
		{
			PlayUi( SfxCountdownGo );
		}
		else if ( gm.Phase == HubPhase.RoundEnd || gm.Phase == HubPhase.GameOver || gm.Phase == HubPhase.TournamentOver )
		{
			PlayUi( MusicVictory );
		}
		else if ( gm.Phase == HubPhase.Voting )
		{
			PlayUi( SfxVoteClick, 1.2f );
		}
	}

	private void UpdateBackgroundMusic( GameHubManager gm )
	{
		if ( IsMusicMuted )
			return;

		string desiredTrack = gm.Phase switch
		{
			HubPhase.Waiting or HubPhase.Voting => MusicLobby,
			HubPhase.Intro or HubPhase.Playing => MusicAction,
			_ => string.Empty
		};

		if ( string.IsNullOrEmpty( desiredTrack ) )
		{
			if ( _musicHandle.IsValid() && _musicHandle.IsPlaying )
				_musicHandle.Stop( 0.5f );
			_activeMusicTrack = string.Empty;
			return;
		}

		var needsStart = _activeMusicTrack != desiredTrack || !_musicHandle.IsValid() || !_musicHandle.IsPlaying;
		if ( needsStart )
		{
			if ( _musicHandle.IsValid() && _musicHandle.IsPlaying )
				_musicHandle.Stop( 0.45f );

			_activeMusicTrack = desiredTrack;
			_musicHandle = Sound.Play( desiredTrack, 0.35f );
			if ( _musicHandle.IsValid() )
			{
				_musicHandle.ListenLocal = true;
				_musicHandle.Volume = MusicVolume;
			}
		}
		else if ( _musicHandle.IsValid() )
		{
			var targetVol = gm.Phase == HubPhase.Intro ? MusicVolume * 0.65f : MusicVolume;
			_musicHandle.Volume = MathX.Lerp( _musicHandle.Volume, targetVol, Time.Delta * 4f );
		}
	}

	private void UpdateCountdownAudio( GameHubManager gm )
	{
		if ( gm.Phase != HubPhase.Intro )
			return;

		var sec = (int)MathF.Ceiling( MathF.Max( 0f, gm.PhaseTimer.Relative ) );
		if ( sec > 0 && sec != _lastCountdownSec )
		{
			_lastCountdownSec = sec;
			var pitch = sec == 1 ? 1.22f : (sec == 2 ? 1.1f : 1.0f);
			PlayUi( SfxCountdownTick, pitch );
		}
	}

	private void UpdateMinigameDynamicAudio( GameHubManager gm )
	{
		if ( gm.Phase != HubPhase.Playing )
			return;

		// Escalating Bomb Tag urgency ticking
		if ( gm.ActiveArenaGame == MinigameId.BombTag && gm.ObjectiveHolderId != Guid.Empty )
		{
			var rem = MathF.Max( 0f, gm.BombTimer.Relative );
			if ( _nextBombTick <= 0f && rem > 0.05f )
			{
				var interval = rem <= 2.5f ? 0.16f : (rem <= 5.5f ? 0.32f : (rem <= 10f ? 0.55f : 0.85f));
				var pitch = rem <= 2.5f ? 1.55f : (rem <= 5.5f ? 1.30f : 1.0f);
				_nextBombTick = interval;
				PlayUi( SfxBombTick, pitch );
			}
		}

		// Red Light, Green Light horn & chime audio cues
		if ( gm.ActiveArenaGame == MinigameId.RedLightGreenLight )
		{
			if ( gm.TrafficLightState != _lastTrafficState )
			{
				_lastTrafficState = gm.TrafficLightState;
				if ( gm.TrafficLightState == 0 )
					PlayUi( SfxGreenLight );
				else if ( gm.TrafficLightState == 1 )
					PlayUi( SfxCountdownTick, 1.35f );
				else if ( gm.TrafficLightState == 2 )
					PlayUi( SfxRedLight );
			}
		}
	}

	private void StopMusicImmediate()
	{
		if ( _musicHandle.IsValid() )
			_musicHandle.Stop( 0.15f );
		_musicHandle = null;
		_activeMusicTrack = string.Empty;
	}

	public static void PlayUi( string soundPath, float pitch = 1.0f, float volumeScale = 1.0f )
	{
		if ( string.IsNullOrEmpty( soundPath ) )
			return;

		var h = Sound.Play( soundPath );
		if ( h.IsValid() )
		{
			h.ListenLocal = true;
			h.Pitch = pitch;
			h.Volume *= (Instance?.SfxVolume ?? 0.9f) * volumeScale;
		}
	}

	public static void PlayWorld( string soundPath, Vector3 position, float pitch = 1.0f, float volumeScale = 1.0f )
	{
		if ( string.IsNullOrEmpty( soundPath ) )
			return;

		var h = Sound.Play( soundPath, position );
		if ( h.IsValid() )
		{
			h.Pitch = pitch;
			h.Volume *= (Instance?.SfxVolume ?? 0.9f) * volumeScale;
		}
	}
}
