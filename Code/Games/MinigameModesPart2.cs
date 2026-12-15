namespace SidetronGameHub;

// =============================================================================
// 6. KING OF THE HILL (Wandernde Gold-Zone + Schubser)
// =============================================================================
public sealed class KingOfTheHillMode : IMinigameMode
{
	public MinigameId Id => MinigameId.KingOfTheHill;

	private TimeUntil _zoneMoveTimer;
	private TimeSince _scoreTick;
	private int _zoneIndex;
	private const float ZoneRadius = 155f;
	private readonly Dictionary<Guid, Guid> _lastShover = new();

	public void OnRoundStart( GameHubManager gm, List<HubPlayer> activePlayers )
	{
		_lastShover.Clear();
		gm.RoundTimer = 45f;
		_zoneIndex = 0;
		_zoneMoveTimer = 14f;
		_scoreTick = 0f;
		MoveZoneToIndex( gm, 0 );
	}

	private void MoveZoneToIndex( GameHubManager gm, int idx )
	{
		var arena = ArenaBuilder.Instance;
		if ( arena.IsValid() && arena.HillLocations.Count > 0 )
		{
			_zoneIndex = idx % arena.HillLocations.Count;
			gm.ObjectivePosition = arena.HillLocations[_zoneIndex];
		}
		else
		{
			gm.ObjectivePosition = new Vector3( 0, 0, 32 );
		}
	}

	public void OnRoundTick( GameHubManager gm, List<HubPlayer> activePlayers, float dt )
	{
		if ( _zoneMoveTimer <= 0f )
		{
			_zoneMoveTimer = 14f;
			var next = _zoneIndex + Random.Shared.Int( 1, 4 );
			MoveZoneToIndex( gm, next );
			gm.BroadcastUiSfx( HubAudioManager.SfxGreenLight, 1.1f );
			gm.BroadcastEnergyRing( gm.ObjectivePosition + Vector3.Up * 12f, new Color( 1f, 0.84f, 0.14f, 1f ), 5.0f );
			gm.SetBanner( "DIE GOLD-ZONE IST GEWANDERT!", 1.8f );
		}

		// Void kill check (especially important on open/custom maps or after shoves!)
		foreach ( var p in activePlayers.ToList() )
		{
			if ( p.WorldPosition.z < ArenaBuilder.CurrentKillZ )
			{
				if ( _lastShover.TryGetValue( p.GameObject.Id, out var shoverId ) )
				{
					var shover = activePlayers.FirstOrDefault( x => x.GameObject.Id == shoverId && x.IsInRound );
					if ( shover.IsValid() && shover != p )
					{
						gm.AwardPoints( shover, 80 );
						gm.BroadcastUiSfx( HubAudioManager.SfxCoin, 1.2f );
						gm.EliminatePlayer( p, $"{shover.PlayerName} schubst {p.PlayerName} ins Void! (+80)" );
						continue;
					}
				}
				gm.EliminatePlayer( p, $"{p.PlayerName} ist ins Void gestürzt!" );
			}
		}

		var alive = activePlayers.Where( p => p.IsInRound ).ToList();

		if ( _scoreTick >= 0.5f )
		{
			_scoreTick = 0f;
			foreach ( var p in alive )
			{
				var d = (p.WorldPosition - gm.ObjectivePosition).WithZ( 0f ).Length;
				if ( d <= ZoneRadius && MathF.Abs( p.WorldPosition.z - gm.ObjectivePosition.z ) < 80f )
				{
					gm.AwardPoints( p, 12 );
				}
			}
		}

		var leader = gm.GetAllPlayers().Where( p => p.WantsToPlay ).OrderByDescending( p => p.RoundPoints ).FirstOrDefault();
		gm.LiveObjectiveText = $"KING OF THE HILL · {MathF.Max( 0f, gm.RoundTimer.Relative ):0.0}s";
		gm.LiveSubText = leader.IsValid()
			? $"Führung: {leader.PlayerName} ({leader.RoundPoints} Pkt) · Linksklick = Schubser!"
			: "Halte die goldene Zone!";

		if ( alive.Count <= 1 || gm.RoundTimer <= 0f )
		{
			var winner = alive.Count == 1 && gm.RoundTimer > 0f
				? alive[0]
				: leader ?? alive.FirstOrDefault();
			gm.FinishRound( winner, 200 );
		}
	}

