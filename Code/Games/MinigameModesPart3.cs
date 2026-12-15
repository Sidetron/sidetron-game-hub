namespace SidetronGameHub;

/// <summary>
/// Shared PvP raycast, hit detection, and weapon firing utilities for all weapon-based minigames.
/// </summary>
public static class PvpCombatHelper
{
	public sealed record ShotHitResult(
		Vector3 MuzzlePos,
		Vector3 EndPos,
		HubPlayer HitPlayer,
		ArenaTargetPlate HitTarget
	);

	public static ShotHitResult FireWeaponRay(
		GameHubManager gm,
		HubPlayer shooter,
		Vector3 aimDir,
		WeaponSpec spec,
		List<HubPlayer> activePlayers,
		Color? overrideColor = null )
	{
		var muzzle = shooter.WorldPosition + Vector3.Up * 56f + aimDir * 20f;
		var maxEnd = muzzle + aimDir * spec.Range;

		// 1. Check solid world geometry occlusion
		var worldTrace = gm.Scene.Trace.Ray( muzzle, maxEnd )
			.IgnoreGameObjectHierarchy( shooter.GameObject )
			.WithoutTags( "player", "spectator", "trigger" )
			.Run();

		var bestDist = worldTrace.Hit ? worldTrace.Distance : spec.Range;
		var endPos = worldTrace.Hit ? worldTrace.EndPosition : maxEnd;

		// 2. Check closest alive player along the ray (generous 32u hit radius for crisp party-game feel!)
		HubPlayer hitPlayer = null;
		foreach ( var candidate in activePlayers )
		{
			if ( candidate == shooter || !candidate.IsInRound || candidate.IsSpectating )
				continue;

			var center = candidate.WorldPosition + Vector3.Up * 40f;
			var toCenter = center - muzzle;
			var proj = Vector3.Dot( toCenter, aimDir );
			if ( proj < 0f || proj > bestDist )
				continue;

			var closestOnRay = muzzle + aimDir * proj;
			var lateralDist = center.Distance( closestOnRay );
			if ( lateralDist <= 36f )
			{
				bestDist = proj;
				endPos = closestOnRay;
				hitPlayer = candidate;
			}
		}

		// 3. Check active moving target plates if no closer player was hit
		ArenaTargetPlate hitTarget = null;
		var arena = ArenaBuilder.Instance;
		if ( hitPlayer is null && arena.IsValid() )
		{
			foreach ( var plate in arena.TargetPlates )
			{
				if ( !plate.IsActive || !plate.Object.IsValid() )
					continue;

				var tCenter = plate.Object.WorldPosition;
				var toCenter = tCenter - muzzle;
				var proj = Vector3.Dot( toCenter, aimDir );
				if ( proj < 0f || proj > bestDist )
					continue;

				var closestOnRay = muzzle + aimDir * proj;
				if ( tCenter.Distance( closestOnRay ) <= 52f )
				{
					bestDist = proj;
					endPos = closestOnRay;
					hitTarget = plate;
				}
			}
		}

		var beamCol = overrideColor ?? spec.BeamColor;
		gm.BroadcastWorldSfx( spec.SfxPath, muzzle );
		gm.BroadcastWeaponBeam( muzzle, endPos, beamCol, spec.Id == WeaponId.SniperRifle ? 0.16f : 0.11f );

		// Spawn Protection: deflect shot with cyan shield flash & sound, dealing zero damage/knockback!
		if ( hitPlayer.IsValid() && IsProtectedFromAttack( gm, hitPlayer, endPos, shooter ) )
		{
			hitPlayer = null;
		}

		return new ShotHitResult( muzzle, endPos, hitPlayer, hitTarget );
	}

	public static bool IsProtectedFromAttack( GameHubManager gm, HubPlayer target, Vector3? impactPos = null, HubPlayer attacker = null )
	{
		if ( !target.IsValid() || !target.IsSpawnProtected )
			return false;

		var fxPos = impactPos ?? (target.WorldPosition + Vector3.Up * 42f);
		gm.BroadcastWorldSfx( HubAudioManager.SfxVoteClick, fxPos, 1.55f );
		gm.BroadcastEnergyRing( fxPos, new Color( 0.18f, 0.92f, 1f, 0.95f ), 2.6f );
		gm.BroadcastPickupSparkle( fxPos, new Color( 0.25f, 0.96f, 1f, 1f ), 5 );
		if ( attacker.IsValid() )
			attacker.NotifyHitFeedback( 2, 0, "SCHILD!" );
		return true;
	}
}

// =============================================================================
// 11. SNIPER DUEL (Scharfschützen-Duell auf Skyline Rooftops)
// =============================================================================
public sealed class SniperDuelMode : IMinigameMode
{
	public MinigameId Id => MinigameId.SniperDuel;

	public void OnRoundStart( GameHubManager gm, List<HubPlayer> activePlayers )
	{
		gm.RoundTimer = 38f;
		foreach ( var p in activePlayers )
		{
			p.EquippedWeapon = WeaponId.SniperRifle;
			p.Health = 100;
			p.Eliminations = 0;
		}

		var arena = ArenaBuilder.Instance;
		if ( arena.IsValid() )
		{
			foreach ( var tp in arena.TargetPlates )
			{
				tp.IsActive = true;
				gm.BroadcastTargetPlate( tp.Index, true );
			}
		}

		gm.LiveObjectiveText = "SCHARFSCHÜTZEN-DUELL · 1-HIT RAILGUN!";
		gm.LiveSubText = "Schalte Gegner (+120) oder goldene Zielscheiben (+60) aus!";
	}

	public void OnRoundTick( GameHubManager gm, List<HubPlayer> activePlayers, float dt )
	{
		var arena = ArenaBuilder.Instance;
		if ( arena.IsValid() )
		{
			foreach ( var tp in arena.TargetPlates )
			{
				if ( !tp.IsActive && tp.RespawnTimer <= 0f )
				{
					tp.IsActive = true;
					gm.BroadcastTargetPlate( tp.Index, true );
				}
			}
		}

		foreach ( var p in activePlayers.ToList() )
		{
			if ( p.WorldPosition.z < ArenaBuilder.CurrentKillZ )
				gm.EliminatePlayer( p, $"{p.PlayerName} ist vom Hochhaus gestürzt!" );
		}

		var alive = activePlayers.Where( p => p.IsInRound ).ToList();
		gm.LiveObjectiveText = $"SNIPER-DUELL · LEBEND: {alive.Count} · {MathF.Max( 0f, gm.RoundTimer.Relative ):0.0}s";
		gm.LiveSubText = "LMB = Schuss · RMB = Zielfernrohr-Zoom · Geh in Deckung!";

		if ( alive.Count <= 1 || gm.RoundTimer <= 0f )
		{
			var winner = alive.OrderByDescending( p => p.RoundPoints ).ThenByDescending( p => p.Eliminations ).FirstOrDefault();
			gm.FinishRound( winner, 250 );
		}
	}

