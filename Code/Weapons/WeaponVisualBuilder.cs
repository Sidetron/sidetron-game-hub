namespace SidetronGameHub;

/// <summary>
/// Builds detailed, multi-part procedural 3D weapon models (Sniper, Paint Blaster,
/// Laser Rifle, Gold Magnum Revolver, and Cyber Bumper Hammer) using built-in engine
/// primitives so they render crisply without external asset dependencies.
/// </summary>
public static class WeaponVisualBuilder
{
	public sealed record BuiltWeaponRig(
		GameObject Root,
		PointLight MuzzleLight,
		Vector3 MuzzleLocalOffset
	);

	public static BuiltWeaponRig Build( GameObject owner, WeaponId weaponId, Color skinColor, Material mat )
	{
		if ( weaponId == WeaponId.None || !owner.IsValid() )
			return null;

		var root = new GameObject( true, $"WeaponVisual_{weaponId}" );
		root.SetParent( owner, false );
		root.NetworkMode = NetworkMode.Never;
		root.LocalPosition = new Vector3( 18f, -13f, 46f );

		var spec = WeaponCatalog.Get( weaponId );
		var darkSteel = new Color( 0.13f, 0.15f, 0.21f, 1f );
		var midSteel = new Color( 0.25f, 0.29f, 0.38f, 1f );
		var lightMetal = new Color( 0.62f, 0.68f, 0.78f, 1f );
		var gripRubber = new Color( 0.08f, 0.09f, 0.12f, 1f );
		var muzzleOffset = new Vector3( 28f, 0f, 2f );

		switch ( weaponId )
		{
			case WeaponId.SniperRifle:
				BuildSniperRifle( root, mat, darkSteel, midSteel, lightMetal, gripRubber, spec.BeamColor );
				muzzleOffset = new Vector3( 44f, 0f, 2.5f );
				break;

			case WeaponId.PaintBlaster:
				BuildPaintBlaster( root, mat, darkSteel, midSteel, lightMetal, gripRubber, skinColor );
				muzzleOffset = new Vector3( 28f, 0f, 1.5f );
				break;

			case WeaponId.LaserRifle:
				BuildLaserRifle( root, mat, darkSteel, midSteel, lightMetal, gripRubber, spec.BeamColor );
				muzzleOffset = new Vector3( 33f, 0f, 1.5f );
				break;

			case WeaponId.ChamberPistol:
				BuildChamberPistol( root, mat, darkSteel, gripRubber, spec.BeamColor );
				muzzleOffset = new Vector3( 22f, 0f, 4.5f );
				break;

			case WeaponId.BumperHammer:
				BuildBumperHammer( root, mat, darkSteel, midSteel, lightMetal, gripRubber, spec.BeamColor );
				muzzleOffset = new Vector3( 14f, 0f, 28f );
				break;

			case WeaponId.BuildTool:
				BuildToolgun( root, mat, darkSteel, midSteel, lightMetal, gripRubber, spec.BeamColor );
				muzzleOffset = new Vector3( 26f, 0f, 3.0f );
				break;
		}

		// Brief muzzle flash PointLight at barrel tip (enabled for ~60ms on fire)
		var flashGo = new GameObject( false, "MuzzleFlashLight" );
		flashGo.SetParent( root, false );
		flashGo.NetworkMode = NetworkMode.Never;
		flashGo.LocalPosition = muzzleOffset;
		var light = flashGo.AddComponent<PointLight>();
		light.LightColor = weaponId == WeaponId.PaintBlaster ? skinColor : spec.BeamColor;
		light.Radius = 210f;
		light.Shadows = false;

		return new BuiltWeaponRig( root, light, muzzleOffset );
	}

