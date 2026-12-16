namespace SidetronGameHub;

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
