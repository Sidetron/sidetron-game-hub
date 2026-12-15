namespace SidetronGameHub;

/// <summary>
/// Host-only practice bot AI tailored to all 18 Sidetron Game Hub minigames (classic + PvP/weapon modes).
/// </summary>
[Title( "Hub Bot Brain" )]
[Category( "Sidetron Game Hub" )]
[Icon( "smart_toy" )]
public sealed class HubBotBrain : Component
{
	private HubPlayer _player;
	private TimeUntil _wanderTimer;
	private Vector3 _wanderDir;

	protected override void OnStart()
	{
		_player = Components.Get<HubPlayer>();
	}

	protected override void OnFixedUpdate()
	{
		if ( Scene.IsEditor || !Networking.IsHost )
			return;

		if ( !_player.IsValid() || !_player.IsBot || _player.IsSpectating )
			return;

		var gm = GameHubManager.Instance;
		if ( !gm.IsValid() )
			return;

		if ( _wanderTimer <= 0f )
		{
			_wanderTimer = Random.Shared.Float( 0.6f, 1.35f );
			var a = Random.Shared.Float( 0f, MathF.PI * 2f );
			_wanderDir = new Vector3( MathF.Cos( a ), MathF.Sin( a ), 0f );
		}

		if ( gm.Phase != HubPhase.Playing )
		{
			var toCenter = (-WorldPosition).WithZ( 0f );
			var lobbyDir = (toCenter.Length > 340f ? toCenter.Normal : Vector3.Zero) + _wanderDir * 0.45f;
			ApplyMove( lobbyDir, 720f );
			return;
		}

		switch ( gm.ActiveArenaGame )
		{
			case MinigameId.BombTag:
				ThinkBombTag( gm );
				break;
			case MinigameId.FloorIsLava:
				ThinkFloorIsLava();
				break;
			case MinigameId.ColorPanic:
				ThinkColorPanic( gm );
				break;
			case MinigameId.TileDrop:
				ThinkTileDrop();
				break;
			case MinigameId.RedLightGreenLight:
				ThinkRedLight( gm );
				break;
			case MinigameId.KingOfTheHill:
				ThinkKingOfTheHill( gm );
				break;
			case MinigameId.CrownChase:
				ThinkCrownChase( gm );
				break;
			case MinigameId.SumoRing:
			case MinigameId.BumperArena:
				ThinkRingKnockout();
				break;
			case MinigameId.CoinRush:
				ThinkCoinRush();
				break;
			case MinigameId.SpinnerSweep:
				ThinkSpinnerSweep( gm );
				break;
			case MinigameId.SniperDuel:
				ThinkSniperDuel();
				break;
			case MinigameId.SplatPaint:
				ThinkSplatPaint();
				break;
			case MinigameId.ShrinkingLMS:
				ThinkShrinkingLMS();
				break;
			case MinigameId.ChaosEvent:
			case MinigameId.OneInTheChamber:
			case MinigameId.GunGameSprint:
			case MinigameId.LaserTag:
				ThinkPvpCombat();
				break;
			default:
				ApplyMove( _wanderDir, 700f );
				break;
		}
	}

	private void ThinkSniperDuel()
	{
		// Strafe along own rooftop, aim across the gap at opponents or bonus target plates!
		var foe = NearestAliveOpponent();
		var arena = ArenaBuilder.Instance;

		Vector3 aimTarget = Vector3.Zero;
		bool hasTarget = false;

		if ( foe.IsValid() )
		{
			aimTarget = foe.WorldPosition + Vector3.Up * 44f;
			hasTarget = true;
		}
		else if ( arena.IsValid() )
		{
			var plate = arena.TargetPlates.FirstOrDefault( t => t.IsActive && t.Object.IsValid() );
			if ( plate is not null )
			{
				aimTarget = plate.Object.WorldPosition;
				hasTarget = true;
			}
		}

		// Stay safely on own skyscraper roof
		var roofCenterX = WorldPosition.x < 0f ? -520f : 520f;
		var strafe = new Vector3( (roofCenterX - WorldPosition.x) * 0.01f, _wanderDir.y, 0f );
		if ( WorldPosition.y > 420f ) strafe.y = -1f;
		if ( WorldPosition.y < -420f ) strafe.y = 1f;
		ApplyMove( strafe, 1200f, avoidObstacles: true, useSquareBounds: false );

		if ( hasTarget )
		{
			var aim = (aimTarget - (WorldPosition + Vector3.Up * 58f)).Normal;
			_player.BotAimDirection = aim;
			_player.EyeAngles = Rotation.LookAt( aim, Vector3.Up ).Angles();
			if ( Random.Shared.Float( 0f, 1f ) < 0.05f )
				_player.BotWantsAction = true;
		}
	}

