namespace SidetronGameHub;

/// <summary>
/// Modular weapon and equipment types equipped cleanly per minigame or weapon drop.
/// </summary>
public enum WeaponId
{
	None = 0,
	SniperRifle = 1,
	PaintBlaster = 2,
	LaserRifle = 3,
	ChamberPistol = 4,
	BumperHammer = 5,
	BuildTool = 6
}

public sealed record WeaponSpec(
	WeaponId Id,
	string Name,
	string ShortTag,
	float Cooldown,
	int Damage,
	float Range,
	float Knockback,
	bool IsMelee,
	Color BeamColor,
	string SfxPath,
	string AccentHex
);

public static class WeaponCatalog
{
	public static readonly WeaponId[] GunGameOrder =
	{
		WeaponId.BumperHammer,
		WeaponId.PaintBlaster,
		WeaponId.LaserRifle,
		WeaponId.SniperRifle,
		WeaponId.ChamberPistol
	};

	public static WeaponSpec Get( WeaponId id ) => id switch
	{
		WeaponId.SniperRifle => new(
			WeaponId.SniperRifle, "Rail-Sniper", "1-HIT KO",
			1.15f, 100, 4200f, 380f, false,
			new Color( 0.16f, 0.88f, 1f, 1f ), HubAudioManager.SfxSniperShot, "#38bdf8"
		),
		WeaponId.PaintBlaster => new(
			WeaponId.PaintBlaster, "Paint-Blaster", "FÄRBT FELDER",
			0.26f, 22, 1600f, 240f, false,
			new Color( 0.96f, 0.30f, 0.82f, 1f ), HubAudioManager.SfxPaintSplat, "#ec4899"
		),
		WeaponId.LaserRifle => new(
			WeaponId.LaserRifle, "Neon-Laser", "35 SCHADEN",
			0.34f, 35, 2800f, 210f, false,
			new Color( 0.18f, 0.96f, 0.88f, 1f ), HubAudioManager.SfxLaserShot, "#22d3ee"
		),
		WeaponId.ChamberPistol => new(
			WeaponId.ChamberPistol, "Gold-Revolver", "1 KUGEL · 1-HIT",
			0.65f, 100, 2600f, 320f, false,
			new Color( 1f, 0.86f, 0.16f, 1f ), HubAudioManager.SfxSniperShot, "#facc15"
		),
		WeaponId.BumperHammer => new(
			WeaponId.BumperHammer, "Bumper-Hammer", "MEGA-KNOCKBACK",
			0.75f, 45, 175f, 820f, true,
			new Color( 0.98f, 0.32f, 0.62f, 1f ), HubAudioManager.SfxHammerBonk, "#f472b6"
		),
		WeaponId.BuildTool => new(
			WeaponId.BuildTool, "Bau-Gun (Toolgun)", "BAU-MODUS",
			0.12f, 0, 500f, 0f, false,
			new Color( 0.18f, 0.92f, 1f, 1f ), HubAudioManager.SfxVoteClick, "#38bdf8"
		),
		_ => new(
			WeaponId.None, "Hände", "TAG / SCHUBSER",
			0.95f, 0, 140f, 420f, true,
			Color.White, HubAudioManager.SfxShove, "#94a3b8"
		)
	};
}

/// <summary>
/// Glowing 3D projectile / laser / railgun beam rendered from start to end on all clients.
/// </summary>
public sealed class BeamTracerFx : Component
{
	public Vector3 StartPos { get; set; }
	public Vector3 EndPos { get; set; }
	public Color BeamColor { get; set; } = Color.Cyan;
	public float Thickness { get; set; } = 0.12f;
	public float Duration { get; set; } = 0.20f;

	private ModelRenderer _renderer;
	private TimeSince _elapsed;

	protected override void OnStart()
	{
		_elapsed = 0f;
		var delta = EndPos - StartPos;
		var len = MathF.Max( 8f, delta.Length );
		var mid = (StartPos + EndPos) * 0.5f;

		WorldPosition = mid;
		WorldRotation = Rotation.LookAt( delta.Normal, Vector3.Up );
		LocalScale = new Vector3( len / 50f, Thickness, Thickness );

		_renderer = GameObject.AddComponent<ModelRenderer>();
		_renderer.Model = Model.Cube;
		_renderer.MaterialOverride = Material.Load( "materials/default.vmat" );
		_renderer.Tint = BeamColor;
	}

	protected override void OnUpdate()
	{
		var t = (_elapsed / MathF.Max( Duration, 0.04f )).Clamp( 0f, 1f );
		var curThick = MathX.Lerp( Thickness, 0.01f, t );
		LocalScale = new Vector3( LocalScale.x, curThick, curThick );

		if ( _renderer.IsValid() )
			_renderer.Tint = BeamColor.WithAlpha( 1f - t );

		if ( t >= 1f )
			GameObject.Destroy();
	}
}
