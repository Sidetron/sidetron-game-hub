namespace SidetronGameHub;

// =============================================================================
// 4. TILE DROP (3-Layer Bröckel-Boden / Hex-Drop)
// =============================================================================
public sealed class TileDropMode : IMinigameMode
{
	public MinigameId Id => MinigameId.TileDrop;

	private TimeSince _pointTick;
	private TimeSince _gracePeriod;

	public void OnRoundStart( GameHubManager gm, List<HubPlayer> activePlayers )
	{
		gm.RoundTimer = 45f;
		_pointTick = 0f;
		_gracePeriod = 0f;

		var arena = ArenaBuilder.Instance;
		if ( arena.IsValid() )
		{
			foreach ( var tile in arena.DynamicTiles )
			{
				tile.IsActive = true;
				tile.IsCrumbling = false;
				gm.BroadcastTileState( tile.Index, true, false );
			}
		}

		gm.LiveObjectiveText = "BLEIB IN BEWEGUNG — BODEN BRÖCKELT!";
		gm.LiveSubText = "3 Ebenen über dem Abgrund — wer überlebt am längsten?";
	}

	public void OnRoundTick( GameHubManager gm, List<HubPlayer> activePlayers, float dt )
	{
		var arena = ArenaBuilder.Instance;
		if ( arena.IsValid() && _gracePeriod > 0.6f )
		{
			// Trigger crumbling on any tile a player stands on
			foreach ( var p in activePlayers )
			{
				foreach ( var tile in arena.DynamicTiles )
				{
					if ( !tile.IsActive || tile.IsCrumbling )
						continue;

					if ( MathF.Abs( p.WorldPosition.z - tile.Center.z ) > 42f )
						continue;

					if ( MathF.Abs( p.WorldPosition.x - tile.Center.x ) <= tile.HalfSize + 14f &&
						 MathF.Abs( p.WorldPosition.y - tile.Center.y ) <= tile.HalfSize + 14f )
					{
						tile.IsCrumbling = true;
						tile.CrumbleTimer = 0.55f;
						gm.BroadcastTileState( tile.Index, true, true );
					}
				}
			}

			// Drop crumbled tiles
			foreach ( var tile in arena.DynamicTiles )
			{
				if ( tile.IsActive && tile.IsCrumbling && tile.CrumbleTimer <= 0f )
				{
					tile.IsActive = false;
					tile.IsCrumbling = false;
					gm.BroadcastTileState( tile.Index, false, false );
				}
			}
		}

		if ( _pointTick >= 1.0f )
		{
			_pointTick = 0f;
			foreach ( var p in activePlayers )
				gm.AwardPoints( p, 15 );
		}

		foreach ( var p in activePlayers.ToList() )
		{
			if ( p.WorldPosition.z < ArenaBuilder.CurrentKillZ )
				gm.EliminatePlayer( p, $"{p.PlayerName} ist durchgebrochen!" );
		}

		var alive = activePlayers.Where( p => p.IsInRound ).ToList();
		gm.LiveObjectiveText = $"TILE DROP · ÜBERLEBENDE: {alive.Count}";
		gm.LiveSubText = "Felder verschwinden 0.5s nach dem Betreten!";

		if ( alive.Count <= 1 || gm.RoundTimer <= 0f )
		{
			var winner = alive.OrderByDescending( p => p.WorldPosition.z ).FirstOrDefault();
			gm.FinishRound( winner, 250 );
		}
	}

	public void OnPlayerAction( GameHubManager gm, HubPlayer actor, Vector3 aimDir, List<HubPlayer> activePlayers ) { }
	public void OnPlayerDisconnected( GameHubManager gm, List<HubPlayer> activePlayers ) { }
}