	public void OnPlayerAction( GameHubManager gm, HubPlayer actor, Vector3 aimDir, List<HubPlayer> activePlayers )
	{
		var target = activePlayers
			.Where( p => p != actor && p.WorldPosition.Distance( actor.WorldPosition ) <= 130f )
			.OrderBy( p => p.WorldPosition.Distance( actor.WorldPosition ) )
			.FirstOrDefault();

		if ( target.IsValid() )
		{
			var push = (target.WorldPosition - actor.WorldPosition).WithZ( 0f );
			push = push.LengthSquared > 0.01f ? push.Normal : aimDir;
			target.ApplyKnockback( push * 520f + Vector3.Up * 210f );
			_lastShover[target.GameObject.Id] = actor.GameObject.Id;
			gm.AwardPoints( actor, 10 );
			gm.BroadcastWorldSfx( HubAudioManager.SfxShove, target.WorldPosition );
			gm.BroadcastEnergyRing( target.WorldPosition + Vector3.Up * 40f, new Color( 1f, 0.84f, 0.16f, 1f ), 3.4f );
		}
	}

	public void OnPlayerDisconnected( GameHubManager gm, List<HubPlayer> activePlayers ) { }
}

// =============================================================================
// 7. CROWN CHASE (Kronen-Jagd / Keepaway)
// =============================================================================
public sealed class CrownChaseMode : IMinigameMode
{
	public MinigameId Id => MinigameId.CrownChase;

	private TimeSince _stealCooldown;
	private TimeSince _scoreTick;

	public void OnRoundStart( GameHubManager gm, List<HubPlayer> activePlayers )
	{
		gm.RoundTimer = 45f;
		gm.ObjectiveHolderId = Guid.Empty;
		gm.ObjectiveHolderName = string.Empty;
		gm.ObjectivePosition = new Vector3( 0, 0, 62 );
		_stealCooldown = 2f;
		_scoreTick = 0f;
		gm.SetBanner( "SCHNAPP DIR DIE KRONE IN DER MITTE!", 2.0f );
	}

	public void OnRoundTick( GameHubManager gm, List<HubPlayer> activePlayers, float dt )
	{
		var holder = activePlayers.FirstOrDefault( p => p.GameObject.Id == gm.ObjectiveHolderId );

		if ( !holder.IsValid() )
		{
			// Nobody has the crown — first player to touch the center pickup claims it
			gm.ObjectiveHolderId = Guid.Empty;
			gm.ObjectiveHolderName = string.Empty;

			var finder = activePlayers
				.Where( p => p.WorldPosition.Distance( gm.ObjectivePosition ) <= 95f )
				.OrderBy( p => p.WorldPosition.Distance( gm.ObjectivePosition ) )
				.FirstOrDefault();

			if ( finder.IsValid() )
			{
				GiveCrown( gm, null, finder );
				holder = finder;
			}
		}
		else
		{
			gm.ObjectivePosition = holder.WorldPosition;

			// Award points every 0.5s while holding crown
			if ( _scoreTick >= 0.5f )
			{
				_scoreTick = 0f;
				gm.AwardPoints( holder, 10 );
			}

			// Automatic touch steal
			if ( _stealCooldown >= 1.0f )
			{
				var thief = activePlayers
					.Where( p => p != holder && p.WorldPosition.Distance( holder.WorldPosition ) <= 88f )
					.OrderBy( p => p.WorldPosition.Distance( holder.WorldPosition ) )
					.FirstOrDefault();

				if ( thief.IsValid() )
				{
					GiveCrown( gm, holder, thief );
					holder = thief;
				}
			}
		}

		gm.LiveObjectiveText = holder.IsValid()
			? $"KRONE BEI: {holder.PlayerName} · {MathF.Max( 0f, gm.RoundTimer.Relative ):0.0}s"
			: $"KRONE FREI IN DER MITTE! · {MathF.Max( 0f, gm.RoundTimer.Relative ):0.0}s";
		gm.LiveSubText = "Halte die Krone für laufende Punkte — Linksklick klaut sie!";

		if ( gm.RoundTimer <= 0f )
		{
			var winner = activePlayers.OrderByDescending( p => p.RoundPoints ).FirstOrDefault();
			gm.FinishRound( winner, 200 );
		}
	}

	public void OnPlayerAction( GameHubManager gm, HubPlayer actor, Vector3 aimDir, List<HubPlayer> activePlayers )
	{
		if ( _stealCooldown < 1.0f || actor.HasCrown )
			return;

		var holder = activePlayers.FirstOrDefault( p => p.GameObject.Id == gm.ObjectiveHolderId );
		if ( holder.IsValid() && holder.WorldPosition.Distance( actor.WorldPosition ) <= 135f )
		{
			GiveCrown( gm, holder, actor );
		}
	}

	public void OnPlayerDisconnected( GameHubManager gm, List<HubPlayer> activePlayers )
	{
		if ( activePlayers.All( p => p.GameObject.Id != gm.ObjectiveHolderId ) )
		{
			gm.ObjectiveHolderId = Guid.Empty;
			gm.ObjectivePosition = new Vector3( 0, 0, 62 );
		}
	}

