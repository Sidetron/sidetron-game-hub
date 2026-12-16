namespace SidetronGameHub;

// =============================================================================
// 5. RED LIGHT, GREEN LIGHT (Ampelspiel)
// =============================================================================
public sealed class RedLightGreenLightMode : IMinigameMode
{
	public MinigameId Id => MinigameId.RedLightGreenLight;

	private int _finishOrder;
	private HubPlayer _firstFinisher;
	private TimeSince _redGrace;

	public void OnRoundStart( GameHubManager gm, List<HubPlayer> activePlayers )
	{
		_finishOrder = 0;
		_firstFinisher = null;
		gm.RoundTimer = 42f;
		gm.TrafficLightState = 0; // Green
		gm.TrafficLightTimer = Random.Shared.Float( 2.8f, 4.4f );
		gm.SetBanner( "GRÜNES LICHT — RENN LOS!", 1.8f );
	}

	public void OnRoundTick( GameHubManager gm, List<HubPlayer> activePlayers, float dt )
	{
		// Cycle Green (0) -> Yellow (1) -> Red (2) -> Green (0)
		if ( gm.TrafficLightTimer <= 0f )
		{
			if ( gm.TrafficLightState == 0 )
			{
				gm.TrafficLightState = 1;
				gm.TrafficLightTimer = 0.7f;
				gm.SetBanner( "ACHTUNG — GELB!", 0.7f );
			}
			else if ( gm.TrafficLightState == 1 )
			{
				gm.TrafficLightState = 2;
				gm.TrafficLightTimer = Random.Shared.Float( 2.0f, 3.2f );
				_redGrace = 0f;
				gm.SetBanner( "ROTES LICHT — NICHT BEWEGEN!", 1.5f );
			}
			else
			{
				gm.TrafficLightState = 0;
				gm.TrafficLightTimer = Random.Shared.Float( 2.4f, 4.2f );
				gm.SetBanner( "GRÜNES LICHT!", 1.2f );
			}
		}

		gm.LiveObjectiveText = gm.TrafficLightState switch
		{
			1 => "GELB — SOFORT BREMSEN!",
			2 => "ROTES LICHT — EINFRIEREN!",
			_ => "GRÜNES LICHT — SPRINT ZUM ZIEL!"
		};
		gm.LiveSubText = $"Restzeit: {MathF.Max( 0f, gm.RoundTimer.Relative ):0.0}s · Goldene Linie bei X+ erreichen";

		foreach ( var p in activePlayers.ToList() )
		{
			if ( p.HasFinishedRace )
				continue;

			// Crossed golden finish line!
			if ( p.WorldPosition.x >= 910f )
			{
				p.HasFinishedRace = true;
				_finishOrder++;
				var bonus = _finishOrder switch
				{
					1 => 300,
					2 => 200,
					3 => 130,
					_ => 80
				};
				gm.AwardPoints( p, bonus );
				gm.BroadcastUiSfx( HubAudioManager.SfxDiamond );
				gm.BroadcastConfetti( p.WorldPosition + Vector3.Up * 75f, 18 );
				if ( _firstFinisher is null )
					_firstFinisher = p;
				gm.SetBanner( $"PLATZ {_finishOrder}: {p.PlayerName} (+{bonus} Pkt)!", 2.0f );
				continue;
			}

			// Movement check during Red Light (with 0.25s network latency grace)
			if ( gm.TrafficLightState == 2 && _redGrace > 0.25f )
			{
				if ( p.SyncVelocity.WithZ( 0f ).Length > 48f )
				{
					gm.BroadcastWorldSfx( HubAudioManager.SfxExplosion, p.WorldPosition );
					gm.BroadcastBurstFx( p.WorldPosition + Vector3.Up * 44f, Color.Red, new Color( 0.8f, 0.05f, 0.05f, 0.7f ), 3.2f );
					gm.EliminatePlayer( p, $"{p.PlayerName} hat sich bei ROT bewegt!" );
				}
			}
		}

		var runnersLeft = activePlayers.Where( p => p.IsInRound && !p.HasFinishedRace ).ToList();
		if ( runnersLeft.Count == 0 || gm.RoundTimer <= 0f )
		{
			var winner = _firstFinisher ?? activePlayers.Where( p => p.IsInRound ).OrderByDescending( p => p.WorldPosition.x ).FirstOrDefault();
			gm.FinishRound( winner, _firstFinisher is not null ? 50 : 180 );
		}
	}

	public void OnPlayerAction( GameHubManager gm, HubPlayer actor, Vector3 aimDir, List<HubPlayer> activePlayers ) { }
	public void OnPlayerDisconnected( GameHubManager gm, List<HubPlayer> activePlayers ) { }
}
