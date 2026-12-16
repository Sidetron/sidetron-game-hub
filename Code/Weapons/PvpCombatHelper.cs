namespace SidetronGameHub;

/// <summary>
/// Shared PvP raycast, hit detection, and weapon firing utilities for all weapon-based minigames.
/// </summary>
public static class PvpCombatHelper
{
	public sealed record ShotHitResult(
		Vector3 MuzzlePos,
		Vector3 EndPos,
		HubPlayer HitPlayer,
		ArenaTargetPlate HitTarget
	);

	public static ShotHitResult FireWeaponRay(
		GameHubManager gm,
		HubPlayer shooter,
		Vector3 aimDir,
		WeaponSpec spec,
		List<HubPlayer> activePlayers,
		Color? overrideColor = null )
	{
		var muzzle = shooter.WorldPosition + Vector3.Up * 56f + aimDir * 20f;
		var maxEnd = muzzle + aimDir * spec.Range;

		// 1. Check solid world geometry occlusion
		var worldTrace = gm.Scene.Trace.Ray( muzzle, maxEnd )
			.IgnoreGameObjectHierarchy( shooter.GameObject )
			.WithoutTags( "player", "spectator", "trigger" )
			.Run();

		var bestDist = worldTrace.Hit ? worldTrace.Distance : spec.Range;
		var endPos = worldTrace.Hit ? worldTrace.EndPosition : maxEnd;

		// 2. Check closest alive player along the ray (generous 32u hit radius for crisp party-game feel!)
		HubPlayer hitPlayer = null;
		foreach ( var candidate in activePlayers )
		{
			if ( candidate == shooter || !candidate.IsInRound || candidate.IsSpectating )
				continue;

			var center = candidate.WorldPosition + Vector3.Up * 40f;
			var toCenter = center - muzzle;
			var proj = Vector3.Dot( toCenter, aimDir );
			if ( proj < 0f || proj > bestDist )
				continue;

			var closestOnRay = muzzle + aimDir * proj;
			var lateralDist = center.Distance( closestOnRay );
			if ( lateralDist <= 36f )
			{
				bestDist = proj;
				endPos = closestOnRay;
				hitPlayer = candidate;
			}
		}

		// 3. Check active moving target plates if no closer player was hit
		ArenaTargetPlate hitTarget = null;
		var arena = ArenaBuilder.Instance;
		if ( hitPlayer is null && arena.IsValid() )
		{
			foreach ( var plate in arena.TargetPlates )
			{
				if ( !plate.IsActive || !plate.Object.IsValid() )
					continue;

				var tCenter = plate.Object.WorldPosition;
				var toCenter = tCenter - muzzle;
				var proj = Vector3.Dot( toCenter, aimDir );
				if ( proj < 0f || proj > bestDist )
					continue;

				var closestOnRay = muzzle + aimDir * proj;
				if ( tCenter.Distance( closestOnRay ) <= 52f )
				{
					bestDist = proj;
					endPos = closestOnRay;
					hitTarget = plate;
				}
			}
		}

		var beamCol = overrideColor ?? spec.BeamColor;
		gm.BroadcastWorldSfx( spec.SfxPath, muzzle );
		gm.BroadcastWeaponBeam( muzzle, endPos, beamCol, spec.Id == WeaponId.SniperRifle ? 0.16f : 0.11f );

		// Spawn Protection: deflect shot with cyan shield flash & sound, dealing zero damage/knockback!
		if ( hitPlayer.IsValid() && IsProtectedFromAttack( gm, hitPlayer, endPos, shooter ) )
		{
			hitPlayer = null;
		}

		return new ShotHitResult( muzzle, endPos, hitPlayer, hitTarget );
	}

	public static bool IsProtectedFromAttack( GameHubManager gm, HubPlayer target, Vector3? impactPos = null, HubPlayer attacker = null )
	{
		if ( !target.IsValid() || !target.IsSpawnProtected )
			return false;

		var fxPos = impactPos ?? (target.WorldPosition + Vector3.Up * 42f);
		gm.BroadcastWorldSfx( HubAudioManager.SfxVoteClick, fxPos, 1.55f );
		gm.BroadcastEnergyRing( fxPos, new Color( 0.18f, 0.92f, 1f, 0.95f ), 2.6f );
		gm.BroadcastPickupSparkle( fxPos, new Color( 0.25f, 0.96f, 1f, 1f ), 5 );
		if ( attacker.IsValid() )
			attacker.NotifyHitFeedback( 2, 0, "SCHILD!" );
		return true;
	}
}
