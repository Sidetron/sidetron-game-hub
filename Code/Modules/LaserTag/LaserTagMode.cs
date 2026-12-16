namespace SidetronGameHub;

// =============================================================================
// 17. LASER-TAG ARENA (Schneller Neon-Shooter mit 2s Respawn!)
// =============================================================================
public sealed class LaserTagMode : IMinigameMode
{
	public MinigameId Id => MinigameId.LaserTag;

	private readonly Dictionary<Guid, TimeUntil> _respawns = new();

	public void OnRoundStart( GameHubManager gm, List<HubPlayer> activePlayers )
	{
		_respawns.Clear();
		gm.RoundTimer = 40f;
		foreach ( var p in activePlayers )
		{
			p.EquippedWeapon = WeaponId.LaserRifle;
			p.Health = 100;
			p.Eliminations = 0;
		}
		gm.LiveObjectiveText = "LASER-TAG ARENA · MEISTE ELIMINIERUNGEN GEWINNEN!";
		gm.LiveSubText = "LMB = Neon-Laser (35 Schaden) · RMB = Zoom · 2s Respawn!";
	}

	public void OnRoundTick( GameHubManager gm, List<HubPlayer> activePlayers, float dt )
	{
		foreach ( var kv in _respawns.ToList() )
		{
			if ( kv.Value > 0f ) continue;
			_respawns.Remove( kv.Key );
			var p = gm.GetAllPlayers().FirstOrDefault( x => x.GameObject.Id == kv.Key && x.WantsToPlay );
			if ( p.IsValid() )
			{
				p.Health = 100;
				p.IsInRound = true;
				p.IsSpectating = false;
				var sp = ArenaBuilder.Instance.GetSpawnTransform( Random.Shared.Int( 0, 11 ) );
				p.TeleportTo( sp.Position, sp.Rotation );
				gm.GrantSpawnProtection( p );
			}
		}

		var leader = gm.GetAllPlayers().Where( p => p.WantsToPlay ).OrderByDescending( p => p.Eliminations ).ThenByDescending( p => p.RoundPoints ).FirstOrDefault();
		gm.LiveObjectiveText = $"LASER-TAG · {MathF.Max( 0f, gm.RoundTimer.Relative ):0.0}s";
		gm.LiveSubText = leader.IsValid()
			? $"Führung: {leader.PlayerName} ({leader.Eliminations} Kills) · LMB = Laser · RMB = Zoom!"
			: "Tagge so viele Gegner wie möglich!";

		if ( gm.RoundTimer <= 0f )
			gm.FinishRound( leader, 220 );
	}

	public void OnPlayerAction( GameHubManager gm, HubPlayer actor, Vector3 aimDir, List<HubPlayer> activePlayers )
	{
		var spec = WeaponCatalog.Get( WeaponId.LaserRifle );
		var skinCol = CosmeticsCatalog.GetSkin( actor.EquippedSkinId ).PrimaryColor;
		var hit = PvpCombatHelper.FireWeaponRay( gm, actor, aimDir, spec, activePlayers, skinCol );

		if ( hit.HitPlayer.IsValid() )
		{
			hit.HitPlayer.Health = Math.Max( 0, hit.HitPlayer.Health - spec.Damage );
			hit.HitPlayer.NotifyDamageTaken( spec.Damage );
			gm.BroadcastPickupSparkle( hit.EndPos, skinCol, 6 );

			if ( hit.HitPlayer.Health <= 0 )
			{
				actor.Eliminations++;
				gm.AwardPoints( actor, 100 );
				actor.NotifyHitFeedback( 1, spec.Damage, $"GETAGGT: {hit.HitPlayer.PlayerName} (+100)" );
				gm.BroadcastUiSfx( HubAudioManager.SfxCoin, 1.15f );
				gm.BroadcastBurstFx( hit.EndPos, skinCol, Color.White.WithAlpha( 0.5f ), 3.0f, shake: false );
				hit.HitPlayer.IsInRound = false;
				hit.HitPlayer.IsSpectating = true;
				_respawns[hit.HitPlayer.GameObject.Id] = 2.0f;
				gm.SetBanner( $"{actor.PlayerName} taggt {hit.HitPlayer.PlayerName}! ({actor.Eliminations} Kills)", 1.3f );
			}
			else
			{
				actor.NotifyHitFeedback( 0, spec.Damage, string.Empty );
			}
		}
	}

	public void OnPlayerDisconnected( GameHubManager gm, List<HubPlayer> activePlayers ) { }
}
