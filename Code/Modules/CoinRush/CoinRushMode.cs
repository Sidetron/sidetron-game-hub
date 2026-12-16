namespace SidetronGameHub;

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