	private void GiveCrown( GameHubManager gm, HubPlayer previous, HubPlayer next )
	{
		if ( previous.IsValid() )
		{
			previous.HasCrown = false;
			previous.SpeedMultiplier = 1.0f;
			var away = (previous.WorldPosition - next.WorldPosition).WithZ( 0f );
			away = away.LengthSquared > 0.01f ? away.Normal : Vector3.Backward;
			previous.ApplyKnockback( away * 320f + Vector3.Up * 140f );
		}

		next.HasCrown = true;
		next.SpeedMultiplier = 0.94f; // Slightly slower so chasers can catch up!
		gm.ObjectiveHolderId = next.GameObject.Id;
		gm.ObjectiveHolderName = next.PlayerName;
		_stealCooldown = 0f;
		gm.AwardPoints( next, 35 );
		gm.BroadcastUiSfx( HubAudioManager.SfxDiamond, 1.05f );
		gm.BroadcastPickupSparkle( next.WorldPosition + Vector3.Up * 78f, new Color( 1f, 0.88f, 0.16f, 1f ), 14 );
		gm.BroadcastEnergyRing( next.WorldPosition + Vector3.Up * 42f, new Color( 1f, 0.86f, 0.16f, 1f ), 3.8f );
		gm.SetBanner( $"{next.PlayerName} HAT DIE KRONE!", 1.8f );
	}
}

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

// =============================================================================
// 9. COIN RUSH (Münz-Fieber)
// =============================================================================
public sealed class CoinRushMode : IMinigameMode
{
	public MinigameId Id => MinigameId.CoinRush;

	private readonly Dictionary<int, TimeUntil> _respawnTimers = new();

	public void OnRoundStart( GameHubManager gm, List<HubPlayer> activePlayers )
	{
		_respawnTimers.Clear();
		gm.RoundTimer = 45f;

		var arena = ArenaBuilder.Instance;
		if ( arena.IsValid() )
		{
			foreach ( var slot in arena.CoinSlots )
			{
				gm.BroadcastCoinSlot( slot.Index, true );
			}
		}

		gm.LiveObjectiveText = "MÜNZ-FIEBER — SAMMLE GOLD (+25) & DIAMANTEN (+100)!";
		gm.LiveSubText = "Nutze Jump Pads für die erhöhten Diamanten!";
	}

	public void OnRoundTick( GameHubManager gm, List<HubPlayer> activePlayers, float dt )
	{
		var arena = ArenaBuilder.Instance;
		if ( arena.IsValid() )
		{
			// Respawn collected coins
			foreach ( var kv in _respawnTimers.ToList() )
			{
				if ( kv.Value <= 0f )
				{
					_respawnTimers.Remove( kv.Key );
					gm.BroadcastCoinSlot( kv.Key, true );
				}
			}

			// Collect check
			foreach ( var slot in arena.CoinSlots )
			{
				if ( !slot.IsAvailable )
					continue;

				foreach ( var p in activePlayers )
				{
					if ( p.WorldPosition.Distance( slot.Position + Vector3.Up * 24f ) <= 72f )
					{
						var pts = slot.IsDiamond ? 100 : 25;
						gm.AwardPoints( p, pts );
						gm.BroadcastCoinSlot( slot.Index, false );
						_respawnTimers[slot.Index] = slot.IsDiamond ? 9.0f : 4.5f;

						if ( slot.IsDiamond )
						{
							gm.BroadcastUiSfx( HubAudioManager.SfxDiamond );
							gm.BroadcastPickupSparkle( slot.Position + Vector3.Up * 34f, new Color( 0.18f, 0.94f, 1f, 1f ), 14 );
							gm.BroadcastEnergyRing( slot.Position + Vector3.Up * 28f, new Color( 0.18f, 0.92f, 1f, 1f ), 3.6f );
							gm.SetBanner( $"{p.PlayerName} schnappt einen DIAMANTEN (+100)!", 1.4f );
						}
						else
						{
							gm.BroadcastWorldSfx( HubAudioManager.SfxCoin, slot.Position + Vector3.Up * 30f );
							gm.BroadcastPickupSparkle( slot.Position + Vector3.Up * 30f, new Color( 1f, 0.86f, 0.14f, 1f ), 8 );
						}
						break;
					}
				}
			}
		}

		var leader = activePlayers.OrderByDescending( p => p.RoundPoints ).FirstOrDefault();
		gm.LiveObjectiveText = $"MÜNZ-FIEBER · {MathF.Max( 0f, gm.RoundTimer.Relative ):0.0}s";
		gm.LiveSubText = leader.IsValid()
			? $"Führung: {leader.PlayerName} ({leader.RoundPoints} Pkt) · Gold +25 / Diamant +100"
			: "Sammle so viele Schätze wie möglich!";

		if ( gm.RoundTimer <= 0f )
		{
			gm.FinishRound( leader, 180 );
		}
	}

	public void OnPlayerAction( GameHubManager gm, HubPlayer actor, Vector3 aimDir, List<HubPlayer> activePlayers ) { }
	public void OnPlayerDisconnected( GameHubManager gm, List<HubPlayer> activePlayers ) { }
}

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
