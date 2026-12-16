namespace SidetronGameHub;

// =============================================================================
// 12. SPLAT / PAINT-ARENA (Boden einfärben mit Paint-Blaster & Laufen!)
// =============================================================================
public sealed class SplatPaintMode : IMinigameMode
{
	public MinigameId Id => MinigameId.SplatPaint;

	private readonly Dictionary<Guid, int> _tileCounts = new();

	public void OnRoundStart( GameHubManager gm, List<HubPlayer> activePlayers )
	{
		_tileCounts.Clear();
		gm.RoundTimer = 35f;

		foreach ( var p in activePlayers )
		{
			p.EquippedWeapon = WeaponId.PaintBlaster;
			p.Health = 100;
		}

		gm.LiveObjectiveText = "SPLAT / PAINT-ARENA · FÄRBE DIE MEISTEN FELDER!";
		gm.LiveSubText = "LMB = Paint-Blaster · Laufen färbt ebenfalls den Boden!";
	}

	public void OnRoundTick( GameHubManager gm, List<HubPlayer> activePlayers, float dt )
	{
		var arena = ArenaBuilder.Instance;
		if ( arena.IsValid() )
		{
			// Painting by running over tiles!
			foreach ( var p in activePlayers )
			{
				var skinCol = CosmeticsCatalog.GetSkin( p.EquippedSkinId ).PrimaryColor;
				foreach ( var tile in arena.DynamicTiles )
				{
					if ( !tile.IsActive || tile.OwnerPlayerId == p.GameObject.Id )
						continue;

					if ( MathF.Abs( p.WorldPosition.x - tile.Center.x ) <= tile.HalfSize &&
						 MathF.Abs( p.WorldPosition.y - tile.Center.y ) <= tile.HalfSize )
					{
						PaintTileForPlayer( gm, tile, p, skinCol );
						break;
					}
				}
			}

			// Tally painted tile counts
			_tileCounts.Clear();
			foreach ( var tile in arena.DynamicTiles )
			{
				if ( tile.OwnerPlayerId != Guid.Empty )
					_tileCounts[tile.OwnerPlayerId] = _tileCounts.GetValueOrDefault( tile.OwnerPlayerId ) + 1;
			}
		}

		HubPlayer leader = null;
		var leaderCount = 0;
		foreach ( var p in activePlayers )
		{
			var c = _tileCounts.GetValueOrDefault( p.GameObject.Id );
			if ( c > leaderCount )
			{
				leaderCount = c;
				leader = p;
			}
		}

		gm.LiveObjectiveText = $"PAINT-ARENA · {MathF.Max( 0f, gm.RoundTimer.Relative ):0.0}s";
		gm.LiveSubText = leader.IsValid()
			? $"Führung: {leader.PlayerName} ({leaderCount} Felder) · LMB = Paint-Blaster!"
			: "Färbe so viele Felder wie möglich in deiner Farbe!";

		if ( gm.RoundTimer <= 0f )
		{
			// Award points proportional to final painted territory!
			foreach ( var p in activePlayers )
			{
				var owned = _tileCounts.GetValueOrDefault( p.GameObject.Id );
				if ( owned > 0 )
					gm.AwardPoints( p, owned * 8 );
			}
			gm.FinishRound( leader, 220 );
		}
	}

	public void OnPlayerAction( GameHubManager gm, HubPlayer actor, Vector3 aimDir, List<HubPlayer> activePlayers )
	{
		var skinCol = CosmeticsCatalog.GetSkin( actor.EquippedSkinId ).PrimaryColor;
		var spec = WeaponCatalog.Get( WeaponId.PaintBlaster );
		var hit = PvpCombatHelper.FireWeaponRay( gm, actor, aimDir, spec, activePlayers, skinCol );

		if ( hit.HitPlayer.IsValid() )
		{
			var push = aimDir.WithZ( 0f ).Normal;
			hit.HitPlayer.ApplyKnockback( push * 320f + Vector3.Up * 120f );
			gm.AwardPoints( actor, 15 );
			actor.NotifyHitFeedback( 0, 15, "+15 FARBTREFFER" );
			hit.HitPlayer.NotifyDamageTaken( 15 );
		}

		// Splash paint onto all tiles within splash radius of impact point!
		var arena = ArenaBuilder.Instance;
		if ( arena.IsValid() )
		{
			foreach ( var tile in arena.DynamicTiles )
			{
				if ( !tile.IsActive ) continue;
				if ( tile.Center.WithZ( 0f ).Distance( hit.EndPos.WithZ( 0f ) ) <= 175f )
				{
					PaintTileForPlayer( gm, tile, actor, skinCol );
				}
			}
		}

		gm.BroadcastPickupSparkle( hit.EndPos + Vector3.Up * 14f, skinCol, 6 );
	}

	private void PaintTileForPlayer( GameHubManager gm, ArenaTile tile, HubPlayer owner, Color col )
	{
		if ( tile.OwnerPlayerId == owner.GameObject.Id ) return;
		tile.OwnerPlayerId = owner.GameObject.Id;
		gm.BroadcastTilePaint( tile.Index, col, owner.GameObject.Id );
	}

	public void OnPlayerDisconnected( GameHubManager gm, List<HubPlayer> activePlayers ) { }
}
