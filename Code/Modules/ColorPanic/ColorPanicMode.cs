namespace SidetronGameHub;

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
