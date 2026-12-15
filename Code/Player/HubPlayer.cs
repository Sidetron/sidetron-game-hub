using Sandbox.Citizen;

namespace SidetronGameHub;

/// <summary>
/// Unified player component for all 10 Sidetron Game Hub minigames and the Lobby Plaza.
/// Handles movement, dashing, primary action (tag/shove/steal), spectator mode,
/// Join-Next-Round preference, Citizen animations, and overhead Bomb/Crown visuals.
/// </summary>
[Title( "Hub Player" )]
[Category( "Sidetron Game Hub" )]
[Icon( "directions_run" )]
public sealed class HubPlayer : Component
{
	public static HubPlayer Local { get; private set; }

	[Property] public float BaseMoveSpeed { get; set; } = 325f;
	[Property] public float JumpStrength { get; set; } = 365f;
	[Property] public float DashSpeed { get; set; } = 710f;
	[Property] public float DashDuration { get; set; } = 0.22f;
	[Property] public float DashCooldown { get; set; } = 3.2f;
	[Property] public float ActionCooldown { get; set; } = 1.15f;
	[Property] public float Gravity { get; set; } = 800f;
	[Property] public float CameraDistance { get; set; } = 220f;
	[Property] public float CameraHeight { get; set; } = 74f;

	// ---- Host-authoritative synced hub & global score state ----
	[Sync( SyncFlags.FromHost )] public string PlayerName { get; set; } = "Player";
	[Sync( SyncFlags.FromHost )] public bool IsBot { get; set; }
	[Sync( SyncFlags.FromHost )] public Color PlayerColor { get; set; } = Color.Cyan;

	/// <summary>
	/// True = Join next round automatically; False = Stay in Spectator mode.
	/// </summary>
	[Sync( SyncFlags.FromHost )] public bool WantsToPlay { get; set; } = true;

	/// <summary>
	/// True while alive and actively competing in the current round.
	/// </summary>
	[Sync( SyncFlags.FromHost )] public bool IsInRound { get; set; } = true;

	/// <summary>
	/// True when spectating (either opted out in lobby, joined mid-round, or eliminated).
	/// </summary>
	[Sync( SyncFlags.FromHost )] public bool IsSpectating { get; set; }

	[Sync( SyncFlags.FromHost )] public int GlobalPoints { get; set; }
	[Sync( SyncFlags.FromHost )] public int CurrentGamePoints { get; set; }
	[Sync( SyncFlags.FromHost )] public int RoundPoints { get; set; }
	[Sync( SyncFlags.FromHost )] public int RoundWins { get; set; }
	[Sync( SyncFlags.FromHost )] public int GameWins { get; set; }
	[Sync( SyncFlags.FromHost )] public int TournamentWins { get; set; }

	[Sync( SyncFlags.FromHost )] public MinigameId VotedGame { get; set; } = MinigameId.None;

	// Minigame-specific status flags
	[Sync( SyncFlags.FromHost )] public bool HasBomb { get; set; }
	[Sync( SyncFlags.FromHost )] public bool HasCrown { get; set; }
	[Sync( SyncFlags.FromHost )] public bool HasFinishedRace { get; set; }
	[Sync( SyncFlags.FromHost )] public float SpeedMultiplier { get; set; } = 1.0f;

	// ---- Owner-replicated movement & look state ----
	[Sync( SyncFlags.Interpolate )] public Angles EyeAngles { get; set; }
	[Sync] public Vector3 SyncVelocity { get; set; }
	[Sync] public bool SyncIsGrounded { get; set; } = true;

	// Local-only timers & camera state
	public TimeUntil DashCooldownRemaining { get; private set; }
	public TimeUntil ActionCooldownRemaining { get; private set; }
	public bool IsDashing => _dashTimeRemaining > 0f;
	public bool IsFirstPerson { get; private set; }

	// Bot steering inputs (host only)
	internal Vector3 BotWishDirection { get; set; }
	internal bool BotWantsJump { get; set; }
	internal bool BotWantsDash { get; set; }
	internal bool BotWantsAction { get; set; }

	private CharacterController _controller;
	private SkinnedModelRenderer _bodyRenderer;
	private CitizenAnimationHelper _animHelper;
	private GameObject _bombVisual;
	private ModelRenderer _bombSphereRenderer;
	private PointLight _bombLight;
	private GameObject _crownVisual;