	private static void BuildSniperRifle( GameObject root, Material mat, Color darkSteel, Color midSteel, Color lightMetal, Color grip, Color glow )
	{
		// Tactical Buttstock + Recoil Pad + Cheek Rest
		AddPart( root, mat, Model.Cube, new Vector3( -7f, 0f, -1.5f ), new Vector3( 0.28f, 0.08f, 0.14f ), darkSteel );
		AddPart( root, mat, Model.Cube, new Vector3( -13.5f, 0f, -2f ), new Vector3( 0.06f, 0.09f, 0.18f ), grip );
		AddPart( root, mat, Model.Cube, new Vector3( -6f, 0f, 2.5f ), new Vector3( 0.18f, 0.09f, 0.06f ), midSteel );

		// Pistol Grip & Magazine
		AddPart( root, mat, Model.Cube, new Vector3( -1f, 0f, -6f ), new Vector3( 0.09f, 0.08f, 0.20f ), grip, new Angles( -18f, 0f, 0f ) );
		AddPart( root, mat, Model.Cube, new Vector3( 9f, 0f, -5.5f ), new Vector3( 0.14f, 0.07f, 0.18f ), midSteel );

		// Main Heavy Receiver
		AddPart( root, mat, Model.Cube, new Vector3( 7f, 0f, 0.5f ), new Vector3( 0.44f, 0.12f, 0.15f ), darkSteel );
		AddPart( root, mat, Model.Cube, new Vector3( 9f, 0f, 4.2f ), new Vector3( 0.36f, 0.07f, 0.04f ), lightMetal );

		// Dual Railgun Barrel + Glowing Plasma Channel
		AddPart( root, mat, Model.Cube, new Vector3( 28f, 0f, 3.3f ), new Vector3( 0.56f, 0.065f, 0.045f ), midSteel );
		AddPart( root, mat, Model.Cube, new Vector3( 28f, 0f, -0.3f ), new Vector3( 0.56f, 0.065f, 0.045f ), midSteel );
		AddPart( root, mat, Model.Cube, new Vector3( 27f, 0f, 1.5f ), new Vector3( 0.52f, 0.045f, 0.045f ), glow );

		// Chunky Muzzle Brake
		AddPart( root, mat, Model.Cube, new Vector3( 42.5f, 0f, 1.5f ), new Vector3( 0.11f, 0.11f, 0.12f ), darkSteel );
		AddPart( root, mat, Model.Cube, new Vector3( 43.2f, 0f, 1.5f ), new Vector3( 0.04f, 0.07f, 0.07f ), glow );

		// Sniper Scope + Mounts + Glowing Lenses
		AddPart( root, mat, Model.Cube, new Vector3( 5f, 0f, 6.2f ), new Vector3( 0.05f, 0.05f, 0.09f ), midSteel );
		AddPart( root, mat, Model.Cube, new Vector3( 13f, 0f, 6.2f ), new Vector3( 0.05f, 0.05f, 0.09f ), midSteel );
		AddPart( root, mat, Model.Cube, new Vector3( 9f, 0f, 8.6f ), new Vector3( 0.34f, 0.09f, 0.09f ), darkSteel );
		AddPart( root, mat, Model.Sphere, new Vector3( 17.5f, 0f, 8.6f ), new Vector3( 0.07f, 0.10f, 0.10f ), glow );
		AddPart( root, mat, Model.Sphere, new Vector3( 0.5f, 0f, 8.6f ), new Vector3( 0.05f, 0.08f, 0.08f ), glow );

		// Folded Front Bipod Nubs
		AddPart( root, mat, Model.Cube, new Vector3( 24f, 3.2f, -2.2f ), new Vector3( 0.18f, 0.035f, 0.035f ), grip );
		AddPart( root, mat, Model.Cube, new Vector3( 24f, -3.2f, -2.2f ), new Vector3( 0.18f, 0.035f, 0.035f ), grip );
	}