	public void OnPlayerAction( GameHubManager gm, HubPlayer actor, Vector3 aimDir, List<HubPlayer> activePlayers )
	{
		var spec = WeaponCatalog.Get( WeaponId.SniperRifle );
		var hit = PvpCombatHelper.FireWeaponRay( gm, actor, aimDir, spec, activePlayers );

		if ( hit.HitPlayer.IsValid() )
		{
			actor.Eliminations++;
			gm.AwardPoints( actor, 120 );
			actor.NotifyHitFeedback( 1, 100, $"SNIPED {hit.HitPlayer.PlayerName} (+120)" );
			hit.HitPlayer.NotifyDamageTaken( 100 );
			gm.BroadcastBurstFx( hit.EndPos, new Color( 0.16f, 0.88f, 1f, 1f ), Color.White.WithAlpha( 0.6f ), 3.4f );
			gm.EliminatePlayer( hit.HitPlayer, $"{actor.PlayerName} sniped {hit.HitPlayer.PlayerName}! (+120)" );
		}
		else if ( hit.HitTarget is not null )
		{
			hit.HitTarget.IsActive = false;
			hit.HitTarget.RespawnTimer = 4.5f;
			gm.BroadcastTargetPlate( hit.HitTarget.Index, false );
			gm.AwardPoints( actor, 60 );
			actor.NotifyHitFeedback( 3, 60, "ZIELSCHEIBE +60" );
			gm.BroadcastUiSfx( HubAudioManager.SfxDiamond, 1.1f );
			gm.BroadcastPickupSparkle( hit.EndPos, new Color( 1f, 0.86f, 0.14f, 1f ), 12 );
			gm.SetBanner( $"{actor.PlayerName} trifft Bonus-Zielscheibe! (+60)", 1.5f );
		}
	}

	public void OnPlayerDisconnected( GameHubManager gm, List<HubPlayer> activePlayers ) { }
}

// =============================================================================
// 12. SPLAT / PAINT-ARENA (Boden einfärben mit Paint-Blaster & Laufen!)
// =============================================================================
public sealed class SplatPaintMode : IMinigameMode
{
	public MinigameId Id => MinigameId.SplatPaint;

	private readonly Dictionary<Guid, int> _tileCounts = new();

	public void OnRoundStart( GameHubManager gm, List<HubPlayer> activePlayers )
	{
		_tileCounts.Clear();
		gm.RoundTimer = 35f;

		foreach ( var p in activePlayers )
		{
			p.EquippedWeapon = WeaponId.PaintBlaster;
			p.Health = 100;
		}

		gm.LiveObjectiveText = "SPLAT / PAINT-ARENA · FÄRBE DIE MEISTEN FELDER!";
		gm.LiveSubText = "LMB = Paint-Blaster · Laufen färbt ebenfalls den Boden!";
	}

	public void OnRoundTick( GameHubManager gm, List<HubPlayer> activePlayers, float dt )
	{
		var arena = ArenaBuilder.Instance;
		if ( arena.IsValid() )
		{
			// Painting by running over tiles!
			foreach ( var p in activePlayers )
			{
				var skinCol = CosmeticsCatalog.GetSkin( p.EquippedSkinId ).PrimaryColor;
				foreach ( var tile in arena.DynamicTiles )
				{
					if ( !tile.IsActive || tile.OwnerPlayerId == p.GameObject.Id )
						continue;

					if ( MathF.Abs( p.WorldPosition.x - tile.Center.x ) <= tile.HalfSize &&
						 MathF.Abs( p.WorldPosition.y - tile.Center.y ) <= tile.HalfSize )
					{
						PaintTileForPlayer( gm, tile, p, skinCol );
						break;
					}
				}
			}

			// Tally painted tile counts
			_tileCounts.Clear();
			foreach ( var tile in arena.DynamicTiles )
			{
				if ( tile.OwnerPlayerId != Guid.Empty )
					_tileCounts[tile.OwnerPlayerId] = _tileCounts.GetValueOrDefault( tile.OwnerPlayerId ) + 1;
			}
		}

		HubPlayer leader = null;
		var leaderCount = 0;
		foreach ( var p in activePlayers )
		{
			var c = _tileCounts.GetValueOrDefault( p.GameObject.Id );
			if ( c > leaderCount )
			{
				leaderCount = c;
				leader = p;
			}
		}

		gm.LiveObjectiveText = $"PAINT-ARENA · {MathF.Max( 0f, gm.RoundTimer.Relative ):0.0}s";
		gm.LiveSubText = leader.IsValid()
			? $"Führung: {leader.PlayerName} ({leaderCount} Felder) · LMB = Paint-Blaster!"
			: "Färbe so viele Felder wie möglich in deiner Farbe!";

		if ( gm.RoundTimer <= 0f )
		{
			// Award points proportional to final painted territory!
			foreach ( var p in activePlayers )
			{
				var owned = _tileCounts.GetValueOrDefault( p.GameObject.Id );
				if ( owned > 0 )
					gm.AwardPoints( p, owned * 8 );
			}
			gm.FinishRound( leader, 220 );
		}
	}

