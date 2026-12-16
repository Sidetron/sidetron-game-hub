namespace SidetronGameHub;

// =============================================================================
// 8. SUMO RING (Knockout Arena)
// =============================================================================
public sealed class SumoRingMode : IMinigameMode
{
	public MinigameId Id => MinigameId.SumoRing;

	private readonly Dictionary<Guid, Guid> _lastAttacker = new();

	public void OnRoundStart( GameHubManager gm, List<HubPlayer> activePlayers )
	{
		_lastAttacker.Clear();
		gm.RoundTimer = 38f;
		gm.LiveObjectiveText = "SUMO RING — STOSS ALLE VON DER PLATTFORM!";
		gm.LiveSubText = "Linksklick = Power-Schubser · Shift = Dash!";
	}

	public void OnRoundTick( GameHubManager gm, List<HubPlayer> activePlayers, float dt )
	{
		foreach ( var p in activePlayers.ToList() )
		{
			if ( p.WorldPosition.z < ArenaBuilder.CurrentKillZ )
			{
				if ( _lastAttacker.TryGetValue( p.GameObject.Id, out var attackerId ) )
				{
					var attacker = activePlayers.FirstOrDefault( a => a.GameObject.Id == attackerId && a.IsInRound );
					if ( attacker.IsValid() )
					{
						gm.AwardPoints( attacker, 90 );
						gm.BroadcastUiSfx( HubAudioManager.SfxCoin, 1.15f );
						gm.EliminatePlayer( p, $"{attacker.PlayerName} hat {p.PlayerName} rausgestoßen! (+90)" );
						continue;
					}
				}

				gm.EliminatePlayer( p, $"{p.PlayerName} ist vom Ring gefallen!" );
			}
		}

		var alive = activePlayers.Where( p => p.IsInRound ).ToList();
		gm.LiveObjectiveText = $"SUMO RING · KÄMPFER: {alive.Count}";
		gm.LiveSubText = "Linksklick = Power-Schubser! Bleib im Ring!";

		if ( alive.Count <= 1 || gm.RoundTimer <= 0f )
		{
			var winner = alive.OrderBy( p => p.WorldPosition.WithZ( 0f ).Length ).FirstOrDefault();
			gm.FinishRound( winner, 250 );
		}
	}

	public void OnPlayerAction( GameHubManager gm, HubPlayer actor, Vector3 aimDir, List<HubPlayer> activePlayers )
	{
		var hitAny = false;
		foreach ( var target in activePlayers )
		{
			if ( target == actor )
				continue;

			var dist = target.WorldPosition.Distance( actor.WorldPosition );
			if ( dist <= 145f )
			{
				var push = (target.WorldPosition - actor.WorldPosition).WithZ( 0f );
				push = push.LengthSquared > 0.01f ? push.Normal : aimDir;
				target.ApplyKnockback( push * 680f + Vector3.Up * 235f );
				_lastAttacker[target.GameObject.Id] = actor.GameObject.Id;
				hitAny = true;
			}
		}

		if ( hitAny )
		{
			var fxPos = actor.WorldPosition + aimDir * 55f + Vector3.Up * 42f;
			gm.BroadcastWorldSfx( HubAudioManager.SfxShove, fxPos );
			gm.BroadcastEnergyRing( fxPos, new Color( 0.98f, 0.28f, 0.62f, 1f ), 4.0f );
			gm.BroadcastBurstFx( fxPos, new Color( 0.98f, 0.3f, 0.62f, 1f ), Color.White.WithAlpha( 0.4f ), 2.2f, shake: false );
		}
	}

	public void OnPlayerDisconnected( GameHubManager gm, List<HubPlayer> activePlayers ) { }
}
