namespace SidetronGameHub;

// =============================================================================
// 1. BOMB TAG (Hot Potato)
// =============================================================================
public sealed class BombTagMode : IMinigameMode
{
	public MinigameId Id => MinigameId.BombTag;

	private TimeSince _lastTagTime;
	private const float TagRange = 95f;
	private const float TagCooldown = 0.85f;

	public void OnRoundStart( GameHubManager gm, List<HubPlayer> activePlayers )
	{
		gm.CurrentFuseDuration = 13.0f;
		gm.RoundTimer = 45f;
		_lastTagTime = 1f;
		AssignBombToRandom( gm, activePlayers );
	}

	public void OnRoundTick( GameHubManager gm, List<HubPlayer> activePlayers, float dt )
	{
		if ( activePlayers.Count <= 1 )
		{
			gm.FinishRound( activePlayers.FirstOrDefault(), 250 );
			return;
		}

		var holder = activePlayers.FirstOrDefault( p => p.GameObject.Id == gm.ObjectiveHolderId );
		if ( !holder.IsValid() )
		{
			AssignBombToRandom( gm, activePlayers );
			return;
		}

		// Automatic body-contact tag check
		if ( _lastTagTime >= TagCooldown )
		{
			var target = activePlayers
				.Where( p => p != holder && p.WorldPosition.Distance( holder.WorldPosition ) <= TagRange )
				.OrderBy( p => p.WorldPosition.Distance( holder.WorldPosition ) )
				.FirstOrDefault();

			if ( target.IsValid() )
			{
				PassBomb( gm, holder, target );
				return;
			}
		}

		gm.LiveObjectiveText = $"BOMBE BEI: {holder.PlayerName} ({MathF.Max( 0f, gm.BombTimer.Relative ):0.0}s)";
		gm.LiveSubText = "Berühre oder drücke Linksklick zum Abklatschen!";

		if ( gm.BombTimer <= 0f )
		{
			var pos = holder.WorldPosition + Vector3.Up * 48f;
			gm.BroadcastWorldSfx( HubAudioManager.SfxExplosion, pos );
			gm.BroadcastBurstFx( pos, new Color( 1f, 0.72f, 0.14f, 1f ), new Color( 1f, 0.2f, 0.04f, 0.8f ), 5.5f );
			gm.EliminatePlayer( holder, $"BOOM! {holder.PlayerName} ist raus!" );

			var remaining = activePlayers.Where( p => p != holder && p.IsInRound ).ToList();
			foreach ( var survivor in remaining )
				gm.AwardPoints( survivor, 40 );

			if ( remaining.Count <= 1 )
			{
				gm.FinishRound( remaining.FirstOrDefault(), 250 );
				return;
			}

			gm.CurrentFuseDuration = MathF.Max( 7.5f, gm.CurrentFuseDuration - 2.0f );
			AssignBombToRandom( gm, remaining );
		}
	}

	public void OnPlayerAction( GameHubManager gm, HubPlayer actor, Vector3 aimDir, List<HubPlayer> activePlayers )
	{
		if ( !actor.HasBomb || _lastTagTime < TagCooldown )
			return;

		var target = activePlayers
			.Where( p => p != actor && p.WorldPosition.Distance( actor.WorldPosition ) <= TagRange + 35f )
			.OrderBy( p => p.WorldPosition.Distance( actor.WorldPosition ) )
			.FirstOrDefault();

		if ( target.IsValid() )
			PassBomb( gm, actor, target );
	}

	public void OnPlayerDisconnected( GameHubManager gm, List<HubPlayer> activePlayers )
	{
		if ( activePlayers.All( p => p.GameObject.Id != gm.ObjectiveHolderId ) && activePlayers.Count > 1 )
			AssignBombToRandom( gm, activePlayers );
	}

	private void AssignBombToRandom( GameHubManager gm, List<HubPlayer> activePlayers )
	{
		foreach ( var p in gm.GetAllPlayers() )
		{
			p.HasBomb = false;
			p.SpeedMultiplier = 1.0f;
		}

		var chosen = Random.Shared.FromList( activePlayers );
		if ( !chosen.IsValid() ) return;

		chosen.HasBomb = true;
		chosen.SpeedMultiplier = 1.24f;
		gm.ObjectiveHolderId = chosen.GameObject.Id;
		gm.ObjectiveHolderName = chosen.PlayerName;
		gm.BombTimer = gm.CurrentFuseDuration;
		_lastTagTime = 0f;
		gm.BroadcastWorldSfx( HubAudioManager.SfxBombPass, chosen.WorldPosition );
		gm.BroadcastEnergyRing( chosen.WorldPosition + Vector3.Up * 36f, new Color( 1f, 0.35f, 0.1f, 1f ), 3.8f );
		gm.SetBanner( $"{chosen.PlayerName} HAT DIE BOMBE!", 2.0f );
	}

	private void PassBomb( GameHubManager gm, HubPlayer from, HubPlayer to )
	{
		from.HasBomb = false;
		from.SpeedMultiplier = 1.0f;
		gm.AwardPoints( from, 50 );

		to.HasBomb = true;
		to.SpeedMultiplier = 1.24f;
		gm.ObjectiveHolderId = to.GameObject.Id;
		gm.ObjectiveHolderName = to.PlayerName;
		_lastTagTime = 0f;

		if ( gm.BombTimer.Relative < 1.25f )
			gm.BombTimer = 1.25f;

		var dir = (to.WorldPosition - from.WorldPosition).WithZ( 0f );
		dir = dir.LengthSquared > 0.01f ? dir.Normal : Vector3.Forward;
		to.ApplyKnockback( dir * 280f + Vector3.Up * 140f );
		from.ApplyKnockback( -dir * 160f + Vector3.Up * 85f );

		gm.BroadcastWorldSfx( HubAudioManager.SfxBombPass, to.WorldPosition );
		gm.BroadcastEnergyRing( to.WorldPosition + Vector3.Up * 38f, new Color( 1f, 0.48f, 0.1f, 1f ), 3.5f );
		gm.SetBanner( $"{from.PlayerName} -> {to.PlayerName}!", 1.5f );
	}
}