	public void OnPlayerAction( GameHubManager gm, HubPlayer actor, Vector3 aimDir, List<HubPlayer> activePlayers )
	{
		var skinCol = CosmeticsCatalog.GetSkin( actor.EquippedSkinId ).PrimaryColor;
		var spec = WeaponCatalog.Get( WeaponId.PaintBlaster );
		var hit = PvpCombatHelper.FireWeaponRay( gm, actor, aimDir, spec, activePlayers, skinCol );

		if ( hit.HitPlayer.IsValid() )
		{
			var push = aimDir.WithZ( 0f ).Normal;
			hit.HitPlayer.ApplyKnockback( push * 320f + Vector3.Up * 120f );
			gm.AwardPoints( actor, 15 );
			actor.NotifyHitFeedback( 0, 15, "+15 FARBTREFFER" );
			hit.HitPlayer.NotifyDamageTaken( 15 );
		}

		// Splash paint onto all tiles within splash radius of impact point!
		var arena = ArenaBuilder.Instance;
		if ( arena.IsValid() )
		{
			foreach ( var tile in arena.DynamicTiles )
			{
				if ( !tile.IsActive ) continue;
				if ( tile.Center.WithZ( 0f ).Distance( hit.EndPos.WithZ( 0f ) ) <= 175f )
				{
					PaintTileForPlayer( gm, tile, actor, skinCol );
				}
			}
		}

		gm.BroadcastPickupSparkle( hit.EndPos + Vector3.Up * 14f, skinCol, 6 );
	}

	private void PaintTileForPlayer( GameHubManager gm, ArenaTile tile, HubPlayer owner, Color col )
	{
		if ( tile.OwnerPlayerId == owner.GameObject.Id ) return;
		tile.OwnerPlayerId = owner.GameObject.Id;
		gm.BroadcastTilePaint( tile.Index, col, owner.GameObject.Id );
	}

	public void OnPlayerDisconnected( GameHubManager gm, List<HubPlayer> activePlayers ) { }
}

// =============================================================================
// 13. CHAOS-WETTER / EVENT-RUNDE (Zufällige Live-Modifikatoren alle 9s!)
// =============================================================================
public sealed class ChaosEventMode : IMinigameMode
{
	public MinigameId Id => MinigameId.ChaosEvent;

	private TimeUntil _nextModifierTimer;
	private TimeSince _meteorSpawnTimer;
	private readonly Dictionary<Guid, TimeUntil> _respawnTimers = new();
	private readonly List<GameObject> _meteorProps = new();

	public void OnRoundStart( GameHubManager gm, List<HubPlayer> activePlayers )
	{
		_respawnTimers.Clear();
		CleanupMeteors();
		gm.RoundTimer = 42f;
		_meteorSpawnTimer = 0f;

		foreach ( var p in activePlayers )
		{
			p.EquippedWeapon = WeaponId.LaserRifle;
			p.Health = 100;
			p.Eliminations = 0;
			p.SpeedMultiplier = 1.0f;
			p.GravityMultiplier = 1.0f;
		}

		RollNextChaosModifier( gm, activePlayers );
	}

	private void RollNextChaosModifier( GameHubManager gm, List<HubPlayer> activePlayers )
	{
		var choices = new[]
		{
			ChaosModifier.LowGravity,
			ChaosModifier.TurboSpeed,
			ChaosModifier.BlackoutFlashlight,
			ChaosModifier.WeaponDrops,
			ChaosModifier.MeteorProps
		}.Where( c => c != gm.ActiveChaosModifier ).ToList();

		gm.ActiveChaosModifier = Random.Shared.FromList( choices );
		_nextModifierTimer = 9.5f;

		// Apply global physics/speed modifiers cleanly to all players
		foreach ( var p in gm.GetAllPlayers() )
		{
			p.GravityMultiplier = gm.ActiveChaosModifier == ChaosModifier.LowGravity ? 0.36f : 1.0f;
			p.SpeedMultiplier = gm.ActiveChaosModifier == ChaosModifier.TurboSpeed ? 1.65f : 1.0f;
		}

		// Spawn weapon drop pickups on coin slots during WeaponDrops!
		var arena = ArenaBuilder.Instance;
		if ( arena.IsValid() )
		{
			var showDrops = gm.ActiveChaosModifier == ChaosModifier.WeaponDrops;
			foreach ( var slot in arena.CoinSlots )
				gm.BroadcastCoinSlot( slot.Index, showDrops );
		}

		var label = GetModifierName( gm.ActiveChaosModifier );
		gm.BroadcastUiSfx( HubAudioManager.SfxGreenLight, 1.2f );
		gm.SetBanner( $"CHAOS-EVENT: {label}!", 2.4f );
	}

	private static string GetModifierName( ChaosModifier m ) => m switch
	{
		ChaosModifier.LowGravity => "MOND-SCHWERKRAFT (LOW GRAVITY)",
		ChaosModifier.TurboSpeed => "TURBO-SPEED (1.65x TEMPO)",
		ChaosModifier.BlackoutFlashlight => "BLACKOUT + TASCHENLAMPE",
		ChaosModifier.WeaponDrops => "WAFFEN-REGEN (NEUE WAFFEN AUFHEBEN!)",
		ChaosModifier.MeteorProps => "METEOR-HAGEL (FLIEGENDE PROPS!)",
		_ => "CHAOS"
	};

	public void OnRoundTick( GameHubManager gm, List<HubPlayer> activePlayers, float dt )
	{
		// Process quick 2s respawns
		ProcessRespawns( gm );

		if ( _nextModifierTimer <= 0f )
			RollNextChaosModifier( gm, activePlayers );

		// WeaponDrops: touching any active drop equips a random fun weapon + 40 bonus points!
		var arena = ArenaBuilder.Instance;
		if ( gm.ActiveChaosModifier == ChaosModifier.WeaponDrops && arena.IsValid() )
		{
			foreach ( var slot in arena.CoinSlots )
			{
				if ( !slot.IsAvailable ) continue;
				foreach ( var p in activePlayers )
				{
					if ( p.WorldPosition.Distance( slot.Position + Vector3.Up * 24f ) <= 75f )
					{
						var weps = WeaponCatalog.GunGameOrder;
						p.EquippedWeapon = weps[Random.Shared.Int( 0, weps.Length - 1 )];
						p.Ammo = 1;
						gm.AwardPoints( p, 40 );
						gm.BroadcastCoinSlot( slot.Index, false );
						gm.BroadcastUiSfx( HubAudioManager.SfxCoin );
						gm.BroadcastPickupSparkle( slot.Position + Vector3.Up * 30f, Color.Yellow, 10 );
						break;
					}
				}
			}
		}

		// MeteorProps: spawn bouncing chaotic props & knock players near impacts!
		if ( gm.ActiveChaosModifier == ChaosModifier.MeteorProps && _meteorSpawnTimer >= 1.25f )
		{
			_meteorSpawnTimer = 0f;
			SpawnMeteorImpact( gm, activePlayers );
		}

		var leader = gm.GetAllPlayers().Where( p => p.WantsToPlay ).OrderByDescending( p => p.RoundPoints ).FirstOrDefault();
		gm.LiveObjectiveText = $"CHAOS: {GetModifierName( gm.ActiveChaosModifier )} · {MathF.Max( 0f, gm.RoundTimer.Relative ):0.0}s";
		gm.LiveSubText = leader.IsValid()
			? $"Führung: {leader.PlayerName} ({leader.RoundPoints} Pkt) · LMB = Kämpfen!"
			: "Überlebe das Chaos & sammle Punkte!";

		if ( gm.RoundTimer <= 0f )
		{
			CleanupMeteors();
			gm.ActiveChaosModifier = ChaosModifier.None;
			foreach ( var p in gm.GetAllPlayers() )
			{
				p.GravityMultiplier = 1.0f;
				p.SpeedMultiplier = 1.0f;
			}
			gm.FinishRound( leader, 220 );
		}
	}

