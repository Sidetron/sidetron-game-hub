namespace SidetronGameHub;

// =============================================================================
// 2. FLOOR IS LAVA (Rising Lava Climb)
// =============================================================================
public sealed class FloorIsLavaMode : IMinigameMode
{
	public MinigameId Id => MinigameId.FloorIsLava;

	private TimeSince _pointTick;

	public void OnRoundStart( GameHubManager gm, List<HubPlayer> activePlayers )
	{
		gm.LavaHeight = -35f;
		gm.RoundTimer = 42f;
		_pointTick = 0f;
		gm.LiveObjectiveText = "KLETTERE NACH OBEN — LAVA STEIGT!";
		gm.LiveSubText = "Nutze die Jump Pads in den Ecken!";
	}

	public void OnRoundTick( GameHubManager gm, List<HubPlayer> activePlayers, float dt )
	{
		// Lava rises smoothly up to summit height (Z = 520)
		var riseSpeed = gm.LavaHeight < 120f ? 14f : (gm.LavaHeight < 340f ? 17f : 12f);
		gm.LavaHeight = MathF.Min( 530f, gm.LavaHeight + riseSpeed * dt );

		var heightMeters = MathF.Max( 0f, gm.LavaHeight / 40f );
		gm.LiveObjectiveText = $"LAVA-HÖHE: {heightMeters:0.0}m · ÜBERLEBENDE: {activePlayers.Count}";
		gm.LiveSubText = "Berühre die Lava nicht — Klettere auf den goldenen Gipfel!";

		if ( _pointTick >= 1.0f )
		{
			_pointTick = 0f;
			foreach ( var p in activePlayers )
			{
				if ( p.WorldPosition.z > 180f )
					gm.AwardPoints( p, 12 );
			}
		}

		foreach ( var p in activePlayers.ToList() )
		{
			if ( p.WorldPosition.z <= gm.LavaHeight + 4f )
			{
				gm.BroadcastWorldSfx( HubAudioManager.SfxExplosion, p.WorldPosition );
				gm.BroadcastBurstFx( p.WorldPosition + Vector3.Up * 20f, new Color( 1f, 0.35f, 0.05f, 1f ), new Color( 0.8f, 0.08f, 0f, 0.7f ), 3.4f );
				gm.EliminatePlayer( p, $"{p.PlayerName} ist in die Lava gefallen!" );
			}
		}

		var alive = activePlayers.Where( p => p.IsInRound ).ToList();
		if ( alive.Count <= 1 || gm.RoundTimer <= 0f )
		{
			var winner = alive.OrderByDescending( p => p.WorldPosition.z ).FirstOrDefault();
			gm.FinishRound( winner, 250 );
		}
	}

	public void OnPlayerAction( GameHubManager gm, HubPlayer actor, Vector3 aimDir, List<HubPlayer> activePlayers )
	{
		// Light tactical shove to contest top platforms!
		var target = activePlayers
			.Where( p => p != actor && p.WorldPosition.Distance( actor.WorldPosition ) <= 105f )
			.OrderBy( p => p.WorldPosition.Distance( actor.WorldPosition ) )
			.FirstOrDefault();

		if ( target.IsValid() )
		{
			var push = (target.WorldPosition - actor.WorldPosition).WithZ( 0f );
			push = push.LengthSquared > 0.01f ? push.Normal : aimDir;
			target.ApplyKnockback( push * 260f + Vector3.Up * 120f );
			gm.BroadcastWorldSfx( HubAudioManager.SfxShove, target.WorldPosition );
			gm.BroadcastEnergyRing( target.WorldPosition + Vector3.Up * 36f, new Color( 1f, 0.52f, 0.16f, 1f ), 3.0f );
		}
	}

	public void OnPlayerDisconnected( GameHubManager gm, List<HubPlayer> activePlayers ) { }
}
