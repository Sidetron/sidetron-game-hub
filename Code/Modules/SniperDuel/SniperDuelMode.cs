namespace SidetronGameHub;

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
