namespace SidetronGameHub;

/// <summary>
/// Rich local-only procedural VFX helpers (confetti fireworks, energy rings, pickup sparkles,
/// dash speed trails, and glowing sparks/embers) built from s&box core primitives & lights.
/// </summary>
public static class HubVfx
{
	public static void SpawnConfetti( Scene scene, Vector3 origin, int count = 26 )
	{
		if ( !scene.IsValid() ) return;
		var go = new GameObject( true, "ConfettiBurstFX" );
		go.NetworkMode = NetworkMode.Never;
		go.WorldPosition = origin;
		var fx = go.AddComponent<ConfettiBurstFx>();
		fx.PieceCount = count;
	}

	public static void SpawnEnergyRing( Scene scene, Vector3 origin, Color color, float maxScale = 4.2f, float duration = 0.45f )
	{
		if ( !scene.IsValid() ) return;
		var go = new GameObject( true, "EnergyRingFX" );
		go.NetworkMode = NetworkMode.Never;
		go.WorldPosition = origin;
		var fx = go.AddComponent<EnergyRingFx>();
		fx.RingColor = color;
		fx.MaxScale = maxScale;
		fx.Duration = duration;
	}

	public static void SpawnPickupSparkle( Scene scene, Vector3 origin, Color color, int count = 10 )
	{
		if ( !scene.IsValid() ) return;
		var go = new GameObject( true, "PickupSparkleFX" );
		go.NetworkMode = NetworkMode.Never;
		go.WorldPosition = origin;
		var fx = go.AddComponent<PickupSparkleFx>();
		fx.SparkleColor = color;
		fx.ShardCount = count;
	}

	public static void SpawnDashPuff( Scene scene, Vector3 origin, Color color )
	{
		if ( !scene.IsValid() ) return;
		var go = new GameObject( true, "DashPuffFX" );
		go.NetworkMode = NetworkMode.Never;
		go.WorldPosition = origin;
		var fx = go.AddComponent<DashTrailPuffFx>();
		fx.PuffColor = color;
	}

	public static void SpawnFloatingSpark( Scene scene, Vector3 origin, Color color, float riseSpeed = 95f )
	{
		if ( !scene.IsValid() ) return;
		var go = new GameObject( true, "SparkFX" );
		go.NetworkMode = NetworkMode.Never;
		go.WorldPosition = origin;
		var fx = go.AddComponent<FloatingSparkFx>();
		fx.SparkColor = color;
		fx.RiseSpeed = riseSpeed;
	}
}

/// <summary>
/// Celebratory confetti fountain spawned on round wins, game victories, and grand championships.
/// </summary>
public sealed class ConfettiBurstFx : Component
{
	public int PieceCount { get; set; } = 26;
	public float Duration { get; set; } = 2.4f;

	private sealed class Piece
	{
		public GameObject Go;
		public ModelRenderer Renderer;
		public Vector3 Velocity;
		public Angles Spin;
		public Color BaseColor;
	}

	private static readonly Color[] ConfettiColors =
	{
		new( 1f, 0.84f, 0.14f, 1f ),
		new( 0.22f, 0.82f, 1f, 1f ),
		new( 1f, 0.28f, 0.56f, 1f ),
		new( 0.28f, 0.94f, 0.52f, 1f ),
		new( 0.76f, 0.42f, 1f, 1f ),
		new( 1f, 0.54f, 0.16f, 1f )
	};

	private readonly List<Piece> _pieces = new();
	private PointLight _light;
	private TimeSince _elapsed;

	protected override void OnStart()
	{
		_elapsed = 0f;
		var mat = Material.Load( "materials/default.vmat" );

		_light = GameObject.AddComponent<PointLight>();
		_light.LightColor = new Color( 1f, 0.9f, 0.35f, 1f );
		_light.Radius = 700f;
		_light.Shadows = false;

		for ( var i = 0; i < PieceCount; i++ )
		{
			var col = ConfettiColors[i % ConfettiColors.Length];
			var angle = Random.Shared.Float( 0f, MathF.PI * 2f );
			var horiz = Random.Shared.Float( 90f, 340f );
			var vel = new Vector3( MathF.Cos( angle ) * horiz, MathF.Sin( angle ) * horiz, Random.Shared.Float( 260f, 520f ) );

			var go = new GameObject( true, $"Confetti_{i}" );
			go.SetParent( GameObject, false );
			go.NetworkMode = NetworkMode.Never;
			go.LocalPosition = Vector3.Zero;
			go.LocalScale = new Vector3( 0.24f, 0.16f, 0.04f );

			var mr = go.AddComponent<ModelRenderer>();
			mr.Model = Model.Cube;
			mr.MaterialOverride = mat;
			mr.Tint = col;

			_pieces.Add( new Piece
			{
				Go = go,
				Renderer = mr,
				Velocity = vel,
				Spin = new Angles( Random.Shared.Float( -360f, 360f ), Random.Shared.Float( -360f, 360f ), Random.Shared.Float( -360f, 360f ) ),
				BaseColor = col
			} );
		}
	}