	private TimeUntil _dashTimeRemaining;
	private Vector3 _dashDirection;
	private float _spectatorYaw;
	private bool _lastSpectating;
	private TimeSince _nextDashPuff;
	private TimeSince _nextAmbientSpark;

	protected override void OnStart()
	{
		_controller = Components.Get<CharacterController>();
		CacheVisualChildren();

		if ( !IsProxy && !IsBot )
			Local = this;

		_lastSpectating = !IsSpectating;
		ApplySpectateState();
		UpdateStatusVisuals();
	}

	protected override void OnDestroy()
	{
		if ( Local == this )
			Local = null;
	}

	private void CacheVisualChildren()
	{
		var bodyGo = GameObject.Children.FirstOrDefault( c => c.Name == "Body" );
		if ( bodyGo.IsValid() )
		{
			_bodyRenderer = bodyGo.Components.Get<SkinnedModelRenderer>();
			_animHelper = bodyGo.Components.Get<CitizenAnimationHelper>();
		}

		_bombVisual = GameObject.Children.FirstOrDefault( c => c.Name == "BombVisual" );
		if ( _bombVisual.IsValid() )
		{
			_bombSphereRenderer = _bombVisual.Components.Get<ModelRenderer>();
			_bombLight = _bombVisual.Components.Get<PointLight>();
		}

		_crownVisual = GameObject.Children.FirstOrDefault( c => c.Name == "CrownVisual" );
	}

	protected override void OnUpdate()
	{
		if ( Scene.IsEditor )
			return;

		if ( !IsProxy && !IsBot && Local != this )
			Local = this;

		if ( _lastSpectating != IsSpectating )
		{
			_lastSpectating = IsSpectating;
			ApplySpectateState();
		}

		if ( !IsProxy && !IsBot )
		{
			HandleLookInput();

			if ( Input.Pressed( "View" ) )
				IsFirstPerson = !IsFirstPerson;

			if ( Input.Pressed( "SpectateToggle" ) )
			{
				GameHubManager.Instance?.RequestSetWantsToPlay( GameObject.Id, !WantsToPlay );
			}

			if ( !IsSpectating && Input.Pressed( "Action" ) )
			{
				TriggerPrimaryAction();
			}

			UpdateCamera();
		}

		UpdateCitizenAnimation();
		UpdateStatusVisuals();
	}

	protected override void OnFixedUpdate()
	{
		if ( Scene.IsEditor || IsProxy )
			return;

		if ( IsSpectating || !_controller.IsValid() )
		{
			SyncVelocity = Vector3.Zero;
			return;
		}

		var gm = GameHubManager.Instance;
		var frozenForCountdown = gm.IsValid() && gm.Phase == HubPhase.RoundCountdown;

		HandleMovement( frozenForCountdown );

		if ( IsBot && BotWantsAction )
		{
			BotWantsAction = false;
			TriggerPrimaryAction();
		}
	}

	private void HandleLookInput()
	{
		var look = Input.AnalogLook;
		var e = EyeAngles;
		e.pitch = (e.pitch + look.pitch).Clamp( -68f, 76f );
		e.yaw += look.yaw;
		e.roll = 0f;
		EyeAngles = e;
	}