	private static void BuildPaintBlaster( GameObject root, Material mat, Color darkSteel, Color midSteel, Color lightMetal, Color grip, Color paintColor )
	{
		var cleanWhite = new Color( 0.90f, 0.93f, 0.98f, 1f );

		// Grip & Compact Stock
		AddPart( root, mat, Model.Cube, new Vector3( -2f, 0f, -5.5f ), new Vector3( 0.10f, 0.09f, 0.20f ), grip, new Angles( -15f, 0f, 0f ) );
		AddPart( root, mat, Model.Cube, new Vector3( -7f, 0f, -1f ), new Vector3( 0.16f, 0.10f, 0.13f ), darkSteel );

		// Main Chunky Blaster Body + Trim
		AddPart( root, mat, Model.Cube, new Vector3( 7f, 0f, 0.5f ), new Vector3( 0.44f, 0.17f, 0.17f ), cleanWhite );
		AddPart( root, mat, Model.Cube, new Vector3( 7f, 0f, -2.5f ), new Vector3( 0.42f, 0.14f, 0.08f ), darkSteel );
		AddPart( root, mat, Model.Cube, new Vector3( 14f, 0f, -5.2f ), new Vector3( 0.15f, 0.11f, 0.10f ), midSteel );

		// Top Spherical Paint Reservoir Tank (in player's color!) + Collar & Cap
		AddPart( root, mat, Model.Cube, new Vector3( 6f, 0f, 5.2f ), new Vector3( 0.14f, 0.14f, 0.06f ), darkSteel );
		AddPart( root, mat, Model.Sphere, new Vector3( 6f, 0f, 10.2f ), new Vector3( 0.28f, 0.25f, 0.24f ), paintColor );
		AddPart( root, mat, Model.Cube, new Vector3( 6f, 0f, 15.8f ), new Vector3( 0.10f, 0.10f, 0.05f ), lightMetal );

		// Side Paint Feed Tubes
		AddPart( root, mat, Model.Cube, new Vector3( 11f, 4.8f, 2.5f ), new Vector3( 0.24f, 0.045f, 0.045f ), paintColor );
		AddPart( root, mat, Model.Cube, new Vector3( 11f, -4.8f, 2.5f ), new Vector3( 0.24f, 0.045f, 0.045f ), paintColor );

		// Wide Flared Paint Nozzle
		AddPart( root, mat, Model.Cube, new Vector3( 21f, 0f, 1.2f ), new Vector3( 0.18f, 0.16f, 0.16f ), darkSteel );
		AddPart( root, mat, Model.Cube, new Vector3( 25.5f, 0f, 1.2f ), new Vector3( 0.10f, 0.21f, 0.21f ), paintColor );
		AddPart( root, mat, Model.Sphere, new Vector3( 27f, 0f, 1.2f ), new Vector3( 0.06f, 0.14f, 0.14f ), paintColor * 1.2f );
	}

	private static void BuildLaserRifle( GameObject root, Material mat, Color darkSteel, Color midSteel, Color lightMetal, Color grip, Color glow )
	{
		// Bullpup Stock, Grip & Angled Foregrip
		AddPart( root, mat, Model.Cube, new Vector3( -7f, 0f, -0.5f ), new Vector3( 0.26f, 0.11f, 0.17f ), darkSteel );
		AddPart( root, mat, Model.Cube, new Vector3( 1f, 0f, -5.8f ), new Vector3( 0.09f, 0.08f, 0.20f ), grip, new Angles( -16f, 0f, 0f ) );
		AddPart( root, mat, Model.Cube, new Vector3( 17f, 0f, -4.5f ), new Vector3( 0.10f, 0.08f, 0.15f ), grip, new Angles( 24f, 0f, 0f ) );

		// Sleek Multi-Layer Pulse Chassis
		AddPart( root, mat, Model.Cube, new Vector3( 8f, 0f, 1.0f ), new Vector3( 0.50f, 0.13f, 0.15f ), midSteel );
		AddPart( root, mat, Model.Cube, new Vector3( 8f, 0f, 4.5f ), new Vector3( 0.44f, 0.09f, 0.05f ), lightMetal );

		// Exposed Glowing Plasma Core + 3 Dark Cooling Fins
		AddPart( root, mat, Model.Cube, new Vector3( 13f, 0f, 1.2f ), new Vector3( 0.28f, 0.145f, 0.08f ), glow );
		AddPart( root, mat, Model.Cube, new Vector3( 9f, 0f, 1.2f ), new Vector3( 0.04f, 0.16f, 0.12f ), darkSteel );
		AddPart( root, mat, Model.Cube, new Vector3( 13f, 0f, 1.2f ), new Vector3( 0.04f, 0.16f, 0.12f ), darkSteel );
		AddPart( root, mat, Model.Cube, new Vector3( 17f, 0f, 1.2f ), new Vector3( 0.04f, 0.16f, 0.12f ), darkSteel );

		// Holographic Reflex Sight + Glowing Dot
		AddPart( root, mat, Model.Cube, new Vector3( 7f, 0f, 6.2f ), new Vector3( 0.14f, 0.10f, 0.04f ), darkSteel );
		AddPart( root, mat, Model.Cube, new Vector3( 7f, 2.2f, 8.0f ), new Vector3( 0.11f, 0.025f, 0.08f ), darkSteel );
		AddPart( root, mat, Model.Cube, new Vector3( 7f, -2.2f, 8.0f ), new Vector3( 0.11f, 0.025f, 0.08f ), darkSteel );
		AddPart( root, mat, Model.Sphere, new Vector3( 7f, 0f, 7.8f ), new Vector3( 0.035f ), glow );

		// Twin-Prong Laser Emitter Muzzle
		AddPart( root, mat, Model.Cube, new Vector3( 26f, 0f, 2.8f ), new Vector3( 0.24f, 0.06f, 0.045f ), darkSteel );
		AddPart( root, mat, Model.Cube, new Vector3( 26f, 0f, -0.4f ), new Vector3( 0.24f, 0.06f, 0.045f ), darkSteel );
		AddPart( root, mat, Model.Cube, new Vector3( 28f, 0f, 1.2f ), new Vector3( 0.18f, 0.055f, 0.055f ), glow );
	}