	private void SpawnMeteorImpact( GameHubManager gm, List<HubPlayer> activePlayers )
	{
		var impact = new Vector3( Random.Shared.Float( -580f, 580f ), Random.Shared.Float( -580f, 580f ), 40f );
		gm.BroadcastWorldSfx( HubAudioManager.SfxExplosion, impact, 1.2f );
		gm.BroadcastBurstFx( impact, new Color( 1f, 0.56f, 0.12f, 1f ), new Color( 0.9f, 0.16f, 0.08f, 0.7f ), 3.6f );

		foreach ( var p in activePlayers )
		{
			var d = p.WorldPosition.Distance( impact );
			if ( d < 220f )
			{
				var push = (p.WorldPosition - impact).WithZ( 0f );
				push = push.LengthSquared > 0.01f ? push.Normal : Vector3.Forward;
				p.ApplyKnockback( push * 580f + Vector3.Up * 340f );
			}
		}

		// Spawn a bouncing local physics cube prop briefly for chaotic visual clutter
		if ( _meteorProps.Count < 8 )
		{
			var prop = new GameObject( true, "ChaosMeteorProp" );
			prop.WorldPosition = impact + Vector3.Up * 260f;
			prop.LocalScale = new Vector3( 0.85f );
			var mr = prop.AddComponent<ModelRenderer>();
			mr.Model = Model.Cube;
			mr.MaterialOverride = Material.Load( "materials/default.vmat" );
			mr.Tint = new Color( 0.98f, 0.42f, 0.14f, 1f );
			var col = prop.AddComponent<BoxCollider>();
			col.Scale = new Vector3( 50f, 50f, 50f );
			var rb = prop.AddComponent<Rigidbody>();
			rb.Velocity = new Vector3( Random.Shared.Float( -280f, 280f ), Random.Shared.Float( -280f, 280f ), -220f );
			prop.NetworkSpawn();
			_meteorProps.Add( prop );
		}
	}

	private void CleanupMeteors()
	{
		foreach ( var go in _meteorProps )
		{
			if ( go.IsValid() ) go.Destroy();
		}
		_meteorProps.Clear();
	}

	public void OnPlayerAction( GameHubManager gm, HubPlayer actor, Vector3 aimDir, List<HubPlayer> activePlayers )
	{
		var spec = WeaponCatalog.Get( actor.EquippedWeapon );
		if ( spec.IsMelee )
		{
			gm.BroadcastWorldSfx( spec.SfxPath, actor.WorldPosition );
			gm.BroadcastEnergyRing( actor.WorldPosition + aimDir * 55f + Vector3.Up * 40f, spec.BeamColor, 3.8f );
			foreach ( var t in activePlayers.Where( p => p != actor && p.WorldPosition.Distance( actor.WorldPosition ) <= spec.Range ) )
			{
				if ( PvpCombatHelper.IsProtectedFromAttack( gm, t, attacker: actor ) )
					continue;
				var push = (t.WorldPosition - actor.WorldPosition).WithZ( 0f ).Normal;
				t.ApplyKnockback( push * spec.Knockback + Vector3.Up * 240f );
				ApplyChaosDamage( gm, actor, t, spec.Damage );
			}
			return;
		}

		var hit = PvpCombatHelper.FireWeaponRay( gm, actor, aimDir, spec, activePlayers );
		if ( hit.HitPlayer.IsValid() )
		{
			hit.HitPlayer.ApplyKnockback( aimDir.WithZ( 0f ).Normal * spec.Knockback + Vector3.Up * 110f );
			ApplyChaosDamage( gm, actor, hit.HitPlayer, spec.Damage );
		}
	}

	private void ApplyChaosDamage( GameHubManager gm, HubPlayer attacker, HubPlayer victim, int dmg )
	{
		victim.Health = Math.Max( 0, victim.Health - dmg );
		victim.NotifyDamageTaken( dmg );

		if ( victim.Health <= 0 )
		{
			attacker.Eliminations++;
			gm.AwardPoints( attacker, 90 );
			attacker.NotifyHitFeedback( 1, dmg, $"ELIMINIERT: {victim.PlayerName} (+90)" );
			gm.BroadcastBurstFx( victim.WorldPosition + Vector3.Up * 44f, Color.Orange, Color.Red.WithAlpha( 0.5f ), 3.0f, shake: false );
			victim.IsSpectating = true;
			victim.IsInRound = false;
			_respawnTimers[victim.GameObject.Id] = 2.0f;
			gm.SetBanner( $"{attacker.PlayerName} eliminiert {victim.PlayerName}! (+90)", 1.3f );
		}
		else
		{
			attacker.NotifyHitFeedback( 0, dmg, string.Empty );
		}
	}

	private void ProcessRespawns( GameHubManager gm )
	{
		foreach ( var kv in _respawnTimers.ToList() )
		{
			if ( kv.Value > 0f ) continue;
			_respawnTimers.Remove( kv.Key );
			var p = gm.GetAllPlayers().FirstOrDefault( x => x.GameObject.Id == kv.Key && x.WantsToPlay );
			if ( p.IsValid() )
			{
				p.Health = 100;
				p.IsInRound = true;
				p.IsSpectating = false;
				var sp = ArenaBuilder.Instance.GetSpawnTransform( Random.Shared.Int( 0, 11 ) );
				p.TeleportTo( sp.Position, sp.Rotation );
				gm.GrantSpawnProtection( p );
			}
		}
	}

