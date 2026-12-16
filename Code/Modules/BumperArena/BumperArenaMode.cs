namespace SidetronGameHub;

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
