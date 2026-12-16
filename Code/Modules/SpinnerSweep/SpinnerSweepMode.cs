namespace SidetronGameHub;

// =============================================================================
// 10. SPINNER SWEEP (Laser-Karussell)
// =============================================================================
public sealed class SpinnerSweepMode : IMinigameMode
{
	public MinigameId Id => MinigameId.SpinnerSweep;

	private TimeSince _pointTick;
	private readonly Dictionary<Guid, TimeSince> _hitCooldowns = new();

	public void OnRoundStart( GameHubManager gm, List<HubPlayer> activePlayers )
	{
		_hitCooldowns.Clear();
		_pointTick = 0f;
		gm.RoundTimer = 42f;
		gm.SpinnerAngle = 0f;
		gm.SpinnerSpeed = 72f; // degrees per second, ramps up quickly!
		gm.LiveObjectiveText = "LASER-KARUSSELL — SPRING ÜBER DEN BALKEN!";
		gm.LiveSubText = "Wird immer schneller — nicht heruntergestoßen werden!";
	}

	public void OnRoundTick( GameHubManager gm, List<HubPlayer> activePlayers, float dt )
	{
		// Ramp up speed smoothly
		gm.SpinnerSpeed = MathF.Min( 185f, gm.SpinnerSpeed + 4.2f * dt );
		gm.SpinnerAngle = (gm.SpinnerAngle + gm.SpinnerSpeed * dt) % 360f;

		if ( _pointTick >= 1.5f )
		{
			_pointTick = 0f;
			foreach ( var p in activePlayers )
				gm.AwardPoints( p, 15 );
		}

		// Check collision against low primary beam (+ secondary counter-rotating beam at high speed)
		CheckBeamHits( gm, activePlayers, gm.SpinnerAngle, 1f );
		if ( gm.SpinnerSpeed >= 105f )
		{
			var secondAngle = (-gm.SpinnerAngle * 0.72f + 90f) % 360f;
			CheckBeamHits( gm, activePlayers, secondAngle, -1f );
		}

		foreach ( var p in activePlayers.ToList() )
		{
			if ( p.WorldPosition.z < ArenaBuilder.CurrentKillZ )
				gm.EliminatePlayer( p, $"{p.PlayerName} wurde vom Laser erwischt!" );
		}

		var alive = activePlayers.Where( p => p.IsInRound ).ToList();
		var speedLabel = gm.SpinnerSpeed >= 105f ? "DOPPEL-LASER!" : $"TEMPO: {(int)gm.SpinnerSpeed}°/s";
		gm.LiveObjectiveText = $"LASER-KARUSSELL · {speedLabel} · LEBEND: {alive.Count}";
		gm.LiveSubText = "Springe rechtzeitig mit LEERTASTE über die Laser-Balken!";

		if ( alive.Count <= 1 || gm.RoundTimer <= 0f )
		{
			gm.FinishRound( alive.FirstOrDefault(), 250 );
		}
	}

	private void CheckBeamHits( GameHubManager gm, List<HubPlayer> activePlayers, float beamAngleDeg, float spinSign )
	{
		var rad = beamAngleDeg * (MathF.PI / 180f);
		var beamDir = new Vector3( MathF.Cos( rad ), MathF.Sin( rad ), 0f );
		var sweepDir = new Vector3( -beamDir.y, beamDir.x, 0f ) * spinSign;

		foreach ( var p in activePlayers )
		{
			// Players who jumped above Z = 44 safely clear the low sweeper beam!
			if ( p.WorldPosition.z > 44f || p.WorldPosition.z < -20f )
				continue;

			var flat = p.WorldPosition.WithZ( 0f );
			var distFromCenter = flat.Length;
			if ( distFromCenter < 65f || distFromCenter > 630f )
				continue;

			// Distance from point to infinite line through origin along beamDir
			var perpDist = MathF.Abs( flat.x * beamDir.y - flat.y * beamDir.x );
			if ( perpDist > 34f )
				continue;

			if ( _hitCooldowns.TryGetValue( p.GameObject.Id, out var since ) && since < 0.65f )
				continue;

			_hitCooldowns[p.GameObject.Id] = 0f;
			var outward = flat.Normal;
			var blast = (sweepDir * 0.65f + outward * 0.75f).Normal * 640f + Vector3.Up * 250f;
			p.ApplyKnockback( blast );
			gm.BroadcastWorldSfx( HubAudioManager.SfxShove, p.WorldPosition, 1.15f );
			gm.BroadcastEnergyRing( p.WorldPosition + Vector3.Up * 28f, Color.Red, 3.6f );
			gm.BroadcastBurstFx( p.WorldPosition + Vector3.Up * 28f, Color.Red, new Color( 1f, 0.5f, 0.1f, 0.6f ), 2.0f, shake: false );
		}
	}

	public void OnPlayerAction( GameHubManager gm, HubPlayer actor, Vector3 aimDir, List<HubPlayer> activePlayers ) { }
	public void OnPlayerDisconnected( GameHubManager gm, List<HubPlayer> activePlayers ) { }
}
