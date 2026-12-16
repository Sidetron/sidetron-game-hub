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
