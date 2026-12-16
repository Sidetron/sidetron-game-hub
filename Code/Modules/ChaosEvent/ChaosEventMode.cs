namespace SidetronGameHub;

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
