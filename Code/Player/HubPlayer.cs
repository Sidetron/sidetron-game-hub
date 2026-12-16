using Sandbox.Citizen;

namespace SidetronGameHub;

/// <summary>
/// Unified multiplayer player component for Sidetron Game Hub v2:
/// movement, dash, modular weapons, health/ammo, 3D cosmetic hats & trails,
/// blackout flashlight, wardrobe toggle, spectator orbit camera, and Citizen animations.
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
	[Property] public float DashCooldown { get; set; } = 3.0f;
	[Property] public float Gravity { get; set; } = 800f;
	[Property] public float CameraDistance { get; set; } = 225f;
	[Property] public float CameraHeight { get; set; } = 74f;

	// ---- Host-authoritative synced hub, score & cosmetic state ----
	[Sync( SyncFlags.FromHost )] public string PlayerName { get; set; } = "Player";
	[Sync( SyncFlags.FromHost )] public string ProfileKey { get; set; } = "local";
	[Sync( SyncFlags.FromHost )] public bool IsBot { get; set; }
	[Sync( SyncFlags.FromHost )] public Color PlayerColor { get; set; } = Color.Cyan;

	[Sync( SyncFlags.FromHost )] public bool WantsToPlay { get; set; } = true;
	[Sync( SyncFlags.FromHost )] public bool IsInRound { get; set; } = true;
	[Sync( SyncFlags.FromHost )] public bool IsSpectating { get; set; }

	[Sync( SyncFlags.FromHost )] public int GlobalPoints { get; set; }
	[Sync( SyncFlags.FromHost )] public int LifetimePoints { get; set; }
	[Sync( SyncFlags.FromHost )] public int CurrentGamePoints { get; set; }
	[Sync( SyncFlags.FromHost )] public int RoundPoints { get; set; }
	[Sync( SyncFlags.FromHost )] public int RoundWins { get; set; }
	[Sync( SyncFlags.FromHost )] public int GameWins { get; set; }
	[Sync( SyncFlags.FromHost )] public int TournamentWins { get; set; }

	// Avatar Cosmetics (synced so everyone sees unlocked skins, 3D hats & trails!)
	[Sync( SyncFlags.FromHost )] public string EquippedSkinId { get; set; } = "skin_sky";
	[Sync( SyncFlags.FromHost )] public string EquippedHatId { get; set; } = "hat_none";
	[Sync( SyncFlags.FromHost )] public string EquippedTrailId { get; set; } = "trail_none";

	// Voting slot (0..3, -1 = not voted)
	[Sync( SyncFlags.FromHost )] public int VotedSlot { get; set; } = -1;

	// Minigame & PvP Weapon state
	[Sync( SyncFlags.FromHost )] public WeaponId EquippedWeapon { get; set; } = WeaponId.None;
	[Sync( SyncFlags.FromHost )] public int Health { get; set; } = 100;
	[Sync( SyncFlags.FromHost )] public int Ammo { get; set; } = 1;
	[Sync( SyncFlags.FromHost )] public int GunGameTier { get; set; }
	[Sync( SyncFlags.FromHost )] public int Eliminations { get; set; }
	[Sync( SyncFlags.FromHost )] public bool HasBomb { get; set; }
	[Sync( SyncFlags.FromHost )] public bool HasCrown { get; set; }
	[Sync( SyncFlags.FromHost )] public bool HasFinishedRace { get; set; }
	[Sync( SyncFlags.FromHost )] public float SpeedMultiplier { get; set; } = 1.0f;
	[Sync( SyncFlags.FromHost )] public float GravityMultiplier { get; set; } = 1.0f;
	[Sync( SyncFlags.FromHost )] public TimeUntil SpawnProtectionUntil { get; set; }
	public bool IsSpawnProtected => SpawnProtectionUntil > 0f;

	// ---- Owner-replicated movement & look state ----
	[Sync( SyncFlags.Interpolate )] public Angles EyeAngles { get; set; }
	[Sync] public Vector3 SyncVelocity { get; set; }
	[Sync] public bool SyncIsGrounded { get; set; } = true;

	// Local-only UI, cooldown, aiming & hit-feedback state
	public TimeUntil DashCooldownRemaining { get; private set; }
	public TimeUntil ActionCooldownRemaining { get; private set; }
	public float CurrentActionMaxCooldown => WeaponCatalog.Get( EquippedWeapon ).Cooldown;
	public bool IsDashing => _dashTimeRemaining > 0f;
	public bool IsFirstPerson { get; private set; }
	public bool IsWardrobeOpen { get; private set; }
	public bool IsBuildMenuOpen { get; set; }
	[Sync] public bool IsFlyMode { get; set; }
	[Sync] public bool IsBuildGunActive { get; set; }
	public string SelectedBuildPreset { get; set; } = "block:180:180:40";
	public string SelectedBuildColor { get; set; } = "#38bdf8";
	public string SelectedHoloText { get; set; } = "SIDETRON|Info";
	public float BuildPreviewYaw { get; set; }
	private GameObject _buildGhost;
	private ModelRenderer _buildGhostRenderer;

	public bool IsAiming { get; private set; }
	public bool IsSniperScoped => IsAiming && !IsSpectating && EquippedWeapon == WeaponId.SniperRifle;
	public bool IsCrosshairOnEnemy { get; private set; }
	public float CrosshairSpread { get; private set; }

	public TimeUntil HitmarkerUntil { get; private set; }
	public int LastHitmarkerType { get; private set; } // 0=Hit, 1=Kill, 2=Shield, 3=Target
	public int LastHitDamage { get; private set; }
	public string LastHitLabel { get; private set; } = string.Empty;
	public TimeUntil KillBannerUntil { get; private set; }
	public string LastKillFeedText { get; private set; } = string.Empty;
	public TimeUntil DamageFlashUntil { get; private set; }
	public int LastDamageTaken { get; private set; }

	// Bot steering inputs (host only)
	internal Vector3 BotWishDirection { get; set; }
	internal bool BotWantsJump { get; set; }
	internal bool BotWantsDash { get; set; }
	internal bool BotWantsAction { get; set; }
	internal Vector3 BotAimDirection { get; set; }

	private CharacterController _controller;
	private SkinnedModelRenderer _bodyRenderer;
	private CitizenAnimationHelper _animHelper;
	private GameObject _bombVisual;
	private ModelRenderer _bombSphereRenderer;
	private PointLight _bombLight;
	private GameObject _crownVisual;

	// Local procedural cosmetic, shield & equipment attachments (rebuilt on all clients from synced IDs)
	private GameObject _hatRoot;
	private string _builtHatId = string.Empty;
	private GameObject _weaponRoot;
	private WeaponVisualBuilder.BuiltWeaponRig _weaponRig;
	private WeaponId _builtWeaponId = (WeaponId)(-1);
	private string _builtWeaponSkinId = string.Empty;
	private float _weaponKick;
	private TimeUntil _muzzleFlashUntil;
	private GameObject _shieldRoot;
	private ModelRenderer _shieldRenderer;
	private PointLight _shieldLight;
	private GameObject _flashlightGo;
	private SpotLight _flashlight;

	private TimeUntil _dashTimeRemaining;
	private Vector3 _dashDirection;
	private float _spectatorYaw;
	private bool _lastSpectating;
	private TimeSince _nextDashPuff;
	private TimeSince _nextAmbientSpark;
	private TimeSince _nextCosmeticTrail;
	private Material _defaultMat;

	protected override void OnStart()
	{
		_defaultMat = Material.Load( "materials/default.vmat" );
		_controller = Components.Get<CharacterController>();
		CacheVisualChildren();
		EnsureLocalFlashlight();
		EnsureLocalShieldVisual();

		if ( !IsProxy && !IsBot )
			Local = this;

		_lastSpectating = !IsSpectating;
		ApplySpectateState();
		RebuildHatVisual();
		RebuildWeaponVisual();
		UpdateStatusVisuals();
	}

	protected override void OnDestroy()
	{
		if ( Local == this )
			Local = null;
	}

	public void SetWardrobeOpen( bool open )
	{
		if ( IsWardrobeOpen == open ) return;
		IsWardrobeOpen = open;
		HubAudioManager.PlayUi( HubAudioManager.SfxVoteClick, open ? 1.15f : 0.88f );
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

	private void EnsureLocalFlashlight()
	{
		_flashlightGo = new GameObject( false, "ChaosFlashlight" );
		_flashlightGo.SetParent( GameObject, false );
		_flashlightGo.NetworkMode = NetworkMode.Never;
		_flashlightGo.LocalPosition = new Vector3( 0, 0, 62 );

		_flashlight = _flashlightGo.AddComponent<SpotLight>();
		_flashlight.LightColor = new Color( 1f, 0.96f, 0.86f, 1f );
		_flashlight.Radius = 1100f;
		_flashlight.ConeInner = 18f;
		_flashlight.ConeOuter = 38f;
		_flashlight.Attenuation = 0.8f;
		_flashlight.Shadows = true;
	}

	private void EnsureLocalShieldVisual()
	{
		_shieldRoot = new GameObject( false, "SpawnShieldVisual" );
		_shieldRoot.SetParent( GameObject, false );
		_shieldRoot.NetworkMode = NetworkMode.Never;
		_shieldRoot.LocalPosition = new Vector3( 0f, 0f, 38f );
		_shieldRoot.LocalScale = new Vector3( 1.28f, 1.28f, 1.56f );

		_shieldRenderer = _shieldRoot.AddComponent<ModelRenderer>();
		_shieldRenderer.Model = Model.Sphere;
		_shieldRenderer.MaterialOverride = _defaultMat;
		_shieldRenderer.Tint = new Color( 0.16f, 0.88f, 1f, 0.24f );
		_shieldRenderer.RenderType = ModelRenderer.ShadowRenderType.Off;

		_shieldLight = _shieldRoot.AddComponent<PointLight>();
		_shieldLight.LightColor = new Color( 0.18f, 0.90f, 1f, 1f );
		_shieldLight.Radius = 220f;
		_shieldLight.Shadows = false;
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

		if ( _builtHatId != EquippedHatId )
			RebuildHatVisual();

		var effectiveWeapon = IsBuildGunActive ? WeaponId.BuildTool : EquippedWeapon;
		if ( _builtWeaponId != effectiveWeapon || (effectiveWeapon == WeaponId.PaintBlaster && _builtWeaponSkinId != EquippedSkinId) )
			RebuildWeaponVisual();

		if ( !IsProxy && !IsBot )
		{
			if ( Input.Pressed( "Wardrobe" ) )
				SetWardrobeOpen( !IsWardrobeOpen );

			// Close wardrobe automatically when a round starts playing
			var gm = GameHubManager.Instance;
			if ( IsWardrobeOpen && gm.IsValid() && gm.Phase == HubPhase.Playing )
				IsWardrobeOpen = false;

			var canAim = !IsSpectating && !IsWardrobeOpen && !Input.Down( "Score" )
				&& ((EquippedWeapon != WeaponId.None && !WeaponCatalog.Get( EquippedWeapon ).IsMelee)
					|| (gm.IsValid() && gm.ActiveMap == MapId.HubPlaza && (gm.Phase == HubPhase.Waiting || gm.Phase == HubPhase.Voting)));
			IsAiming = canAim && Input.Down( "Aim" );

			if ( CrosshairSpread > 0f )
				CrosshairSpread = MathF.Max( 0f, CrosshairSpread - Time.Delta * 4.5f );

			if ( Input.Pressed( "FlyToggle" ) && AdminCommandSystem.IsAdmin( Connection.Local ) )
			{
				IsFlyMode = !IsFlyMode;
				HubAudioManager.PlayUi( HubAudioManager.SfxVoteClick );
			}

			if ( Input.Pressed( "BuildMenu" ) && AdminCommandSystem.IsAdmin( Connection.Local ) )
			{
				IsBuildMenuOpen = !IsBuildMenuOpen;
				if ( IsBuildMenuOpen )
					IsWardrobeOpen = false;
				HubAudioManager.PlayUi( HubAudioManager.SfxVoteClick );
			}

			if ( !IsWardrobeOpen && !IsBuildMenuOpen )
			{
				HandleLookInput();

				if ( Input.Pressed( "View" ) )
					IsFirstPerson = !IsFirstPerson;

				if ( Input.Pressed( "SpectateToggle" ) )
					gm?.RequestSetWantsToPlay( GameObject.Id, !WantsToPlay );

				if ( IsBuildGunActive && AdminCommandSystem.IsAdmin( Connection.Local ) )
				{
					if ( Input.Pressed( "BuildRotate" ) )
						BuildPreviewYaw = (BuildPreviewYaw + 15f) % 360f;

					var ghostPos = ComputeBuildPreviewPosition();
					if ( Input.Pressed( "Action" ) )
					{
						gm?.PlaceBuildItemRpc( SelectedBuildPreset, ghostPos, BuildPreviewYaw, SelectedBuildColor, SelectedHoloText );
						BroadcastWeaponFireVisual();
						gm?.BroadcastWeaponBeam( WorldPosition + Vector3.Up * 54f, ghostPos, Color.Cyan, 0.12f );
						HubAudioManager.PlayUi( HubAudioManager.SfxVoteClick );
					}
					else if ( Input.Pressed( "Aim" ) )
					{
						gm?.SubmitAdminCommand( "/map undo" );
						HubAudioManager.PlayUi( HubAudioManager.SfxVoteClick );
					}
				}
				else if ( !IsSpectating && Input.Pressed( "Action" ) )
				{
					TriggerPrimaryAction();
				}
			}

			UpdateBuildGhostVisual();
			UpdateCamera();
			UpdateCrosshairTargetCheck();
		}

		UpdateCitizenAnimation();
		UpdateStatusVisuals();
		UpdateCosmeticTrail();
		UpdateFlashlight();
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
		var frozen = (gm.IsValid() && gm.Phase == HubPhase.Intro) || (!IsBot && (IsWardrobeOpen || IsBuildMenuOpen));

		HandleMovement( frozen );

		if ( IsBot && BotWantsAction )
		{
			BotWantsAction = false;
			TriggerPrimaryAction();
		}
	}

	private void HandleLookInput()
	{
		var look = Input.AnalogLook;
		var sens = IsSniperScoped ? 0.36f : (IsAiming ? 0.58f : 1.0f);
		var e = EyeAngles;
		e.pitch = (e.pitch + look.pitch * sens).Clamp( -68f, 76f );
		e.yaw += look.yaw * sens;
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

		if ( !IsBot && IsFlyMode )
		{
			var flyRot = EyeAngles.ToRotation();
			var move3D = flyRot * Input.AnalogMove;
			if ( Input.Down( "Jump" ) ) move3D += Vector3.Up;
			if ( Input.Down( "FlyDown" ) ) move3D += Vector3.Down;
			if ( move3D.LengthSquared > 1f ) move3D = move3D.Normal;

			var flySpeed = Input.Down( "Dash" ) ? 1150f : 560f;
			var flyVel = move3D * flySpeed;
			WorldPosition += flyVel * Time.Delta;
			_controller.Velocity = Vector3.Zero;
			SyncVelocity = flyVel;
			SyncIsGrounded = false;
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

		var speed = BaseMoveSpeed * SpeedMultiplier.Clamp( 0.5f, 2.0f );
		var wishVelocity = IsDashing ? _dashDirection * DashSpeed : wishDir * speed;
		var grav = Gravity * GravityMultiplier.Clamp( 0.25f, 1.5f );

		if ( _controller.IsOnGround )
		{
			_controller.Velocity = _controller.Velocity.WithZ( 0f );
			_controller.Acceleration = IsDashing ? 24f : 12.5f;
			_controller.Accelerate( wishVelocity );
			_controller.ApplyFriction( IsDashing ? 1.4f : 5.8f );

			if ( wantsJump )
			{
				var jumpForce = JumpStrength * (GravityMultiplier < 0.7f ? 1.25f : 1.0f);
				_controller.Punch( Vector3.Up * jumpForce );
				BroadcastJumpAnimation();
			}
		}
		else
		{
			_controller.Acceleration = IsDashing ? 14f : 5.0f;
			_controller.Accelerate( wishVelocity );
			_controller.Velocity += Vector3.Down * grav * Time.Delta;
		}

		_controller.Move();

		var flatVel = _controller.Velocity.WithZ( 0f );
		if ( EquippedWeapon != WeaponId.None && !IsBot )
		{
			// Aim-aligned rotation when holding a ranged/melee PvP weapon
			var targetRot = new Angles( 0f, EyeAngles.yaw, 0f ).ToRotation();
			WorldRotation = Rotation.Slerp( WorldRotation, targetRot, Time.Delta * 16f );
		}
		else if ( flatVel.LengthSquared > 350f )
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
		if ( !gm.IsValid() )
			return;

		var spec = WeaponCatalog.Get( EquippedWeapon );
		ActionCooldownRemaining = spec.Cooldown;

		var aimDir = IsBot && BotAimDirection.LengthSquared > 0.01f
			? BotAimDirection.Normal
			: ComputeCrosshairAimDir( spec.Range > 250f ? spec.Range : 2800f );

		// Allow shooting practice targets while waiting in Hub Plaza!
		if ( gm.Phase == HubPhase.Waiting || gm.Phase == HubPhase.Voting )
		{
			if ( gm.ActiveMap == MapId.HubPlaza )
			{
				CrosshairSpread = 0.85f;
				gm.RequestLobbyPracticeShot( GameObject.Id, aimDir );
			}
			return;
		}

		if ( gm.Phase != HubPhase.Playing )
			return;

		CrosshairSpread = 1.0f;
		gm.RequestPlayerAction( GameObject.Id, aimDir );
		if ( EquippedWeapon != WeaponId.None )
			BroadcastWeaponFireVisual();

		if ( !IsBot && Scene.Camera.IsValid() )
		{
			var punch = EquippedWeapon == WeaponId.SniperRifle ? 4.8f : (EquippedWeapon == WeaponId.BumperHammer ? 4.0f : 2.0f);
			Scene.Camera.AddPunch( -aimDir, punch, 15f, 0.16f, 2.5f );
		}
	}

	/// <summary>
	/// Traces straight from the center of the active camera so Third-Person shots converge
	/// onto the exact 3D point under the player's crosshair with zero parallax offset.
	/// </summary>
	private Vector3 ComputeCrosshairAimDir( float maxRange )
	{
		var cam = Scene.Camera;
		if ( IsBot || !cam.IsValid() )
			return EyeAngles.Forward;

		var camPos = cam.WorldPosition;
		var camFwd = cam.WorldRotation.Forward;
		var maxEnd = camPos + camFwd * maxRange;

		var worldTrace = Scene.Trace.Ray( camPos, maxEnd )
			.IgnoreGameObjectHierarchy( GameObject )
			.WithoutTags( "player", "spectator", "trigger" )
			.Run();

		var bestDist = worldTrace.Hit ? worldTrace.Distance : maxRange;
		var aimPoint = worldTrace.Hit ? worldTrace.EndPosition : maxEnd;

		// Also check players along the camera center ray so shots snap cleanly onto enemies!
		var gm = GameHubManager.Instance;
		if ( gm.IsValid() )
		{
			foreach ( var cand in gm.GetAliveRoundPlayers() )
			{
				if ( cand == this || cand.IsSpectating ) continue;
				var center = cand.WorldPosition + Vector3.Up * 40f;
				var toC = center - camPos;
				var proj = Vector3.Dot( toC, camFwd );
				if ( proj < 16f || proj > bestDist ) continue;
				var closest = camPos + camFwd * proj;
				if ( center.Distance( closest ) <= 36f )
				{
					bestDist = proj;
					aimPoint = closest;
				}
			}
		}

		var muzzle = WorldPosition + Vector3.Up * 56f;
		var dir = aimPoint - muzzle;
		return dir.LengthSquared > 1f ? dir.Normal : camFwd;
	}

	private void UpdateCrosshairTargetCheck()
	{
		IsCrosshairOnEnemy = false;
		var cam = Scene.Camera;
		var gm = GameHubManager.Instance;
		if ( IsSpectating || !cam.IsValid() || !gm.IsValid() )
			return;

		var range = EquippedWeapon != WeaponId.None ? WeaponCatalog.Get( EquippedWeapon ).Range : 2800f;
		if ( range < 250f )
			return;

		var camPos = cam.WorldPosition;
		var camFwd = cam.WorldRotation.Forward;
		var worldTrace = Scene.Trace.Ray( camPos, camPos + camFwd * range )
			.IgnoreGameObjectHierarchy( GameObject )
			.WithoutTags( "player", "spectator", "trigger" )
			.Run();
		var maxDist = worldTrace.Hit ? worldTrace.Distance : range;

		if ( gm.Phase == HubPhase.Playing )
		{
			foreach ( var cand in gm.GetAliveRoundPlayers() )
			{
				if ( cand == this || cand.IsSpectating ) continue;
				var center = cand.WorldPosition + Vector3.Up * 40f;
				var proj = Vector3.Dot( center - camPos, camFwd );
				if ( proj < 16f || proj > maxDist ) continue;
				if ( center.Distance( camPos + camFwd * proj ) <= 36f )
				{
					IsCrosshairOnEnemy = true;
					return;
				}
			}
		}

		var arena = ArenaBuilder.Instance;
		if ( arena.IsValid() )
		{
			foreach ( var tp in arena.TargetPlates )
			{
				if ( !tp.IsActive || !tp.Object.IsValid() ) continue;
				var center = tp.Object.WorldPosition;
				var proj = Vector3.Dot( center - camPos, camFwd );
				if ( proj < 16f || proj > maxDist ) continue;
				if ( center.Distance( camPos + camFwd * proj ) <= 52f )
				{
					IsCrosshairOnEnemy = true;
					return;
				}
			}
		}
	}

	private void UpdateCamera()
	{
		var cam = Scene.Camera;
		if ( !cam.IsValid() )
			return;

		var gm = GameHubManager.Instance;

		if ( IsSpectating )
		{
			cam.FieldOfView = MathX.Lerp( cam.FieldOfView, 75f, Time.Delta * 10f );
			_spectatorYaw += Time.Delta * 14f;
			var focus = new Vector3( 0f, 0f, 90f );
			var orbitDist = 680f;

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
			}

			var orbitRot = new Angles( 32f, _spectatorYaw + EyeAngles.yaw * 0.35f, 0f ).ToRotation();
			var desired = focus + orbitRot.Backward * orbitDist;
			cam.WorldPosition = Vector3.Lerp( cam.WorldPosition, desired, Time.Delta * 4.5f );
			cam.WorldRotation = Rotation.LookAt( (focus - cam.WorldPosition).Normal, Vector3.Up );
			return;
		}

		// Smooth ADS / Sniper Scope FOV zoom
		var targetFov = IsSniperScoped ? 26f : (IsAiming ? 50f : 75f);
		cam.FieldOfView = MathX.Lerp( cam.FieldOfView, targetFov, Time.Delta * 14f );

		var eyePos = WorldPosition + Vector3.Up * CameraHeight;
		var lookRot = EyeAngles.ToRotation();

		if ( IsFirstPerson || IsSniperScoped )
		{
			cam.WorldPosition = eyePos;
			cam.WorldRotation = lookRot;
		}
		else
		{
			var dist = IsAiming ? CameraDistance * 0.56f : CameraDistance;
			var rightOff = IsAiming ? 34f : 26f;
			var upOff = IsAiming ? 12f : 20f;

			var desiredPos = eyePos + lookRot.Backward * dist + lookRot.Right * rightOff + Vector3.Up * upOff;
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

		var hideBody = IsSpectating || (!IsProxy && !IsBot && (IsFirstPerson || IsSniperScoped));
		_bodyRenderer.RenderType = hideBody
			? ModelRenderer.ShadowRenderType.ShadowsOnly
			: ModelRenderer.ShadowRenderType.On;

		var skinColor = CosmeticsCatalog.GetSkin( EquippedSkinId ).PrimaryColor;
		if ( HasBomb )
		{
			var pulse = 0.5f + 0.5f * MathF.Sin( Time.Now * 14f );
			_bodyRenderer.Tint = Color.Lerp( new Color( 1f, 0.24f, 0.12f, 1f ), new Color( 1f, 0.88f, 0.22f, 1f ), pulse * 0.45f );
		}
		else if ( HasCrown )
		{
			_bodyRenderer.Tint = new Color( 1f, 0.86f, 0.22f, 1f );
		}
		else if ( IsSpawnProtected )
		{
			var pulse = 0.5f + 0.5f * MathF.Sin( Time.Now * 12f );
			_bodyRenderer.Tint = Color.Lerp( skinColor, new Color( 0.22f, 0.94f, 1f, 1f ), 0.35f + pulse * 0.35f );
		}
		else
		{
			_bodyRenderer.Tint = skinColor;
		}

		if ( !_animHelper.IsValid() )
			return;

		_animHelper.WithVelocity( SyncVelocity );
		_animHelper.WithWishVelocity( SyncVelocity );
		_animHelper.IsGrounded = SyncIsGrounded;
		_animHelper.WithLook( EyeAngles.Forward, 1f, 0.6f, 0.35f );
		_animHelper.HoldType = EquippedWeapon switch
		{
			WeaponId.SniperRifle or WeaponId.LaserRifle or WeaponId.PaintBlaster => CitizenAnimationHelper.HoldTypes.Rifle,
			WeaponId.ChamberPistol => CitizenAnimationHelper.HoldTypes.Pistol,
			WeaponId.BumperHammer => CitizenAnimationHelper.HoldTypes.HoldItem,
			_ => (HasBomb || HasCrown) ? CitizenAnimationHelper.HoldTypes.HoldItem : CitizenAnimationHelper.HoldTypes.None
		};
	}

	private void UpdateStatusVisuals()
	{
		var isLocalFirstPerson = !IsProxy && !IsBot && (IsFirstPerson || IsSniperScoped);

		if ( _shieldRoot.IsValid() )
		{
			var showShield = !IsSpectating && IsSpawnProtected && !isLocalFirstPerson;
			_shieldRoot.Enabled = showShield;
			if ( showShield )
			{
				var pulse = 0.5f + 0.5f * MathF.Sin( Time.Now * 10f );
				var s = 1.24f + pulse * 0.08f;
				_shieldRoot.LocalScale = new Vector3( s, s, s * 1.22f );
				_shieldRoot.LocalRotation = new Angles( 0f, Time.Now * 90f, 0f ).ToRotation();
				if ( _shieldRenderer.IsValid() )
					_shieldRenderer.Tint = new Color( 0.16f, 0.90f, 1f, 0.18f + pulse * 0.14f );
			}
		}

		if ( _hatRoot.IsValid() )
		{
			var showHat = !IsSpectating && !isLocalFirstPerson && !HasBomb && !HasCrown;
			_hatRoot.Enabled = showHat;
			if ( showHat && EquippedHatId == "hat_halo" )
			{
				_hatRoot.LocalPosition = new Vector3( 0, 0, 78f + MathF.Sin( Time.Now * 4f ) * 3f );
				_hatRoot.LocalRotation = new Angles( 0, Time.Now * 80f, 0 ).ToRotation();
			}
		}

		if ( _weaponKick > 0f )
			_weaponKick = MathF.Max( 0f, _weaponKick - Time.Delta * 5.2f );

		if ( _weaponRig?.MuzzleLight is { } flashLight && flashLight.IsValid() )
		{
			flashLight.GameObject.Enabled = !IsSpectating && !IsSniperScoped && _muzzleFlashUntil > 0f;
		}

		if ( _weaponRoot.IsValid() )
		{
			var showWep = !IsSpectating && EquippedWeapon != WeaponId.None && !(!IsProxy && !IsBot && IsSniperScoped);
			_weaponRoot.Enabled = showWep;
			if ( showWep )
			{
				var isHammer = EquippedWeapon == WeaponId.BumperHammer;
				var kickPitch = isHammer
					? MathF.Sin( _weaponKick * MathF.PI ) * 62f
					: -_weaponKick * 12f;
				var kickBack = isHammer ? _weaponKick * 8f : -_weaponKick * 6.5f;

				if ( !IsProxy && !IsBot && IsFirstPerson && Scene.Camera.IsValid() )
				{
					// Crisp First-Person Viewmodel anchored to camera with subtle walk bob, ADS centering & recoil!
					var cam = Scene.Camera;
					var moveRatio = (SyncVelocity.WithZ( 0f ).Length / 320f).Clamp( 0f, 1f );
					var bobScale = IsAiming ? 0.25f : 1.0f;
					var bobX = MathF.Sin( Time.Now * 9f ) * 0.9f * moveRatio * bobScale;
					var bobZ = MathF.Abs( MathF.Cos( Time.Now * 9f ) ) * 0.8f * moveRatio * bobScale;
					var fpForward = (isHammer ? 18f : (IsAiming ? 12f : 15f)) + kickBack;
					var fpRight = isHammer ? 14f : (IsAiming ? 5.5f : 12.5f);
					var fpDown = isHammer ? 15f : (IsAiming ? 8.5f : 11.5f);

					var camRot = cam.WorldRotation;
					_weaponRoot.WorldPosition = cam.WorldPosition
						+ camRot.Forward * fpForward
						+ camRot.Right * (fpRight + bobX)
						- camRot.Up * (fpDown + bobZ);
					_weaponRoot.WorldRotation = camRot * new Angles( kickPitch, 0f, 0f ).ToRotation();
					_weaponRoot.LocalScale = new Vector3( 0.78f );
				}
				else
				{
					_weaponRoot.LocalPosition = new Vector3( 18f + kickBack, -13f, 46f );
					_weaponRoot.LocalRotation = new Angles( EyeAngles.pitch * 0.35f + kickPitch, 0f, 0f ).ToRotation();
					_weaponRoot.LocalScale = Vector3.One;
				}
			}
		}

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

	private void UpdateCosmeticTrail()
	{
		if ( IsSpectating || EquippedTrailId == "trail_none" || string.IsNullOrEmpty( EquippedTrailId ) )
			return;

		if ( SyncVelocity.WithZ( 0f ).Length < 140f || _nextCosmeticTrail < 0.085f )
			return;

		_nextCosmeticTrail = 0f;
		Color col;
		if ( EquippedTrailId == "trail_rainbow" )
		{
			var hue = (Time.Now * 140f) % 360f;
			col = new ColorHsv( hue, 0.9f, 1f ).ToColor();
		}
		else
		{
			col = CosmeticsCatalog.GetTrail( EquippedTrailId ).PrimaryColor;
		}

		HubVfx.SpawnFloatingSpark( Scene, WorldPosition + Vector3.Up * 18f, col, 48f );
	}

	private void UpdateFlashlight()
	{
		if ( !_flashlightGo.IsValid() ) return;
		var gm = GameHubManager.Instance;
		var on = !IsSpectating && gm.IsValid() && gm.Phase == HubPhase.Playing
			&& gm.ActiveArenaGame == MinigameId.ChaosEvent
			&& gm.ActiveChaosModifier == ChaosModifier.BlackoutFlashlight;

		_flashlightGo.Enabled = on;
		if ( on )
		{
			_flashlightGo.WorldRotation = EyeAngles.ToRotation();
		}
	}

	private void RebuildHatVisual()
	{
		_builtHatId = EquippedHatId;
		if ( _hatRoot.IsValid() )
			_hatRoot.Destroy();

		if ( string.IsNullOrEmpty( EquippedHatId ) || EquippedHatId == "hat_none" )
			return;

		_hatRoot = new GameObject( true, "HatVisual" );
		_hatRoot.SetParent( GameObject, false );
		_hatRoot.NetworkMode = NetworkMode.Never;
		_hatRoot.LocalPosition = new Vector3( 0, 0, 72f );

		switch ( EquippedHatId )
		{
			case "hat_party":
				AddPart( _hatRoot, Model.Cube, new Vector3( 0, 0, 6 ), new Vector3( 0.28f, 0.28f, 0.36f ), new Color( 0.98f, 0.32f, 0.62f, 1f ) );
				AddPart( _hatRoot, Model.Sphere, new Vector3( 0, 0, 17 ), new Vector3( 0.16f ), new Color( 1f, 0.88f, 0.2f, 1f ) );
				break;

			case "hat_visor":
				AddPart( _hatRoot, Model.Cube, new Vector3( 9, 0, -4 ), new Vector3( 0.16f, 0.38f, 0.12f ), new Color( 0.12f, 0.94f, 1f, 1f ) );
				break;

			case "hat_tophat":
				AddPart( _hatRoot, Model.Cube, new Vector3( 0, 0, 2 ), new Vector3( 0.44f, 0.44f, 0.06f ), new Color( 0.12f, 0.12f, 0.16f, 1f ) );
				AddPart( _hatRoot, Model.Cube, new Vector3( 0, 0, 10 ), new Vector3( 0.28f, 0.28f, 0.34f ), new Color( 0.12f, 0.12f, 0.16f, 1f ) );
				AddPart( _hatRoot, Model.Cube, new Vector3( 0, 0, 5 ), new Vector3( 0.30f, 0.30f, 0.08f ), new Color( 1f, 0.82f, 0.16f, 1f ) );
				break;

			case "hat_viking":
				AddPart( _hatRoot, Model.Sphere, new Vector3( 0, 0, 2 ), new Vector3( 0.38f, 0.38f, 0.22f ), new Color( 0.48f, 0.52f, 0.60f, 1f ) );
				AddPart( _hatRoot, Model.Cube, new Vector3( 0, 13, 8 ), new Vector3( 0.10f, 0.24f, 0.22f ), new Color( 0.94f, 0.92f, 0.84f, 1f ) );
				AddPart( _hatRoot, Model.Cube, new Vector3( 0, -13, 8 ), new Vector3( 0.10f, 0.24f, 0.22f ), new Color( 0.94f, 0.92f, 0.84f, 1f ) );
				break;

			case "hat_halo":
				AddPart( _hatRoot, Model.Cube, new Vector3( 0, 10, 8 ), new Vector3( 0.42f, 0.06f, 0.06f ), new Color( 1f, 0.92f, 0.28f, 1f ) );
				AddPart( _hatRoot, Model.Cube, new Vector3( 0, -10, 8 ), new Vector3( 0.42f, 0.06f, 0.06f ), new Color( 1f, 0.92f, 0.28f, 1f ) );
				AddPart( _hatRoot, Model.Cube, new Vector3( 10, 0, 8 ), new Vector3( 0.06f, 0.42f, 0.06f ), new Color( 1f, 0.92f, 0.28f, 1f ) );
				AddPart( _hatRoot, Model.Cube, new Vector3( -10, 0, 8 ), new Vector3( 0.06f, 0.42f, 0.06f ), new Color( 1f, 0.92f, 0.28f, 1f ) );
				break;

			case "hat_crown":
				AddPart( _hatRoot, Model.Cube, new Vector3( 0, 0, 4 ), new Vector3( 0.36f, 0.36f, 0.18f ), new Color( 1f, 0.82f, 0.12f, 1f ) );
				AddPart( _hatRoot, Model.Sphere, new Vector3( 8, 0, 10 ), new Vector3( 0.10f ), new Color( 0.96f, 0.18f, 0.32f, 1f ) );
				AddPart( _hatRoot, Model.Sphere, new Vector3( -8, 0, 10 ), new Vector3( 0.10f ), new Color( 0.16f, 0.88f, 1f, 1f ) );
				break;
		}
	}

	private void RebuildWeaponVisual()
	{
		var effectiveWeapon = IsBuildGunActive ? WeaponId.BuildTool : EquippedWeapon;
		_builtWeaponId = effectiveWeapon;
		_builtWeaponSkinId = EquippedSkinId;
		_weaponRig = null;

		if ( _weaponRoot.IsValid() )
			_weaponRoot.Destroy();

		if ( effectiveWeapon == WeaponId.None )
			return;

		var skinColor = CosmeticsCatalog.GetSkin( EquippedSkinId ).PrimaryColor;
		_weaponRig = WeaponVisualBuilder.Build( GameObject, effectiveWeapon, skinColor, _defaultMat );
		_weaponRoot = _weaponRig?.Root;
	}

	[Rpc.Broadcast( NetFlags.Unreliable )]
	public void BroadcastWeaponFireVisual()
	{
		_weaponKick = 1.0f;
		_muzzleFlashUntil = 0.065f;
	}

	private void AddPart( GameObject parent, Model model, Vector3 localPos, Vector3 scale, Color tint )
	{
		var go = new GameObject( true, "Part" );
		go.SetParent( parent, false );
		go.NetworkMode = NetworkMode.Never;
		go.LocalPosition = localPos;
		go.LocalScale = scale;

		var mr = go.AddComponent<ModelRenderer>();
		mr.Model = model;
		mr.MaterialOverride = _defaultMat;
		mr.Tint = tint;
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
		EyeAngles = new Angles( 8f, angles.yaw, 0f );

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

	[Rpc.Owner]
	public void NotifyHitFeedback( int hitType, int damage, string label )
	{
		if ( IsBot )
			return;

		LastHitmarkerType = hitType;
		LastHitDamage = damage;
		LastHitLabel = label ?? string.Empty;
		HitmarkerUntil = hitType == 1 ? 0.36f : 0.24f;

		switch ( hitType )
		{
			case 1: // Kill / Elimination!
				LastKillFeedText = string.IsNullOrEmpty( label ) ? "ELIMINIERT!" : label;
				KillBannerUntil = 1.65f;
				HubAudioManager.PlayUi( HubAudioManager.SfxKillConfirm, 1.0f );
				break;
			case 2: // Blocked by Spawn Protection Shield
				HubAudioManager.PlayUi( HubAudioManager.SfxVoteClick, 1.55f );
				break;
			case 3: // Target Plate Hit
				HubAudioManager.PlayUi( HubAudioManager.SfxHitmarker, 1.24f );
				break;
			default: // Normal Hit
				HubAudioManager.PlayUi( HubAudioManager.SfxHitmarker, 1.0f );
				break;
		}
	}

	[Rpc.Owner]
	public void NotifyDamageTaken( int damage )
	{
		if ( IsBot )
			return;

		LastDamageTaken = damage;
		DamageFlashUntil = 0.32f;
		HubAudioManager.PlayUi( HubAudioManager.SfxDamageHit, 1.0f );

		if ( Scene.Camera.IsValid() )
			Scene.Camera.AddShake( 4.8f, 22f, 0.18f );
	}

	[Rpc.Broadcast( NetFlags.Unreliable | NetFlags.OwnerOnly )]
	private void BroadcastDashTrailPuff()
	{
		HubVfx.SpawnDashPuff( Scene, WorldPosition + Vector3.Up * 34f, HasBomb ? new Color( 1f, 0.42f, 0.14f, 0.85f ) : CosmeticsCatalog.GetSkin( EquippedSkinId ).PrimaryColor );
	}

	private Vector3 ComputeBuildPreviewPosition()
	{
		var eye = WorldPosition + Vector3.Up * 62f;
		var dir = EyeAngles.Forward;
		var tr = Scene.Trace.Ray( eye, eye + dir * 480f )
			.IgnoreGameObjectHierarchy( GameObject )
			.WithoutTags( "player", "spectator", "trigger" )
			.Run();

		var hitPos = tr.Hit ? tr.EndPosition : (eye + dir * 240f);
		// Snap slightly to 10-unit grid for clean building
		return new Vector3(
			MathF.Round( hitPos.x / 10f ) * 10f,
			MathF.Round( hitPos.y / 10f ) * 10f,
			MathF.Round( hitPos.z / 10f ) * 10f
		);
	}

	private void UpdateBuildGhostVisual()
	{
		var show = IsBuildGunActive && !IsBuildMenuOpen && !IsWardrobeOpen && AdminCommandSystem.IsAdmin( Connection.Local );
		if ( !show )
		{
			if ( _buildGhost.IsValid() )
				_buildGhost.Enabled = false;
			return;
		}

		if ( !_buildGhost.IsValid() )
		{
			_buildGhost = new GameObject( true, "BuildGhostPreview" );
			_buildGhost.NetworkMode = NetworkMode.Never;
			_buildGhostRenderer = _buildGhost.AddComponent<ModelRenderer>();
			_buildGhostRenderer.Model = Model.Cube;
			_buildGhostRenderer.MaterialOverride = Material.Load( "materials/default.vmat" );
		}

		_buildGhost.Enabled = true;
		var pos = ComputeBuildPreviewPosition();
		var scale = new Vector3( 1.2f, 1.2f, 1.2f );
		var offsetZ = 20f;

		if ( SelectedBuildPreset.StartsWith( "block:", StringComparison.OrdinalIgnoreCase ) )
		{
			var p = SelectedBuildPreset.Split( ':' );
			if ( p.Length >= 4
				&& float.TryParse( p[1], out var sx )
				&& float.TryParse( p[2], out var sy )
				&& float.TryParse( p[3], out var sz ) )
			{
				scale = new Vector3( sx / 50f, sy / 50f, sz / 50f );
				offsetZ = sz * 0.5f;
			}
		}
		else if ( SelectedBuildPreset.StartsWith( "spawn", StringComparison.OrdinalIgnoreCase ) || SelectedBuildPreset.StartsWith( "lobbyspawn", StringComparison.OrdinalIgnoreCase ) )
		{
			scale = new Vector3( 0.55f, 0.55f, 1.4f );
			offsetZ = 35f;
		}
		else if ( SelectedBuildPreset.StartsWith( "holo", StringComparison.OrdinalIgnoreCase ) )
		{
			scale = new Vector3( 1.6f, 0.25f, 0.9f );
			offsetZ = 95f;
		}

		_buildGhost.WorldPosition = pos + Vector3.Up * offsetZ;
		_buildGhost.WorldRotation = Rotation.FromYaw( BuildPreviewYaw );
		_buildGhost.LocalScale = scale;
		if ( _buildGhostRenderer.IsValid() )
			_buildGhostRenderer.Tint = new Color( 0.18f, 0.92f, 1f, 0.55f );
	}
}
