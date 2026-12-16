namespace SidetronGameHub;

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