	private static void BuildChamberPistol( GameObject root, Material mat, Color darkSteel, Color grip, Color glow )
	{
		var gold = new Color( 0.98f, 0.78f, 0.16f, 1f );
		var deepGold = new Color( 0.78f, 0.56f, 0.10f, 1f );
		var walnut = new Color( 0.28f, 0.16f, 0.09f, 1f );

		// Contoured Grip + Gold Pommel
		AddPart( root, mat, Model.Cube, new Vector3( -1f, 0f, -3.5f ), new Vector3( 0.10f, 0.08f, 0.21f ), walnut, new Angles( -20f, 0f, 0f ) );
		AddPart( root, mat, Model.Cube, new Vector3( -2.8f, 0f, -8.2f ), new Vector3( 0.11f, 0.085f, 0.04f ), gold, new Angles( -20f, 0f, 0f ) );

		// Frame + Trigger Guard
		AddPart( root, mat, Model.Cube, new Vector3( 5f, 0f, 1.8f ), new Vector3( 0.24f, 0.095f, 0.12f ), gold );
		AddPart( root, mat, Model.Cube, new Vector3( 5.5f, 0f, -2.2f ), new Vector3( 0.13f, 0.045f, 0.03f ), deepGold );

		// Heavy Revolving Cylinder
		AddPart( root, mat, Model.Sphere, new Vector3( 6f, 0f, 3.2f ), new Vector3( 0.14f, 0.125f, 0.125f ), darkSteel );

		// Long Heavy Gold Barrel + Underlug + Ventilated Top Rib
		AddPart( root, mat, Model.Cube, new Vector3( 15f, 0f, 4.2f ), new Vector3( 0.30f, 0.08f, 0.095f ), gold );
		AddPart( root, mat, Model.Cube, new Vector3( 14.5f, 0f, 1.8f ), new Vector3( 0.26f, 0.065f, 0.055f ), deepGold );
		AddPart( root, mat, Model.Cube, new Vector3( 15f, 0f, 6.4f ), new Vector3( 0.28f, 0.05f, 0.035f ), darkSteel );

		// Exposed Rear Hammer + Glowing Front Sight
		AddPart( root, mat, Model.Cube, new Vector3( -0.5f, 0f, 5.2f ), new Vector3( 0.06f, 0.04f, 0.07f ), darkSteel, new Angles( -30f, 0f, 0f ) );
		AddPart( root, mat, Model.Cube, new Vector3( 21.5f, 0f, 7.2f ), new Vector3( 0.04f, 0.04f, 0.05f ), glow );
	}