	protected override void OnUpdate()
	{
		var t = (_elapsed / Duration).Clamp( 0f, 1f );
		var dt = Time.Delta;

		foreach ( var p in _pieces )
		{
			if ( !p.Go.IsValid() ) continue;
			p.Velocity += Vector3.Down * 420f * dt;
			p.Velocity *= MathF.Max( 0f, 1f - 0.85f * dt ); // Gentle air flutter drag
			p.Go.LocalPosition += p.Velocity * dt;
			p.Go.LocalRotation *= (p.Spin * dt).ToRotation();

			if ( t > 0.65f && p.Renderer.IsValid() )
			{
				var alpha = 1f - ((t - 0.65f) / 0.35f);
				p.Renderer.Tint = p.BaseColor.WithAlpha( alpha );
			}
		}

		if ( _light.IsValid() )
		{
			_light.Radius = MathX.Lerp( 700f, 20f, MathF.Min( 1f, t * 2.2f ) );
		}

		if ( t >= 1f )
			GameObject.Destroy();
	}
}

/// <summary>
/// Expanding neon shockwave ring for Jump Pads, Shoves, Bomb Passes, and Crown Steals.
/// </summary>
public sealed class EnergyRingFx : Component
{
	public Color RingColor { get; set; } = new( 0.12f, 0.92f, 1f, 1f );
	public float MaxScale { get; set; } = 4.2f;
	public float Duration { get; set; } = 0.45f;

	private ModelRenderer _renderer;
	private PointLight _light;
	private TimeSince _elapsed;

	protected override void OnStart()
	{
		_elapsed = 0f;
		_renderer = GameObject.AddComponent<ModelRenderer>();
		_renderer.Model = Model.Sphere;
		_renderer.MaterialOverride = Material.Load( "materials/default.vmat" );
		_renderer.Tint = RingColor;

		_light = GameObject.AddComponent<PointLight>();
		_light.LightColor = RingColor;
		_light.Radius = 460f;
		_light.Shadows = false;
	}

	protected override void OnUpdate()
	{
		var t = (_elapsed / MathF.Max( Duration, 0.05f )).Clamp( 0f, 1f );
		var ease = 1f - MathF.Pow( 1f - t, 3f );
		var s = MathX.Lerp( 0.45f, MaxScale, ease );

		LocalScale = new Vector3( s, s, MathX.Lerp( 0.32f, 0.06f, t ) );
		WorldPosition += Vector3.Up * (55f * Time.Delta);

		if ( _renderer.IsValid() )
			_renderer.Tint = RingColor.WithAlpha( (1f - t) * 0.85f );

		if ( _light.IsValid() )
			_light.Radius = MathX.Lerp( 460f, 15f, t );

		if ( t >= 1f )
			GameObject.Destroy();
	}
}

/// <summary>
/// Sparkling rising shard burst for Coin Rush pickups and Crown grabs.
/// </summary>
public sealed class PickupSparkleFx : Component
{
	public Color SparkleColor { get; set; } = new( 1f, 0.86f, 0.16f, 1f );
	public int ShardCount { get; set; } = 10;
	public float Duration { get; set; } = 0.55f;

	private readonly List<(GameObject Go, ModelRenderer Mr, Vector3 Vel)> _shards = new();
	private PointLight _light;
	private TimeSince _elapsed;