	private void HandleMovement( bool frozen )
	{
		if ( frozen )
		{
			_controller.Velocity = Vector3.Zero;
			SyncVelocity = Vector3.Zero;
			SyncIsGrounded = _controller.IsOnGround;
			return;
		}

		Vector3 wishDir;
		bool wantsJump;
		bool wantsDash;

		if ( IsBot )
		{
			wishDir = BotWishDirection.WithZ( 0f );
			if ( wishDir.LengthSquared > 1f )
				wishDir = wishDir.Normal;

			wantsJump = BotWantsJump;
			wantsDash = BotWantsDash;
			BotWantsJump = false;
			BotWantsDash = false;
		}
		else
		{
			var yawRot = new Angles( 0f, EyeAngles.yaw, 0f ).ToRotation();
			wishDir = (yawRot * Input.AnalogMove).WithZ( 0f );
			if ( wishDir.LengthSquared > 1f )
				wishDir = wishDir.Normal;

			wantsJump = Input.Pressed( "Jump" );
			wantsDash = Input.Pressed( "Dash" );
		}

		if ( wantsDash && DashCooldownRemaining <= 0f )
		{
			var forwardFallback = new Angles( 0f, EyeAngles.yaw, 0f ).ToRotation().Forward.WithZ( 0f ).Normal;
			_dashDirection = wishDir.LengthSquared > 0.01f ? wishDir.Normal : forwardFallback;
			_dashTimeRemaining = DashDuration;
			DashCooldownRemaining = DashCooldown;
			BroadcastDashFx();

			if ( !IsBot && Scene.Camera.IsValid() )
			{
				Scene.Camera.AddPunch( -_dashDirection, 3.2f, 12f, 0.18f, 4.0f );
			}
		}

		if ( IsDashing && _nextDashPuff >= 0.045f )
		{
			_nextDashPuff = 0f;
			BroadcastDashTrailPuff();
		}

		var speed = BaseMoveSpeed * SpeedMultiplier.Clamp( 0.5f, 1.8f );
		var wishVelocity = IsDashing ? _dashDirection * DashSpeed : wishDir * speed;

		if ( _controller.IsOnGround )
		{
			_controller.Velocity = _controller.Velocity.WithZ( 0f );
			_controller.Acceleration = IsDashing ? 24f : 12.5f;
			_controller.Accelerate( wishVelocity );
			_controller.ApplyFriction( IsDashing ? 1.4f : 5.8f );

			if ( wantsJump )
			{
				_controller.Punch( Vector3.Up * JumpStrength );
				BroadcastJumpAnimation();
			}
		}
		else
		{
			_controller.Acceleration = IsDashing ? 14f : 4.5f;
			_controller.Accelerate( wishVelocity );
			_controller.Velocity += Vector3.Down * Gravity * Time.Delta;
		}

		_controller.Move();

		var flatVel = _controller.Velocity.WithZ( 0f );
		if ( flatVel.LengthSquared > 350f )
		{
			var targetRot = Rotation.LookAt( flatVel.Normal, Vector3.Up );
			WorldRotation = Rotation.Slerp( WorldRotation, targetRot, Time.Delta * 14f );
		}
		else if ( !IsBot )
		{
			var targetRot = new Angles( 0f, EyeAngles.yaw, 0f ).ToRotation();
			WorldRotation = Rotation.Slerp( WorldRotation, targetRot, Time.Delta * 8f );
		}

		SyncVelocity = _controller.Velocity;
		SyncIsGrounded = _controller.IsOnGround;
	}

	private void TriggerPrimaryAction()
	{
		if ( ActionCooldownRemaining > 0f )
			return;

		var gm = GameHubManager.Instance;
		if ( !gm.IsValid() || gm.Phase != HubPhase.RoundPlaying )
			return;

		ActionCooldownRemaining = ActionCooldown;
		var aimDir = new Angles( 0f, EyeAngles.yaw, 0f ).ToRotation().Forward.WithZ( 0f ).Normal;
		gm.RequestPlayerAction( GameObject.Id, aimDir );

		if ( !IsBot && Scene.Camera.IsValid() )
		{
			Scene.Camera.AddPunch( aimDir, 2.5f, 14f, 0.14f, 2f );
		}
	}