	public void OnPlayerDisconnected( GameHubManager gm, List<HubPlayer> activePlayers ) { }
}

// =============================================================================
// 14. SHRINKING LMS (Last Man Standing auf schrumpfender Fläche!)
// =============================================================================
public sealed class ShrinkingLMSMode : IMinigameMode
{
	public MinigameId Id => MinigameId.ShrinkingLMS;

	private int _shrinkStage; // 0 = all intact, 1 = outer warning, 2 = outer gone, 3 = mid warning, 4 = mid gone
	private TimeUntil _stageTimer;
	private readonly Dictionary<Guid, Guid> _lastAttacker = new();

	public void OnRoundStart( GameHubManager gm, List<HubPlayer> activePlayers )
	{
		_shrinkStage = 0;
		_stageTimer = 5.5f;
		_lastAttacker.Clear();
		gm.RoundTimer = 40f;

		foreach ( var p in activePlayers )
		{
			p.EquippedWeapon = WeaponId.BumperHammer;
			p.Health = 100;
		}

		var arena = ArenaBuilder.Instance;
		if ( arena.IsValid() )
		{
			foreach ( var t in arena.DynamicTiles )
				gm.BroadcastTileState( t.Index, true, false );
		}

		gm.LiveObjectiveText = "SCHRUMPF-ARENA LMS · BLEIB IN DER MITTE!";
		gm.LiveSubText = "Äußere Ringe brechen weg — LMB = Bumper-Hammer-Schubser!";
	}

	public void OnRoundTick( GameHubManager gm, List<HubPlayer> activePlayers, float dt )
	{
		if ( _stageTimer <= 0f && _shrinkStage < 4 )
		{
			_shrinkStage++;
			var arena = ArenaBuilder.Instance;
			if ( _shrinkStage == 1 )
			{
				_stageTimer = 2.6f;
				SetRingState( gm, arena, ringTier: 2, active: true, crumbling: true );
				gm.BroadcastUiSfx( HubAudioManager.SfxRedLight, 1.05f );
				gm.SetBanner( "ACHTUNG: ÄUSSERER RING BRICHT WEG!", 2.2f );
			}
			else if ( _shrinkStage == 2 )
			{
				_stageTimer = 6.5f;
				SetRingState( gm, arena, ringTier: 2, active: false, crumbling: false );
				gm.BroadcastUiSfx( HubAudioManager.SfxExplosion, 0.9f );
			}
			else if ( _shrinkStage == 3 )
			{
				_stageTimer = 2.8f;
				SetRingState( gm, arena, ringTier: 1, active: true, crumbling: true );
				gm.BroadcastUiSfx( HubAudioManager.SfxRedLight, 1.2f );
				gm.SetBanner( "ACHTUNG: MITTLERER RING BRICHT WEG!", 2.2f );
			}
			else if ( _shrinkStage == 4 )
			{
				_stageTimer = 99f;
				SetRingState( gm, arena, ringTier: 1, active: false, crumbling: false );
				gm.BroadcastUiSfx( HubAudioManager.SfxExplosion, 1.0f );
				gm.SetBanner( "FINALE AUF DER GOLD-INSEL!", 2.2f );
			}
		}

		foreach ( var p in activePlayers.ToList() )
		{
			if ( p.WorldPosition.z < ArenaBuilder.CurrentKillZ )
			{
				if ( _lastAttacker.TryGetValue( p.GameObject.Id, out var aid ) )
				{
					var att = activePlayers.FirstOrDefault( x => x.GameObject.Id == aid && x.IsInRound );
					if ( att.IsValid() )
					{
						gm.AwardPoints( att, 90 );
						gm.EliminatePlayer( p, $"{att.PlayerName} schleudert {p.PlayerName} ins Nichts! (+90)" );
						continue;
					}
				}
				gm.EliminatePlayer( p, $"{p.PlayerName} ist abgestürzt!" );
			}
		}

		var alive = activePlayers.Where( p => p.IsInRound ).ToList();
		gm.LiveObjectiveText = $"SCHRUMPF-ARENA · ÜBERLEBENDE: {alive.Count} · {MathF.Max( 0f, gm.RoundTimer.Relative ):0.0}s";
		gm.LiveSubText = "LMB = Bumper-Hammer! Bleib auf dem sicheren Kern!";

		if ( alive.Count <= 1 || gm.RoundTimer <= 0f )
		{
			var winner = alive.OrderBy( p => p.WorldPosition.WithZ( 0f ).Length ).FirstOrDefault();
			gm.FinishRound( winner, 250 );
		}
	}

	private static void SetRingState( GameHubManager gm, ArenaBuilder arena, int ringTier, bool active, bool crumbling )
	{
		if ( !arena.IsValid() ) return;
		foreach ( var t in arena.DynamicTiles )
		{
			if ( t.RingTier == ringTier )
				gm.BroadcastTileState( t.Index, active, crumbling );
		}
	}

	public void OnPlayerAction( GameHubManager gm, HubPlayer actor, Vector3 aimDir, List<HubPlayer> activePlayers )
	{
		var spec = WeaponCatalog.Get( WeaponId.BumperHammer );
		gm.BroadcastWorldSfx( spec.SfxPath, actor.WorldPosition );
		gm.BroadcastEnergyRing( actor.WorldPosition + aimDir * 50f + Vector3.Up * 38f, spec.BeamColor, 4.0f );

		foreach ( var target in activePlayers )
		{
			if ( target == actor ) continue;
			if ( target.WorldPosition.Distance( actor.WorldPosition ) <= spec.Range )
			{
				if ( PvpCombatHelper.IsProtectedFromAttack( gm, target, attacker: actor ) )
					continue;
				var push = (target.WorldPosition - actor.WorldPosition).WithZ( 0f );
				push = push.LengthSquared > 0.01f ? push.Normal : aimDir;
				target.ApplyKnockback( push * spec.Knockback + Vector3.Up * 250f );
				_lastAttacker[target.GameObject.Id] = actor.GameObject.Id;
				actor.NotifyHitFeedback( 0, 0, "BONK!" );
				target.NotifyDamageTaken( 15 );
			}
		}
	}

	public void OnPlayerDisconnected( GameHubManager gm, List<HubPlayer> activePlayers ) { }
}