	protected override void OnStart()
	{
		_elapsed = 0f;
		var mat = Material.Load( "materials/default.vmat" );

		_light = GameObject.AddComponent<PointLight>();
		_light.LightColor = SparkleColor;
		_light.Radius = 320f;
		_light.Shadows = false;

		for ( var i = 0; i < ShardCount; i++ )
		{
			var a = (i / (float)ShardCount) * MathF.PI * 2f;
			var speed = Random.Shared.Float( 90f, 210f );
			var vel = new Vector3( MathF.Cos( a ) * speed, MathF.Sin( a ) * speed, Random.Shared.Float( 150f, 290f ) );

			var go = new GameObject( true, $"Shard_{i}" );
			go.SetParent( GameObject, false );
			go.NetworkMode = NetworkMode.Never;
			go.LocalScale = new Vector3( 0.16f );

			var mr = go.AddComponent<ModelRenderer>();
			mr.Model = Model.Cube;
			mr.MaterialOverride = mat;
			mr.Tint = SparkleColor;

			_shards.Add( (go, mr, vel) );
		}
	}

	protected override void OnUpdate()
	{
		var t = (_elapsed / Duration).Clamp( 0f, 1f );
		var dt = Time.Delta;

		foreach ( var (go, mr, vel) in _shards )
		{
			if ( !go.IsValid() ) continue;
			go.LocalPosition += vel * dt;
			go.LocalRotation *= new Angles( 240f * dt, 360f * dt, 180f * dt ).ToRotation();
			go.LocalScale = new Vector3( MathX.Lerp( 0.18f, 0.02f, t ) );
			if ( mr.IsValid() )
				mr.Tint = SparkleColor.WithAlpha( 1f - t );
		}

		if ( _light.IsValid() )
			_light.Radius = MathX.Lerp( 320f, 10f, t );

		if ( t >= 1f )
			GameObject.Destroy();
	}
}

/// <summary>
/// Glowing fading speed-trail puff spawned behind players during a Dash.
/// </summary>
public sealed class DashTrailPuffFx : Component
{
	public Color PuffColor { get; set; } = new( 0.22f, 0.85f, 1f, 0.8f );
	public float Duration { get; set; } = 0.28f;

	private ModelRenderer _renderer;
	private TimeSince _elapsed;

	protected override void OnStart()
	{
		_elapsed = 0f;
		_renderer = GameObject.AddComponent<ModelRenderer>();
		_renderer.Model = Model.Sphere;
		_renderer.MaterialOverride = Material.Load( "materials/default.vmat" );
		_renderer.Tint = PuffColor;
		LocalScale = new Vector3( 0.42f );
	}

	protected override void OnUpdate()
	{
		var t = (_elapsed / Duration).Clamp( 0f, 1f );
		LocalScale = new Vector3( MathX.Lerp( 0.42f, 0.06f, t ) );
		WorldPosition += Vector3.Up * (22f * Time.Delta);

		if ( _renderer.IsValid() )
			_renderer.Tint = PuffColor.WithAlpha( (1f - t) * 0.72f );

		if ( t >= 1f )
			GameObject.Destroy();
	}
}

/// <summary>
/// Tiny glowing rising spark/ember for bomb fuses and rising lava ambience.
/// </summary>
public sealed class FloatingSparkFx : Component
{
	public Color SparkColor { get; set; } = new( 1f, 0.75f, 0.12f, 1f );
	public float RiseSpeed { get; set; } = 95f;
	public float Duration { get; set; } = 0.65f;

	private ModelRenderer _renderer;
	private Vector3 _drift;
	private TimeSince _elapsed;

	protected override void OnStart()
	{
		_elapsed = 0f;
		_drift = new Vector3( Random.Shared.Float( -45f, 45f ), Random.Shared.Float( -45f, 45f ), RiseSpeed );
		_renderer = GameObject.AddComponent<ModelRenderer>();
		_renderer.Model = Model.Cube;
		_renderer.MaterialOverride = Material.Load( "materials/default.vmat" );
		_renderer.Tint = SparkColor;
		LocalScale = new Vector3( 0.11f );
	}

	protected override void OnUpdate()
	{
		var t = (_elapsed / Duration).Clamp( 0f, 1f );
		WorldPosition += _drift * Time.Delta;
		LocalRotation *= new Angles( 180f * Time.Delta, 240f * Time.Delta, 0f ).ToRotation();
		LocalScale = new Vector3( MathX.Lerp( 0.12f, 0.02f, t ) );

		if ( _renderer.IsValid() )
			_renderer.Tint = SparkColor.WithAlpha( 1f - t );

		if ( t >= 1f )
			GameObject.Destroy();
	}
}