	private void UpdateCamera()
	{
		var cam = Scene.Camera;
		if ( !cam.IsValid() )
			return;

		var gm = GameHubManager.Instance;

		// Spectator Orbit Camera (when watching from Lobby or eliminated mid-round)
		if ( IsSpectating )
		{
			_spectatorYaw += Time.Delta * 14f;
			var focus = new Vector3( 0f, 0f, 90f );
			var orbitDist = 660f;

			if ( gm.IsValid() )
			{
				if ( gm.ObjectiveHolderId != Guid.Empty )
				{
					var holder = Scene.GetAllComponents<HubPlayer>()
						.FirstOrDefault( p => p.IsValid() && p.GameObject.Id == gm.ObjectiveHolderId && !p.IsSpectating );
					if ( holder.IsValid() )
					{
						focus = holder.WorldPosition + Vector3.Up * 65f;
						orbitDist = 520f;
					}
				}
				else if ( gm.ActiveArenaGame == MinigameId.FloorIsLava )
				{
					focus = new Vector3( 0f, 0f, MathF.Max( 120f, gm.LavaHeight + 160f ) );
					orbitDist = 820f;
				}
				else if ( gm.ActiveArenaGame == MinigameId.RedLightGreenLight )
				{
					var leader = Scene.GetAllComponents<HubPlayer>()
						.Where( p => p.IsValid() && p.IsInRound && !p.IsSpectating )
						.OrderByDescending( p => p.WorldPosition.x )
						.FirstOrDefault();
					if ( leader.IsValid() )
					{
						focus = leader.WorldPosition + Vector3.Up * 80f;
						orbitDist = 640f;
					}
				}
			}

			var orbitRot = new Angles( 32f, _spectatorYaw + EyeAngles.yaw * 0.35f, 0f ).ToRotation();
			var desired = focus + orbitRot.Backward * orbitDist;
			cam.WorldPosition = Vector3.Lerp( cam.WorldPosition, desired, Time.Delta * 4.5f );
			cam.WorldRotation = Rotation.LookAt( (focus - cam.WorldPosition).Normal, Vector3.Up );
			return;
		}

		var eyePos = WorldPosition + Vector3.Up * CameraHeight;
		var lookRot = EyeAngles.ToRotation();

		if ( IsFirstPerson )
		{
			cam.WorldPosition = eyePos;
			cam.WorldRotation = lookRot;
		}
		else
		{
			var desiredPos = eyePos + lookRot.Backward * CameraDistance + lookRot.Right * 22f + Vector3.Up * 20f;
			var trace = Scene.Trace.Ray( eyePos, desiredPos )
				.IgnoreGameObjectHierarchy( GameObject )
				.WithoutTags( "player", "spectator", "trigger" )
				.Radius( 8f )
				.Run();

			cam.WorldPosition = trace.Hit ? trace.EndPosition + trace.Normal * 6f : desiredPos;
			cam.WorldRotation = lookRot;
		}
	}

	private void UpdateCitizenAnimation()
	{
		if ( !_bodyRenderer.IsValid() )
			return;

		var hideBody = IsSpectating || (!IsProxy && !IsBot && IsFirstPerson);
		_bodyRenderer.RenderType = hideBody
			? ModelRenderer.ShadowRenderType.ShadowsOnly
			: ModelRenderer.ShadowRenderType.On;

		if ( HasBomb )
		{
			var pulse = 0.5f + 0.5f * MathF.Sin( Time.Now * 14f );
			_bodyRenderer.Tint = Color.Lerp( new Color( 1f, 0.24f, 0.12f, 1f ), new Color( 1f, 0.88f, 0.22f, 1f ), pulse * 0.45f );
		}
		else if ( HasCrown )
		{
			_bodyRenderer.Tint = new Color( 1f, 0.86f, 0.22f, 1f );
		}
		else
		{
			_bodyRenderer.Tint = PlayerColor;
		}

		if ( !_animHelper.IsValid() )
			return;

		_animHelper.WithVelocity( SyncVelocity );
		_animHelper.WithWishVelocity( SyncVelocity );
		_animHelper.IsGrounded = SyncIsGrounded;
		_animHelper.WithLook( EyeAngles.Forward, 1f, 0.6f, 0.35f );
		_animHelper.HoldType = HasBomb || HasCrown
			? CitizenAnimationHelper.HoldTypes.HoldItem
			: CitizenAnimationHelper.HoldTypes.None;
	}