// =============================================================================
// 15. ONE IN THE CHAMBER (1 Kugel, 1-Hit-KO, Kill lädt nach, leer = Nahkampf!)
// =============================================================================
public sealed class OneInTheChamberMode : IMinigameMode
{
	public MinigameId Id => MinigameId.OneInTheChamber;

	public void OnRoundStart( GameHubManager gm, List<HubPlayer> activePlayers )
	{
		gm.RoundTimer = 38f;
		foreach ( var p in activePlayers )
		{
			p.EquippedWeapon = WeaponId.ChamberPistol;
			p.Ammo = 1;
			p.Health = 100;
			p.Eliminations = 0;
		}
		gm.LiveObjectiveText = "ONE IN THE CHAMBER · 1 TÖDLICHE KUGEL!";
		gm.LiveSubText = "Jeder Kill lädt sofort nach! Leer = LMB Nahkampf-KO!";
	}

	public void OnRoundTick( GameHubManager gm, List<HubPlayer> activePlayers, float dt )
	{
		foreach ( var p in activePlayers.ToList() )
		{
			if ( p.WorldPosition.z < ArenaBuilder.CurrentKillZ )
				gm.EliminatePlayer( p, $"{p.PlayerName} ist abgestürzt!" );
		}

		var alive = activePlayers.Where( p => p.IsInRound ).ToList();
		gm.LiveObjectiveText = $"ONE IN THE CHAMBER · LEBEND: {alive.Count} · {MathF.Max( 0f, gm.RoundTimer.Relative ):0.0}s";
		gm.LiveSubText = "1 Schuss = 1 Kill! Kein Schuss mehr? Nahkampf mit LMB!";

		if ( alive.Count <= 1 || gm.RoundTimer <= 0f )
		{
			var winner = alive.OrderByDescending( p => p.Eliminations ).ThenByDescending( p => p.RoundPoints ).FirstOrDefault();
			gm.FinishRound( winner, 250 );
		}
	}

	public void OnPlayerAction( GameHubManager gm, HubPlayer actor, Vector3 aimDir, List<HubPlayer> activePlayers )
	{
		if ( actor.Ammo > 0 )
		{
			actor.Ammo--;
			var spec = WeaponCatalog.Get( WeaponId.ChamberPistol );
			var hit = PvpCombatHelper.FireWeaponRay( gm, actor, aimDir, spec, activePlayers );
			if ( hit.HitPlayer.IsValid() )
			{
				actor.Ammo = 1; // Instant bullet refill on kill!
				actor.Eliminations++;
				gm.AwardPoints( actor, 130 );
				actor.NotifyHitFeedback( 1, 100, $"ONE-SHOT: {hit.HitPlayer.PlayerName} (+1 KUGEL)" );
				hit.HitPlayer.NotifyDamageTaken( 100 );
				gm.BroadcastUiSfx( HubAudioManager.SfxCoin, 1.25f );
				gm.BroadcastBurstFx( hit.EndPos, new Color( 1f, 0.86f, 0.14f, 1f ), Color.White.WithAlpha( 0.6f ), 3.4f );
				gm.EliminatePlayer( hit.HitPlayer, $"{actor.PlayerName} eliminiert {hit.HitPlayer.PlayerName}! (+1 Kugel)" );
			}
		}
		else
		{
			// Out of ammo: lethal close-range melee strike!
			gm.BroadcastWorldSfx( HubAudioManager.SfxShove, actor.WorldPosition );
			gm.BroadcastEnergyRing( actor.WorldPosition + aimDir * 48f + Vector3.Up * 40f, Color.White, 2.8f );

			var victim = activePlayers
				.Where( p => p != actor && p.WorldPosition.Distance( actor.WorldPosition ) <= 135f )
				.OrderBy( p => p.WorldPosition.Distance( actor.WorldPosition ) )
				.FirstOrDefault();

			if ( victim.IsValid() && !PvpCombatHelper.IsProtectedFromAttack( gm, victim, attacker: actor ) )
			{
				actor.Ammo = 1;
				actor.Eliminations++;
				gm.AwardPoints( actor, 150 );
				actor.NotifyHitFeedback( 1, 100, $"NAHKAMPF-KO: {victim.PlayerName} (+1 KUGEL)" );
				victim.NotifyDamageTaken( 100 );
				gm.BroadcastBurstFx( victim.WorldPosition + Vector3.Up * 44f, Color.Yellow, Color.Orange.WithAlpha( 0.5f ), 3.0f );
				gm.EliminatePlayer( victim, $"{actor.PlayerName} schaltet {victim.PlayerName} im Nahkampf aus! (+1 Kugel)" );
			}
		}
	}

	public void OnPlayerDisconnected( GameHubManager gm, List<HubPlayer> activePlayers ) { }
}

// =============================================================================
// 16. GUN-GAME-SPRINT (5 Waffenstufen per Eliminierung — Schneller Respawn!)
// =============================================================================
public sealed class GunGameSprintMode : IMinigameMode
{
	public MinigameId Id => MinigameId.GunGameSprint;

	private readonly Dictionary<Guid, TimeUntil> _respawns = new();

	public void OnRoundStart( GameHubManager gm, List<HubPlayer> activePlayers )
	{
		_respawns.Clear();
		gm.RoundTimer = 45f;
		foreach ( var p in activePlayers )
		{
			p.GunGameTier = 0;
			p.EquippedWeapon = WeaponCatalog.GunGameOrder[0];
			p.Health = 100;
			p.Ammo = 1;
			p.Eliminations = 0;
		}
		gm.LiveObjectiveText = "GUN-GAME-SPRINT · 5 WAFFENSTUFEN!";
		gm.LiveSubText = "Jeder Kill bringt die nächste Waffe — Wer schafft Stufe 5 zuerst?";
	}