	private static void BuildBumperHammer( GameObject root, Material mat, Color darkSteel, Color midSteel, Color lightMetal, Color grip, Color glow )
	{
		var cyan = new Color( 0.18f, 0.90f, 1f, 1f );

		// Reinforced Shaft + Wrapped Grip + Pommel
		AddPart( root, mat, Model.Cube, new Vector3( 10f, 0f, 4f ), new Vector3( 0.09f, 0.09f, 0.78f ), midSteel );
		AddPart( root, mat, Model.Cube, new Vector3( 10f, 0f, -8f ), new Vector3( 0.115f, 0.115f, 0.28f ), grip );
		AddPart( root, mat, Model.Sphere, new Vector3( 10f, 0f, -16f ), new Vector3( 0.14f ), cyan );
		AddPart( root, mat, Model.Cube, new Vector3( 10f, 0f, 17f ), new Vector3( 0.16f, 0.16f, 0.12f ), lightMetal );

		// Massive Cyber Mallet Head (Armored Core)
		AddPart( root, mat, Model.Cube, new Vector3( 12f, 0f, 26f ), new Vector3( 0.44f, 0.66f, 0.36f ), darkSteel );

		// Glowing Energy Core Band Around Center of Head
		AddPart( root, mat, Model.Cube, new Vector3( 12f, 0f, 26f ), new Vector3( 0.47f, 0.14f, 0.39f ), cyan );

		// Twin Oversized Neon Impact Plates (Left & Right / Front & Back faces)
		AddPart( root, mat, Model.Cube, new Vector3( 12f, 17.5f, 26f ), new Vector3( 0.48f, 0.09f, 0.40f ), glow );
		AddPart( root, mat, Model.Cube, new Vector3( 12f, -17.5f, 26f ), new Vector3( 0.48f, 0.09f, 0.40f ), glow );
		AddPart( root, mat, Model.Cube, new Vector3( 23.5f, 0f, 26f ), new Vector3( 0.08f, 0.56f, 0.30f ), glow );

		// Corner Bumper Studs
		AddPart( root, mat, Model.Sphere, new Vector3( 22f, 14f, 33f ), new Vector3( 0.11f ), lightMetal );
		AddPart( root, mat, Model.Sphere, new Vector3( 22f, -14f, 33f ), new Vector3( 0.11f ), lightMetal );
		AddPart( root, mat, Model.Sphere, new Vector3( 22f, 14f, 19f ), new Vector3( 0.11f ), lightMetal );
		AddPart( root, mat, Model.Sphere, new Vector3( 22f, -14f, 19f ), new Vector3( 0.11f ), lightMetal );
	}

	private static void BuildToolgun( GameObject root, Material mat, Color darkSteel, Color midSteel, Color lightMetal, Color grip, Color glow )
	{
		// Grip & Battery Pack
		AddPart( root, mat, Model.Cube, new Vector3( 0f, 0f, -4.5f ), new Vector3( 0.09f, 0.075f, 0.20f ), grip, new Angles( -18f, 0f, 0f ) );
		AddPart( root, mat, Model.Cube, new Vector3( 10f, 0f, -2.5f ), new Vector3( 0.14f, 0.07f, 0.09f ), new Color( 0.98f, 0.78f, 0.16f, 1f ) );

		// Toolgun Body + Top Blue Display Screen
		AddPart( root, mat, Model.Cube, new Vector3( 6f, 0f, 2.0f ), new Vector3( 0.34f, 0.11f, 0.13f ), darkSteel );
		AddPart( root, mat, Model.Cube, new Vector3( 4f, 0f, 6.2f ), new Vector3( 0.14f, 0.12f, 0.08f ), lightMetal, new Angles( -15f, 0f, 0f ) );
		AddPart( root, mat, Model.Cube, new Vector3( 3.5f, 0f, 6.5f ), new Vector3( 0.10f, 0.105f, 0.06f ), glow, new Angles( -15f, 0f, 0f ) );

		// Emitter Barrel + Glowing Cyan Energy Core & Ring
		AddPart( root, mat, Model.Cube, new Vector3( 18f, 0f, 3.0f ), new Vector3( 0.24f, 0.08f, 0.08f ), midSteel );
		AddPart( root, mat, Model.Sphere, new Vector3( 25f, 0f, 3.0f ), new Vector3( 0.12f ), glow );
		AddPart( root, mat, Model.Cube, new Vector3( 22f, 0f, 3.0f ), new Vector3( 0.04f, 0.12f, 0.12f ), lightMetal );
	}

	private static void AddPart(
		GameObject parent,
		Material mat,
		Model model,
		Vector3 localPos,
		Vector3 scale,
		Color tint,
		Angles? localRot = null )
	{
		var go = new GameObject( true, "WepPart" );
		go.SetParent( parent, false );
		go.NetworkMode = NetworkMode.Never;
		go.LocalPosition = localPos;
		go.LocalScale = scale;
		if ( localRot.HasValue )
			go.LocalRotation = localRot.Value.ToRotation();

		var mr = go.AddComponent<ModelRenderer>();
		mr.Model = model;
		mr.MaterialOverride = mat;
		mr.Tint = tint;
	}
}