	private void UpdateStatusVisuals()
	{
		if ( _bombVisual.IsValid() )
		{
			var showBomb = !IsSpectating && HasBomb;
			_bombVisual.Enabled = showBomb;
			if ( showBomb )
			{
				var pulse = 0.5f + 0.5f * MathF.Sin( Time.Now * 16f );
				_bombVisual.LocalPosition = new Vector3( 0f, 0f, 96f + MathF.Sin( Time.Now * 6f ) * 6f );
				_bombVisual.LocalRotation = new Angles( 0f, Time.Now * 140f, 0f ).ToRotation();
				_bombVisual.LocalScale = new Vector3( 0.42f + pulse * 0.14f );

				if ( _bombSphereRenderer.IsValid() )
					_bombSphereRenderer.Tint = Color.Lerp( new Color( 0.96f, 0.12f, 0.08f, 1f ), new Color( 1f, 0.92f, 0.25f, 1f ), pulse );

				if ( _bombLight.IsValid() )
				{
					_bombLight.LightColor = Color.Lerp( new Color( 1f, 0.15f, 0.05f, 1f ), new Color( 1f, 0.8f, 0.15f, 1f ), pulse );
					_bombLight.Radius = 240f + pulse * 140f;
				}

				if ( _nextAmbientSpark >= 0.09f )
				{
					_nextAmbientSpark = 0f;
					HubVfx.SpawnFloatingSpark( Scene, _bombVisual.WorldPosition + Vector3.Up * 16f, new Color( 1f, 0.85f, 0.18f, 1f ), 110f );
				}
			}
		}

		if ( _crownVisual.IsValid() )
		{
			var showCrown = !IsSpectating && HasCrown;
			_crownVisual.Enabled = showCrown;
			if ( showCrown )
			{
				_crownVisual.LocalPosition = new Vector3( 0f, 0f, 88f + MathF.Sin( Time.Now * 5f ) * 4f );
				_crownVisual.LocalRotation = new Angles( 0f, Time.Now * 120f, 0f ).ToRotation();

				if ( _nextAmbientSpark >= 0.16f )
				{
					_nextAmbientSpark = 0f;
					HubVfx.SpawnFloatingSpark( Scene, _crownVisual.WorldPosition + Vector3.Up * 8f, new Color( 1f, 0.9f, 0.25f, 1f ), 75f );
				}
			}
		}
	}

	private void ApplySpectateState()
	{
		GameObject.Tags.Set( "player", !IsSpectating );
		GameObject.Tags.Set( "spectator", IsSpectating );

		if ( _controller.IsValid() )
			_controller.Enabled = !IsSpectating;

		if ( _bodyRenderer.IsValid() )
			_bodyRenderer.Enabled = !IsSpectating;
	}

	public void LaunchFromPad( Vector3 impulse )
	{
		if ( IsProxy || IsSpectating || !_controller.IsValid() )
			return;

		_controller.Velocity = _controller.Velocity.WithZ( 0f );
		_controller.Punch( impulse );
		BroadcastJumpAnimation();
	}

	[Rpc.Owner]
	public void TeleportTo( Vector3 position, Rotation rotation )
	{
		WorldPosition = position;
		WorldRotation = rotation;

		var angles = rotation.Angles();
		EyeAngles = new Angles( 12f, angles.yaw, 0f );

		if ( _controller.IsValid() )
			_controller.Velocity = Vector3.Zero;

		_dashTimeRemaining = 0f;
		DashCooldownRemaining = 0f;
		ActionCooldownRemaining = 0f;
	}

	[Rpc.Owner]
	public void ApplyKnockback( Vector3 impulse )
	{
		if ( IsSpectating || !_controller.IsValid() )
			return;

		_controller.Punch( impulse );

		if ( !IsBot && Scene.Camera.IsValid() )
			Scene.Camera.AddShake( 6.5f, 22f, 0.24f );
	}

	[Rpc.Broadcast( NetFlags.Unreliable | NetFlags.OwnerOnly )]
	private void BroadcastJumpAnimation()
	{
		if ( _animHelper.IsValid() )
			_animHelper.TriggerJump();

		HubAudioManager.PlayWorld( HubAudioManager.SfxJump, WorldPosition );
	}

	[Rpc.Broadcast( NetFlags.Unreliable | NetFlags.OwnerOnly )]
	private void BroadcastDashFx()
	{
		HubAudioManager.PlayWorld( HubAudioManager.SfxDash, WorldPosition );
		HubVfx.SpawnEnergyRing( Scene, WorldPosition + Vector3.Up * 32f, new Color( 0.22f, 0.88f, 1f, 0.85f ), 2.6f, 0.28f );
	}

	[Rpc.Broadcast( NetFlags.Unreliable | NetFlags.OwnerOnly )]
	private void BroadcastDashTrailPuff()
	{
		HubVfx.SpawnDashPuff( Scene, WorldPosition + Vector3.Up * 34f, HasBomb ? new Color( 1f, 0.42f, 0.14f, 0.85f ) : new Color( 0.22f, 0.88f, 1f, 0.82f ) );
	}
}