	private void ThinkSplatPaint()
	{
		var arena = ArenaBuilder.Instance;
		if ( !arena.IsValid() ) return;

		var targetTile = arena.DynamicTiles
			.Where( t => t.IsActive && t.OwnerPlayerId != _player.GameObject.Id )
			.OrderBy( t => t.Center.Distance( WorldPosition ) )
			.FirstOrDefault();

		if ( targetTile is not null )
		{
			var to = (targetTile.Center - WorldPosition).WithZ( 0f );
			var aim = (targetTile.Center - (WorldPosition + Vector3.Up * 56f)).Normal;
			_player.BotAimDirection = aim;
			if ( Random.Shared.Float( 0f, 1f ) < 0.16f )
				_player.BotWantsAction = true;
			if ( to.Length > 260f && _player.DashCooldownRemaining <= 0f )
				_player.BotWantsDash = true;
			ApplyMove( to.Length > 1f ? to.Normal : _wanderDir, 660f );
			return;
		}

		ApplyMove( _wanderDir, 660f );
	}

	private void ThinkShrinkingLMS()
	{
		var arena = ArenaBuilder.Instance;
		var safeCenter = (-WorldPosition).WithZ( 0f );
		var foe = NearestAliveOpponent();

		// Prioritize moving onto non-crumbling inner tiles
		if ( arena.IsValid() )
		{
			var safeTile = arena.DynamicTiles
				.Where( t => t.IsActive && !t.IsCrumbling )
				.OrderBy( t => t.RingTier )
				.ThenBy( t => t.Center.Distance( WorldPosition ) )
				.FirstOrDefault();

			if ( safeTile is not null && safeTile.Center.Distance( WorldPosition ) > 180f )
			{
				ApplyMove( (safeTile.Center - WorldPosition).WithZ( 0f ).Normal, 500f, avoidObstacles: false );
				return;
			}
		}

		if ( foe.IsValid() && foe.WorldPosition.Distance( WorldPosition ) < 175f )
		{
			var aim = (foe.WorldPosition - WorldPosition).WithZ( 0f ).Normal;
			_player.BotAimDirection = aim;
			_player.EyeAngles = new Angles( 0f, Rotation.LookAt( aim, Vector3.Up ).Angles().yaw, 0f );
			_player.BotWantsAction = true;
		}

		ApplyMove( safeCenter.Length > 140f ? safeCenter.Normal : _wanderDir * 0.5f, 440f, avoidObstacles: false );
	}

	private void ThinkPvpCombat()
	{
		var foe = NearestAliveOpponent();
		if ( !foe.IsValid() )
		{
			ApplyMove( _wanderDir, 760f );
			return;
		}

		var delta = foe.WorldPosition - WorldPosition;
		var dist = delta.Length;
		var spec = WeaponCatalog.Get( _player.EquippedWeapon );
		var meleeNeeded = spec.IsMelee || (_player.EquippedWeapon == WeaponId.ChamberPistol && _player.Ammo <= 0);

		var aim = ((foe.WorldPosition + Vector3.Up * 44f) - (WorldPosition + Vector3.Up * 56f)).Normal;
		_player.BotAimDirection = aim;
		_player.EyeAngles = Rotation.LookAt( aim, Vector3.Up ).Angles();

		if ( meleeNeeded )
		{
			if ( dist < 160f )
				_player.BotWantsAction = true;
			if ( dist > 140f && dist < 320f && _player.DashCooldownRemaining <= 0f )
				_player.BotWantsDash = true;
			ApplyMove( delta.WithZ( 0f ).Normal, 760f );
		}
		else
		{
			// Strafe at medium range and shoot when roughly clear
			var flatDir = delta.WithZ( 0f ).Normal;
			var strafe = new Vector3( -flatDir.y, flatDir.x, 0f ) * (_wanderDir.x >= 0f ? 0.7f : -0.7f);
			var move = dist > 480f ? (flatDir + strafe * 0.4f) : (dist < 190f ? (-flatDir + strafe) : strafe);
			ApplyMove( move, 760f );

			if ( dist < spec.Range * 0.85f && Random.Shared.Float( 0f, 1f ) < 0.08f )
				_player.BotWantsAction = true;
		}
	}