	public void OnRoundTick( GameHubManager gm, List<HubPlayer> activePlayers, float dt )
	{
		foreach ( var kv in _respawns.ToList() )
		{
			if ( kv.Value > 0f ) continue;
			_respawns.Remove( kv.Key );
			var p = gm.GetAllPlayers().FirstOrDefault( x => x.GameObject.Id == kv.Key && x.WantsToPlay );
			if ( p.IsValid() )
			{
				p.Health = 100;
				p.Ammo = 1;
				p.IsInRound = true;
				p.IsSpectating = false;
				var sp = ArenaBuilder.Instance.GetSpawnTransform( Random.Shared.Int( 0, 11 ) );
				p.TeleportTo( sp.Position, sp.Rotation );
				gm.GrantSpawnProtection( p );
			}
		}

		var leader = gm.GetAllPlayers().Where( p => p.WantsToPlay ).OrderByDescending( p => p.GunGameTier ).ThenByDescending( p => p.RoundPoints ).FirstOrDefault();
		gm.LiveObjectiveText = $"GUN-GAME-SPRINT · {MathF.Max( 0f, gm.RoundTimer.Relative ):0.0}s";
		gm.LiveSubText = leader.IsValid()
			? $"Führung: {leader.PlayerName} (Stufe {leader.GunGameTier + 1}/5: {WeaponCatalog.Get( leader.EquippedWeapon ).Name})"
			: "Eliminiere Gegner für das nächste Waffen-Upgrade!";

		if ( gm.RoundTimer <= 0f )
			gm.FinishRound( leader, 220 );
	}

	public void OnPlayerAction( GameHubManager gm, HubPlayer actor, Vector3 aimDir, List<HubPlayer> activePlayers )
	{
		var spec = WeaponCatalog.Get( actor.EquippedWeapon );
		if ( spec.IsMelee )
		{
			gm.BroadcastWorldSfx( spec.SfxPath, actor.WorldPosition );
			gm.BroadcastEnergyRing( actor.WorldPosition + aimDir * 52f + Vector3.Up * 40f, spec.BeamColor, 3.6f );
			var victim = activePlayers
				.Where( p => p != actor && p.WorldPosition.Distance( actor.WorldPosition ) <= spec.Range )
				.OrderBy( p => p.WorldPosition.Distance( actor.WorldPosition ) )
				.FirstOrDefault();

			if ( victim.IsValid() && !PvpCombatHelper.IsProtectedFromAttack( gm, victim, attacker: actor ) )
			{
				victim.ApplyKnockback( aimDir.WithZ( 0f ).Normal * 420f + Vector3.Up * 180f );
				ApplyGunGameDamage( gm, actor, victim, 55 );
			}
			return;
		}

		var hit = PvpCombatHelper.FireWeaponRay( gm, actor, aimDir, spec, activePlayers );
		if ( hit.HitPlayer.IsValid() )
		{
			var dmg = spec.Id == WeaponId.PaintBlaster ? 40 : spec.Damage;
			ApplyGunGameDamage( gm, actor, hit.HitPlayer, dmg );
		}
	}

	private void ApplyGunGameDamage( GameHubManager gm, HubPlayer attacker, HubPlayer victim, int dmg )
	{
		victim.Health = Math.Max( 0, victim.Health - dmg );
		victim.NotifyDamageTaken( dmg );

		if ( victim.Health > 0 )
		{
			attacker.NotifyHitFeedback( 0, dmg, string.Empty );
			return;
		}

		attacker.Eliminations++;
		attacker.GunGameTier++;
		gm.AwardPoints( attacker, 100 );
		attacker.NotifyHitFeedback( 1, dmg, $"WAFFEN-UPGRADE! ({victim.PlayerName})" );
		gm.BroadcastBurstFx( victim.WorldPosition + Vector3.Up * 44f, Color.Cyan, Color.White.WithAlpha( 0.5f ), 3.0f, shake: false );

		victim.IsInRound = false;
		victim.IsSpectating = true;
		_respawns[victim.GameObject.Id] = 2.0f;

		if ( attacker.GunGameTier >= WeaponCatalog.GunGameOrder.Length )
		{
			gm.BroadcastUiSfx( HubAudioManager.SfxDiamond );
			gm.FinishRound( attacker, 280 );
			return;
		}

		attacker.EquippedWeapon = WeaponCatalog.GunGameOrder[attacker.GunGameTier];
		attacker.Ammo = 1;
		gm.BroadcastUiSfx( HubAudioManager.SfxCoin, 1.2f );
		gm.SetBanner( $"{attacker.PlayerName} -> Stufe {attacker.GunGameTier + 1}: {WeaponCatalog.Get( attacker.EquippedWeapon ).Name}!", 1.6f );
	}

	public void OnPlayerDisconnected( GameHubManager gm, List<HubPlayer> activePlayers ) { }
}

// =============================================================================
// 17. LASER-TAG ARENA (Schneller Neon-Shooter mit 2s Respawn!)
// =============================================================================
public sealed class LaserTagMode : IMinigameMode
{
	public MinigameId Id => MinigameId.LaserTag;

	private readonly Dictionary<Guid, TimeUntil> _respawns = new();

	public void OnRoundStart( GameHubManager gm, List<HubPlayer> activePlayers )
	{
		_respawns.Clear();
		gm.RoundTimer = 40f;
		foreach ( var p in activePlayers )
		{
			p.EquippedWeapon = WeaponId.LaserRifle;
			p.Health = 100;
			p.Eliminations = 0;
		}
		gm.LiveObjectiveText = "LASER-TAG ARENA · MEISTE ELIMINIERUNGEN GEWINNEN!";
		gm.LiveSubText = "LMB = Neon-Laser (35 Schaden) · RMB = Zoom · 2s Respawn!";
	}

	public void OnRoundTick( GameHubManager gm, List<HubPlayer> activePlayers, float dt )
	{
		foreach ( var kv in _respawns.ToList() )
		{
			if ( kv.Value > 0f ) continue;
			_respawns.Remove( kv.Key );
			var p = gm.GetAllPlayers().FirstOrDefault( x => x.GameObject.Id == kv.Key && x.WantsToPlay );
			if ( p.IsValid() )
			{
				p.Health = 100;
				p.IsInRound = true;
				p.IsSpectating = false;
				var sp = ArenaBuilder.Instance.GetSpawnTransform( Random.Shared.Int( 0, 11 ) );
				p.TeleportTo( sp.Position, sp.Rotation );
				gm.GrantSpawnProtection( p );
			}
		}

		var leader = gm.GetAllPlayers().Where( p => p.WantsToPlay ).OrderByDescending( p => p.Eliminations ).ThenByDescending( p => p.RoundPoints ).FirstOrDefault();
		gm.LiveObjectiveText = $"LASER-TAG · {MathF.Max( 0f, gm.RoundTimer.Relative ):0.0}s";
		gm.LiveSubText = leader.IsValid()
			? $"Führung: {leader.PlayerName} ({leader.Eliminations} Kills) · LMB = Laser · RMB = Zoom!"
			: "Tagge so viele Gegner wie möglich!";

		if ( gm.RoundTimer <= 0f )
			gm.FinishRound( leader, 220 );
	}

