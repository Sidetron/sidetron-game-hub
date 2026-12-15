namespace SidetronGameHub;

/// <summary>
/// Local-only visual burst effect for Bomb Tag detonations, eliminations, and victory fireworks.
/// </summary>
[Title( "Hub Explosion FX" )]
[Category( "Sidetron Game Hub" )]
public sealed class HubExplosionFx : Component
{
	[Property] public float Duration { get; set; } = 0.8f;
	[Property] public float MaxScale { get; set; } = 5.0f;
	[Property] public Color PrimaryColor { get; set; } = new( 1f, 0.72f, 0.15f, 1f );
	[Property] public Color SecondaryColor { get; set; } = new( 1f, 0.22f, 0.06f, 0.7f );
	[Property] public bool ShakeCamera { get; set; } = true;

	private TimeSince _elapsed;
	private GameObject _core;
	private GameObject _ring;
	private ModelRenderer _coreRenderer;
	private ModelRenderer _ringRenderer;
	private PointLight _light;

	protected override void OnStart()
	{
		_elapsed = 0f;

		_core = new GameObject( true, "Core" );
		_core.SetParent( GameObject, false );
		_core.NetworkMode = NetworkMode.Never;
		_coreRenderer = _core.AddComponent<ModelRenderer>();
		_coreRenderer.Model = Model.Sphere;
		_coreRenderer.MaterialOverride = Material.Load( "materials/default.vmat" );
		_coreRenderer.Tint = PrimaryColor;

		_ring = new GameObject( true, "Ring" );
		_ring.SetParent( GameObject, false );
		_ring.NetworkMode = NetworkMode.Never;
		_ringRenderer = _ring.AddComponent<ModelRenderer>();
		_ringRenderer.Model = Model.Sphere;
		_ringRenderer.MaterialOverride = Material.Load( "materials/default.vmat" );
		_ringRenderer.Tint = SecondaryColor;

		_light = GameObject.AddComponent<PointLight>();
		_light.LightColor = PrimaryColor;
		_light.Radius = 850f;
		_light.Attenuation = 1.2f;
		_light.Shadows = false;

		if ( ShakeCamera && Scene.Camera.IsValid() )
		{
			var dist = Scene.Camera.WorldPosition.Distance( WorldPosition );
			var strength = (1f - (dist / 2000f)).Clamp( 0.15f, 1f );
			Scene.Camera.AddShake( 16f * strength, 26f, 0.4f );
		}
	}

	protected override void OnUpdate()
	{
		var t = (_elapsed / MathF.Max( Duration, 0.05f )).Clamp( 0f, 1f );
		var ease = 1f - MathF.Pow( 1f - t, 3f );

		if ( _core.IsValid() && _coreRenderer.IsValid() )
		{
			_core.LocalScale = new Vector3( MathX.Lerp( 0.4f, MaxScale * 0.72f, ease ) );
			_coreRenderer.Tint = Color.Lerp( PrimaryColor, SecondaryColor.WithAlpha( 0f ), t );
		}

		if ( _ring.IsValid() && _ringRenderer.IsValid() )
		{
			var s = MathX.Lerp( 0.5f, MaxScale * 1.2f, ease );
			_ring.LocalScale = new Vector3( s, s, s * 0.3f );
			_ringRenderer.Tint = Color.Lerp( SecondaryColor, SecondaryColor.WithAlpha( 0f ), t );
		}

		if ( _light.IsValid() )
		{
			_light.Radius = MathX.Lerp( 850f, 40f, t );
			_light.LightColor = Color.Lerp( PrimaryColor, Color.Black, t );
		}

		if ( t >= 1f )
			GameObject.Destroy();
	}
}