	private void ThinkBombTag( GameHubManager gm )
	{
		if ( _player.HasBomb )
		{
			var target = NearestAliveOpponent();
			if ( target.IsValid() )
			{
				var to = (target.WorldPosition - WorldPosition).WithZ( 0f );
				if ( to.Length < 280f && to.Length > 100f && _player.DashCooldownRemaining <= 0f )
					_player.BotWantsDash = true;
				if ( to.Length < 120f )
					_player.BotWantsAction = true;
				ApplyMove( to.Normal, 820f );
				return;
			}
		}
		else
		{
			var carrier = FindPlayer( gm.ObjectiveHolderId );
			if ( carrier.IsValid() )
			{
				var away = (WorldPosition - carrier.WorldPosition).WithZ( 0f );
				if ( away.Length < 220f && _player.DashCooldownRemaining <= 0f )
					_player.BotWantsDash = true;
				var dir = away.Length > 1f ? away.Normal : _wanderDir;
				var tangent = new Vector3( -dir.y, dir.x, 0f ) * (_wanderDir.x >= 0f ? 0.45f : -0.45f);
				ApplyMove( dir + tangent, 820f );
				return;
			}
		}

		ApplyMove( _wanderDir, 800f );
	}

	private void ThinkFloorIsLava()
	{
		Vector3 target;
		if ( WorldPosition.z < 180f )
			target = new Vector3( WorldPosition.x >= 0 ? 620f : -620f, WorldPosition.y >= 0 ? 620f : -620f, 0f );
		else if ( WorldPosition.z < 330f )
			target = WorldPosition.x + WorldPosition.y >= 0 ? new Vector3( 360f, 360f, 220f ) : new Vector3( -360f, -360f, 220f );
		else if ( WorldPosition.z < 480f )
			target = new Vector3( WorldPosition.x >= 0 ? 280f : -280f, 0f, 360f );
		else
			target = new Vector3( 0f, 0f, 510f );

		var to = (target - WorldPosition).WithZ( 0f );
		if ( to.Length < 90f )
		{
			ApplyMove( (-WorldPosition).WithZ( 0f ) * 0.25f + _wanderDir * 0.25f, 760f );
		}
		else
		{
			if ( Random.Shared.Float( 0f, 1f ) < 0.05f )
				_player.BotWantsJump = true;
			ApplyMove( to.Normal, 780f );
		}
	}

	private void ThinkColorPanic( GameHubManager gm )
	{
		var arena = ArenaBuilder.Instance;
		if ( !arena.IsValid() ) return;

		var safeTile = arena.DynamicTiles
			.Where( t => t.IsActive && t.ColorIndex == gm.TargetColorIndex )
			.OrderBy( t => t.Center.Distance( WorldPosition ) )
			.FirstOrDefault();

		if ( safeTile is null )
		{
			ApplyMove( Vector3.Zero, 600f );
			return;
		}

		var to = (safeTile.Center - WorldPosition).WithZ( 0f );
		if ( to.Length < 45f )
		{
			_player.BotWishDirection = Vector3.Zero;
			return;
		}

		if ( to.Length > 240f && _player.DashCooldownRemaining <= 0f )
			_player.BotWantsDash = true;

		ApplyMove( to.Normal, 620f, avoidObstacles: false );
	}

	private void ThinkTileDrop()
	{
		var arena = ArenaBuilder.Instance;
		if ( !arena.IsValid() ) return;

		var bestTile = arena.DynamicTiles
			.Where( t => t.IsActive && !t.IsCrumbling && MathF.Abs( t.Center.z - WorldPosition.z ) < 120f )
			.OrderBy( t => MathF.Abs( t.Center.Distance( WorldPosition ) - 180f ) )
			.FirstOrDefault();

		if ( bestTile is null )
		{
			ApplyMove( (-WorldPosition).WithZ( 0f ).Normal, 460f, avoidObstacles: false );
			return;
		}

		var to = (bestTile.Center - WorldPosition).WithZ( 0f );
		if ( to.Length > 150f && Random.Shared.Float( 0f, 1f ) < 0.08f )
			_player.BotWantsJump = true;

		ApplyMove( to.Normal, 480f, avoidObstacles: false );
	}

