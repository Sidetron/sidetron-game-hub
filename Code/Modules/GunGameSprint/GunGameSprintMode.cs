namespace SidetronGameHub;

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
