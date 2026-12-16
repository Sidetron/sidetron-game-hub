namespace SidetronGameHub;

// =============================================================================
// 14. SHRINKING LMS (Last Man Standing auf schrumpfender Fläche!)
// =============================================================================
public sealed class ShrinkingLMSMode : IMinigameMode
{
	public MinigameId Id => MinigameId.ShrinkingLMS;

	private int _shrinkStage; // 0 = all intact, 1 = outer warning, 2 = outer gone, 3 = mid warning, 4 = mid gone
	private TimeUntil _stageTimer;
	private readonly Dictionary<Guid, Guid> _lastAttacker = new();

	public void OnRoundStart( GameHubManager gm, List<HubPlayer> activePlayers )
	{
		_shrinkStage = 0;
		_stageTimer = 5.5f;
		_lastAttacker.Clear();
		gm.RoundTimer = 40f;

		foreach ( var p in activePlayers )
		{
			p.EquippedWeapon = WeaponId.BumperHammer;
			p.Health = 100;
		}

		var arena = ArenaBuilder.Instance;
		if ( arena.IsValid() )
		{
			foreach ( var t in arena.DynamicTiles )
				gm.BroadcastTileState( t.Index, true, false );
		}

		gm.LiveObjectiveText = "SCHRUMPF-ARENA LMS · BLEIB IN DER MITTE!";
		gm.LiveSubText = "Äußere Ringe brechen weg — LMB = Bumper-Hammer-Schubser!";
	}

	public void OnRoundTick( GameHubManager gm, List<HubPlayer> activePlayers, float dt )
	{
		if ( _stageTimer <= 0f && _shrinkStage < 4 )
		{
			_shrinkStage++;
			var arena = ArenaBuilder.Instance;
			if ( _shrinkStage == 1 )
			{
				_stageTimer = 2.6f;
				SetRingState( gm, arena, ringTier: 2, active: true, crumbling: true );
				gm.BroadcastUiSfx( HubAudioManager.SfxRedLight, 1.05f );
				gm.SetBanner( "ACHTUNG: ÄUSSERER RING BRICHT WEG!", 2.2f );
			}
			else if ( _shrinkStage == 2 )
			{
				_stageTimer = 6.5f;
				SetRingState( gm, arena, ringTier: 2, active: false, crumbling: false );
				gm.BroadcastUiSfx( HubAudioManager.SfxExplosion, 0.9f );
			}
			else if ( _shrinkStage == 3 )
			{
				_stageTimer = 2.8f;
				SetRingState( gm, arena, ringTier: 1, active: true, crumbling: true );
				gm.BroadcastUiSfx( HubAudioManager.SfxRedLight, 1.2f );
				gm.SetBanner( "ACHTUNG: MITTLERER RING BRICHT WEG!", 2.2f );
			}
			else if ( _shrinkStage == 4 )
			{
				_stageTimer = 99f;
				SetRingState( gm, arena, ringTier: 1, active: false, crumbling: false );
				gm.BroadcastUiSfx( HubAudioManager.SfxExplosion, 1.0f );
				gm.SetBanner( "FINALE AUF DER GOLD-INSEL!", 2.2f );
			}
		}

		foreach ( var p in activePlayers.ToList() )
		{
			if ( p.WorldPosition.z < ArenaBuilder.CurrentKillZ )
			{
				if ( _lastAttacker.TryGetValue( p.GameObject.Id, out var aid ) )
				{
					var att = activePlayers.FirstOrDefault( x => x.GameObject.Id == aid && x.IsInRound );
					if ( att.IsValid() )
					{
						gm.AwardPoints( att, 90 );
						gm.EliminatePlayer( p, $"{att.PlayerName} schleudert {p.PlayerName} ins Nichts! (+90)" );
						continue;
					}
				}
				gm.EliminatePlayer( p, $"{p.PlayerName} ist abgestürzt!" );
			}
		}

		var alive = activePlayers.Where( p => p.IsInRound ).ToList();
		gm.LiveObjectiveText = $"SCHRUMPF-ARENA · ÜBERLEBENDE: {alive.Count} · {MathF.Max( 0f, gm.RoundTimer.Relative ):0.0}s";
		gm.LiveSubText = "LMB = Bumper-Hammer! Bleib auf dem sicheren Kern!";

		if ( alive.Count <= 1 || gm.RoundTimer <= 0f )
		{
			var winner = alive.OrderBy( p => p.WorldPosition.WithZ( 0f ).Length ).FirstOrDefault();
			gm.FinishRound( winner, 250 );
		}
	}

	private static void SetRingState( GameHubManager gm, ArenaBuilder arena, int ringTier, bool active, bool crumbling )
	{
		if ( !arena.IsValid() ) return;
		foreach ( var t in arena.DynamicTiles )
		{
			if ( t.RingTier == ringTier )
				gm.BroadcastTileState( t.Index, active, crumbling );
		}
	}

	public void OnPlayerAction( GameHubManager gm, HubPlayer actor, Vector3 aimDir, List<HubPlayer> activePlayers )
	{
		var spec = WeaponCatalog.Get( WeaponId.BumperHammer );
		gm.BroadcastWorldSfx( spec.SfxPath, actor.WorldPosition );
		gm.BroadcastEnergyRing( actor.WorldPosition + aimDir * 50f + Vector3.Up * 38f, spec.BeamColor, 4.0f );

		foreach ( var target in activePlayers )
		{
			if ( target == actor ) continue;
			if ( target.WorldPosition.Distance( actor.WorldPosition ) <= spec.Range )
			{
				if ( PvpCombatHelper.IsProtectedFromAttack( gm, target, attacker: actor ) )
					continue;
				var push = (target.WorldPosition - actor.WorldPosition).WithZ( 0f );
				push = push.LengthSquared > 0.01f ? push.Normal : aimDir;
				target.ApplyKnockback( push * spec.Knockback + Vector3.Up * 250f );
				_lastAttacker[target.GameObject.Id] = actor.GameObject.Id;
				actor.NotifyHitFeedback( 0, 0, "BONK!" );
				target.NotifyDamageTaken( 15 );
			}
		}
	}

	public void OnPlayerDisconnected( GameHubManager gm, List<HubPlayer> activePlayers ) { }
}