	private void ThinkRedLight( GameHubManager gm )
	{
		if ( _player.HasFinishedRace )
		{
			_player.BotWishDirection = Vector3.Zero;
			return;
		}

		if ( gm.TrafficLightState == 2 || (gm.TrafficLightState == 1 && gm.TrafficLightTimer.Relative < 0.45f) )
		{
			_player.BotWishDirection = Vector3.Zero;
			return;
		}

		var goal = new Vector3( 1120f, WorldPosition.y.Clamp( -340f, 340f ), 0f );
		var to = (goal - WorldPosition).WithZ( 0f ).Normal;

		if ( gm.TrafficLightState == 0 && gm.TrafficLightTimer.Relative > 1.5f && _player.DashCooldownRemaining <= 0f )
			_player.BotWantsDash = true;

		ApplyMove( to, 1250f, useSquareBounds: false );
	}

	private void ThinkKingOfTheHill( GameHubManager gm )
	{
		var toZone = (gm.ObjectivePosition - WorldPosition).WithZ( 0f );
		var foe = NearestAliveOpponent();

		if ( foe.IsValid() && foe.WorldPosition.Distance( WorldPosition ) < 130f )
		{
			var lookFoe = (foe.WorldPosition - WorldPosition).WithZ( 0f ).Normal;
			_player.BotAimDirection = lookFoe;
			_player.EyeAngles = new Angles( 0f, Rotation.LookAt( lookFoe, Vector3.Up ).Angles().yaw, 0f );
			_player.BotWantsAction = true;
		}

		if ( toZone.Length > 95f )
		{
			if ( toZone.Length > 320f && _player.DashCooldownRemaining <= 0f )
				_player.BotWantsDash = true;
			ApplyMove( toZone.Normal, 740f );
		}
		else
		{
			ApplyMove( _wanderDir * 0.45f, 740f );
		}
	}

	private void ThinkCrownChase( GameHubManager gm )
	{
		if ( _player.HasCrown )
		{
			var chaser = NearestAliveOpponent();
			if ( chaser.IsValid() )
			{
				var away = (WorldPosition - chaser.WorldPosition).WithZ( 0f );
				if ( away.Length < 220f && _player.DashCooldownRemaining <= 0f )
					_player.BotWantsDash = true;
				var dir = away.Length > 1f ? away.Normal : _wanderDir;
				ApplyMove( dir + new Vector3( -dir.y, dir.x, 0f ) * 0.4f, 820f );
				return;
			}
		}
		else
		{
			var targetPos = gm.ObjectivePosition;
			var holder = FindPlayer( gm.ObjectiveHolderId );
			if ( holder.IsValid() ) targetPos = holder.WorldPosition;

			var to = (targetPos - WorldPosition).WithZ( 0f );
			if ( to.Length < 125f && holder.IsValid() )
				_player.BotWantsAction = true;
			if ( to.Length > 140f && to.Length < 340f && _player.DashCooldownRemaining <= 0f )
				_player.BotWantsDash = true;

			ApplyMove( to.Length > 1f ? to.Normal : _wanderDir, 820f );
			return;
		}

		ApplyMove( _wanderDir, 800f );
	}

	private void ThinkRingKnockout()
	{
		var distFromCenter = WorldPosition.WithZ( 0f ).Length;
		var target = NearestAliveOpponent();

		if ( distFromCenter > 340f )
		{
			ApplyMove( (-WorldPosition).WithZ( 0f ).Normal, 440f, avoidObstacles: false );
			return;
		}

		if ( target.IsValid() )
		{
			var to = (target.WorldPosition - WorldPosition).WithZ( 0f );
			if ( to.Length < 150f )
			{
				_player.BotAimDirection = to.Normal;
				_player.EyeAngles = new Angles( 0f, Rotation.LookAt( to.Normal, Vector3.Up ).Angles().yaw, 0f );
				_player.BotWantsAction = true;
			}
			else if ( to.Length < 270f && _player.DashCooldownRemaining <= 0f )
			{
				_player.BotWantsDash = true;
			}

			ApplyMove( to.Normal, 420f, avoidObstacles: false );
			return;
		}

		ApplyMove( (-WorldPosition).WithZ( 0f ).Normal, 420f, avoidObstacles: false );
	}

	private void ThinkCoinRush()
	{
		var arena = ArenaBuilder.Instance;
		if ( !arena.IsValid() ) return;

		var coin = arena.CoinSlots
			.Where( c => c.IsAvailable )
			.OrderBy( c => c.Position.Distance( WorldPosition ) - (c.IsDiamond ? 220f : 0f) )
			.FirstOrDefault();

		if ( coin is null )
		{
			ApplyMove( _wanderDir, 820f );
			return;
		}

		var to = (coin.Position - WorldPosition).WithZ( 0f );
		if ( to.Length > 240f && _player.DashCooldownRemaining <= 0f )
			_player.BotWantsDash = true;
		if ( coin.Position.z > WorldPosition.z + 25f && Random.Shared.Float( 0f, 1f ) < 0.08f )
			_player.BotWantsJump = true;

		ApplyMove( to.Length > 1f ? to.Normal : _wanderDir, 820f );
	}

