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

// =============================================================================
// 3. COLOR PANIC (Farb-Alarm)
// =============================================================================
public sealed class ColorPanicMode : IMinigameMode
{
	public MinigameId Id => MinigameId.ColorPanic;

	private int _wave;
	private float _seekDuration;

	public void OnRoundStart( GameHubManager gm, List<HubPlayer> activePlayers )
	{
		_wave = 0;
		_seekDuration = 4.2f;
		gm.RoundTimer = 45f;
		gm.PanicTilesDropped = false;
		StartNextWave( gm );
	}

	private void StartNextWave( GameHubManager gm )
	{
		_wave++;
		gm.PanicTilesDropped = false;
		gm.TargetColorIndex = Random.Shared.Int( 0, ArenaBuilder.PanicPalette.Length - 1 );
		_seekDuration = MathF.Max( 2.1f, 4.4f - (_wave - 1) * 0.28f );
		gm.PanicTimer = _seekDuration;

		// Restore all tiles on all clients
		var arena = ArenaBuilder.Instance;
		if ( arena.IsValid() )
		{
			for ( var i = 0; i < arena.DynamicTiles.Count; i++ )
				gm.BroadcastTileState( i, true, false );
		}

		var colorName = ArenaBuilder.PanicColorNames[gm.TargetColorIndex];
		gm.BroadcastUiSfx( HubAudioManager.SfxGreenLight, 1.05f );
		gm.SetBanner( $"WELLE {_wave}: LAUF AUF {colorName}!", 1.8f );
	}

	public void OnRoundTick( GameHubManager gm, List<HubPlayer> activePlayers, float dt )
	{
		var colorName = ArenaBuilder.PanicColorNames[gm.TargetColorIndex.Clamp( 0, ArenaBuilder.PanicColorNames.Length - 1 )];
		var rem = MathF.Max( 0f, gm.PanicTimer.Relative );

		if ( !gm.PanicTilesDropped )
		{
			gm.LiveObjectiveText = $"FARBE: {colorName} — {rem:0.0}s!";
			gm.LiveSubText = $"Welle {_wave} · Stelle dich auf ein {colorName}-Feld!";

			if ( gm.PanicTimer <= 0f )
			{
				gm.PanicTilesDropped = true;
				gm.PanicTimer = 2.2f;
				gm.BroadcastUiSfx( HubAudioManager.SfxRedLight, 1.1f );

				var arena = ArenaBuilder.Instance;
				if ( arena.IsValid() )
				{
					foreach ( var tile in arena.DynamicTiles )
					{
						if ( tile.ColorIndex != gm.TargetColorIndex )
							gm.BroadcastTileState( tile.Index, false, false );
					}
				}
			}
		}
		else
		{
			gm.LiveObjectiveText = $"NUR {colorName} BLEIBT! ({rem:0.0}s)";
			gm.LiveSubText = "Nicht herunterfallen!";

			if ( gm.PanicTimer <= 0f )
			{
				foreach ( var survivor in activePlayers )
					gm.AwardPoints( survivor, 40 );

				gm.BroadcastUiSfx( HubAudioManager.SfxCoin );
				StartNextWave( gm );
			}
		}

		// Eliminate players who fell into the void
		foreach ( var p in activePlayers.ToList() )
		{
			if ( p.WorldPosition.z < ArenaBuilder.CurrentKillZ )
				gm.EliminatePlayer( p, $"{p.PlayerName} stand auf der falschen Farbe!" );
		}

		var alive = activePlayers.Where( p => p.IsInRound ).ToList();
		if ( alive.Count <= 1 || gm.RoundTimer <= 0f )
		{
			gm.FinishRound( alive.FirstOrDefault(), 250 );
		}
	}

	public void OnPlayerAction( GameHubManager gm, HubPlayer actor, Vector3 aimDir, List<HubPlayer> activePlayers ) { }
	public void OnPlayerDisconnected( GameHubManager gm, List<HubPlayer> activePlayers ) { }
}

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