	public void OnPlayerAction( GameHubManager gm, HubPlayer actor, Vector3 aimDir, List<HubPlayer> activePlayers )
	{
		var spec = WeaponCatalog.Get( WeaponId.LaserRifle );
		var skinCol = CosmeticsCatalog.GetSkin( actor.EquippedSkinId ).PrimaryColor;
		var hit = PvpCombatHelper.FireWeaponRay( gm, actor, aimDir, spec, activePlayers, skinCol );

		if ( hit.HitPlayer.IsValid() )
		{
			hit.HitPlayer.Health = Math.Max( 0, hit.HitPlayer.Health - spec.Damage );
			hit.HitPlayer.NotifyDamageTaken( spec.Damage );
			gm.BroadcastPickupSparkle( hit.EndPos, skinCol, 6 );

			if ( hit.HitPlayer.Health <= 0 )
			{
				actor.Eliminations++;
				gm.AwardPoints( actor, 100 );
				actor.NotifyHitFeedback( 1, spec.Damage, $"GETAGGT: {hit.HitPlayer.PlayerName} (+100)" );
				gm.BroadcastUiSfx( HubAudioManager.SfxCoin, 1.15f );
				gm.BroadcastBurstFx( hit.EndPos, skinCol, Color.White.WithAlpha( 0.5f ), 3.0f, shake: false );
				hit.HitPlayer.IsInRound = false;
				hit.HitPlayer.IsSpectating = true;
				_respawns[hit.HitPlayer.GameObject.Id] = 2.0f;
				gm.SetBanner( $"{actor.PlayerName} taggt {hit.HitPlayer.PlayerName}! ({actor.Eliminations} Kills)", 1.3f );
			}
			else
			{
				actor.NotifyHitFeedback( 0, spec.Damage, string.Empty );
			}
		}
	}

	public void OnPlayerDisconnected( GameHubManager gm, List<HubPlayer> activePlayers ) { }
}

// =============================================================================
// 18. BUMPER-HAMMER-ARENA (Chaotische Nahkampf-Knockout-Arena!)
// =============================================================================
public sealed class BumperArenaMode : IMinigameMode
{
	public MinigameId Id => MinigameId.BumperArena;

	private readonly Dictionary<Guid, Guid> _lastAttacker = new();

	public void OnRoundStart( GameHubManager gm, List<HubPlayer> activePlayers )
	{
		_lastAttacker.Clear();
		gm.RoundTimer = 36f;
		foreach ( var p in activePlayers )
		{
			p.EquippedWeapon = WeaponId.BumperHammer;
			p.SpeedMultiplier = 1.12f;
		}
		gm.LiveObjectiveText = "BUMPER-HAMMER-ARENA · MEGA-KNOCKBACK!";
		gm.LiveSubText = "LMB = Hammer-Schockwelle! Schleudere alle von der Plattform!";
	}

	public void OnRoundTick( GameHubManager gm, List<HubPlayer> activePlayers, float dt )
	{
		foreach ( var p in activePlayers.ToList() )
		{
			if ( p.WorldPosition.z < ArenaBuilder.CurrentKillZ )
			{
				if ( _lastAttacker.TryGetValue( p.GameObject.Id, out var aid ) )
				{
					var att = activePlayers.FirstOrDefault( x => x.GameObject.Id == aid && x.IsInRound );
					if ( att.IsValid() )
					{
						gm.AwardPoints( att, 100 );
						att.NotifyHitFeedback( 1, 100, $"BONK-KO: {p.PlayerName} (+100)" );
						gm.BroadcastUiSfx( HubAudioManager.SfxCoin, 1.2f );
						gm.EliminatePlayer( p, $"BONK! {att.PlayerName} haut {p.PlayerName} raus! (+100)" );
						continue;
					}
				}
				gm.EliminatePlayer( p, $"{p.PlayerName} flog von der Arena!" );
			}
		}

		var alive = activePlayers.Where( p => p.IsInRound ).ToList();
		gm.LiveObjectiveText = $"BUMPER-ARENA · KÄMPFER: {alive.Count} · {MathF.Max( 0f, gm.RoundTimer.Relative ):0.0}s";
		gm.LiveSubText = "LMB = Mega-Hammer-Schockwelle!";

		if ( alive.Count <= 1 || gm.RoundTimer <= 0f )
		{
			var winner = alive.OrderBy( p => p.WorldPosition.WithZ( 0f ).Length ).FirstOrDefault();
			gm.FinishRound( winner, 250 );
		}
	}

	public void OnPlayerAction( GameHubManager gm, HubPlayer actor, Vector3 aimDir, List<HubPlayer> activePlayers )
	{
		var spec = WeaponCatalog.Get( WeaponId.BumperHammer );
		var fxPos = actor.WorldPosition + aimDir * 55f + Vector3.Up * 38f;
		gm.BroadcastWorldSfx( spec.SfxPath, fxPos );
		gm.BroadcastEnergyRing( fxPos, new Color( 0.98f, 0.28f, 0.68f, 1f ), 4.6f );

		foreach ( var target in activePlayers )
		{
			if ( target == actor ) continue;
			if ( target.WorldPosition.Distance( actor.WorldPosition ) <= 190f )
			{
				if ( PvpCombatHelper.IsProtectedFromAttack( gm, target, attacker: actor ) )
					continue;
				var push = (target.WorldPosition - actor.WorldPosition).WithZ( 0f );
				push = push.LengthSquared > 0.01f ? push.Normal : aimDir;
				target.ApplyKnockback( push * 920f + Vector3.Up * 300f );
				_lastAttacker[target.GameObject.Id] = actor.GameObject.Id;
				actor.NotifyHitFeedback( 0, 0, "BONK!" );
				target.NotifyDamageTaken( 20 );
				gm.BroadcastBurstFx( target.WorldPosition + Vector3.Up * 42f, new Color( 1f, 0.36f, 0.72f, 1f ), Color.White.WithAlpha( 0.5f ), 2.6f, shake: false );
			}
		}
	}

	public void OnPlayerDisconnected( GameHubManager gm, List<HubPlayer> activePlayers ) { }
}