	private void ThinkSpinnerSweep( GameHubManager gm )
	{
		var radial = WorldPosition.WithZ( 0f );
		var radius = radial.Length;
		var dirFromCenter = radius > 1f ? radial / radius : Vector3.Forward;
		var tangent = new Vector3( -dirFromCenter.y, dirFromCenter.x, 0f );

		var desired = tangent * 0.55f;
		if ( radius > 420f ) desired -= dirFromCenter * 1.1f;
		else if ( radius < 190f ) desired += dirFromCenter * 1.0f;

		var myAngle = MathF.Atan2( WorldPosition.y, WorldPosition.x ) * (180f / MathF.PI);
		var diff1 = MathF.Abs( NormalizeAngleDelta( myAngle - gm.SpinnerAngle ) );
		var diff2 = MathF.Abs( NormalizeAngleDelta( myAngle - (gm.SpinnerAngle + 180f) ) );
		if ( MathF.Min( diff1, diff2 ) < 26f )
			_player.BotWantsJump = true;

		ApplyMove( desired, 520f, avoidObstacles: false );
	}

	private static float NormalizeAngleDelta( float deg )
	{
		deg %= 360f;
		if ( deg > 180f ) deg -= 360f;
		if ( deg < -180f ) deg += 360f;
		return deg;
	}

	private void ApplyMove( Vector3 desired, float arenaHalfExtent, bool avoidObstacles = true, bool useSquareBounds = true )
	{
		if ( useSquareBounds )
		{
			var margin = arenaHalfExtent - 130f;
			if ( WorldPosition.x > margin ) desired.x -= (WorldPosition.x - margin) / 110f;
			if ( WorldPosition.x < -margin ) desired.x += (-margin - WorldPosition.x) / 110f;
			if ( WorldPosition.y > margin ) desired.y -= (WorldPosition.y - margin) / 110f;
			if ( WorldPosition.y < -margin ) desired.y += (-margin - WorldPosition.y) / 110f;
		}

		var dir = desired.WithZ( 0f );
		if ( dir.LengthSquared > 0.01f )
		{
			dir = dir.Normal;

			if ( avoidObstacles )
			{
				var low = WorldPosition + Vector3.Up * 34f;
				var high = WorldPosition + Vector3.Up * 72f;
				var lowHit = Scene.Trace.Ray( low, low + dir * 70f )
					.IgnoreGameObjectHierarchy( GameObject )
					.WithoutTags( "player", "spectator", "trigger" )
					.Run();

				if ( lowHit.Hit )
				{
					var highHit = Scene.Trace.Ray( high, high + dir * 70f )
						.IgnoreGameObjectHierarchy( GameObject )
						.WithoutTags( "player", "spectator", "trigger" )
						.Run();

					if ( !highHit.Hit )
						_player.BotWantsJump = true;
					else
					{
						var slide = Vector3.Cross( lowHit.Normal, Vector3.Up ).WithZ( 0f ).Normal;
						if ( Vector3.Dot( slide, dir ) < 0f ) slide = -slide;
						dir = (slide * 0.85f + lowHit.Normal.WithZ( 0f ) * 0.35f).Normal;
					}
				}
			}

			if ( _player.EquippedWeapon == WeaponId.None )
			{
				var yaw = Rotation.LookAt( dir, Vector3.Up ).Angles().yaw;
				_player.EyeAngles = new Angles( 0f, yaw, 0f );
			}
		}

		_player.BotWishDirection = dir;
	}

	private HubPlayer NearestAliveOpponent()
	{
		return Scene.GetAllComponents<HubPlayer>()
			.Where( p => p.IsValid() && p != _player && p.IsInRound && !p.IsSpectating )
			.OrderBy( p => p.WorldPosition.Distance( WorldPosition ) )
			.FirstOrDefault();
	}

	private HubPlayer FindPlayer( Guid id )
	{
		if ( id == Guid.Empty ) return null;
		return Scene.GetAllComponents<HubPlayer>().FirstOrDefault( p => p.IsValid() && p.GameObject.Id == id );
	}
}
