namespace SidetronGameHub;

/// <summary>
/// Arena launch pad used across the Lobby Plaza and multiple minigame arenas.
/// </summary>
[Title( "Hub Jump Pad" )]
[Category( "Sidetron Game Hub" )]
[Icon( "arrow_upward" )]
public sealed class HubJumpPad : Component
{
	[Property] public float LaunchSpeed { get; set; } = 680f;
	[Property] public float ForwardBoost { get; set; } = 220f;
	[Property] public float TriggerRadius { get; set; } = 74f;
	[Property] public float Cooldown { get; set; } = 0.55f;

	private ModelRenderer _renderer;
	private Vector3 _baseScale;
	private Color _baseTint;
	private float _pulseAnim;
	private readonly Dictionary<Guid, TimeSince> _cooldowns = new();

	protected override void OnAwake()
	{
		_renderer = Components.Get<ModelRenderer>();
		_baseScale = LocalScale;
		_baseTint = _renderer.IsValid() ? _renderer.Tint : new Color( 0.1f, 0.92f, 0.95f, 1f );
	}

	protected override void OnUpdate()
	{
		if ( _pulseAnim > 0f )
		{
			_pulseAnim = MathF.Max( 0f, _pulseAnim - Time.Delta * 3.5f );
			var boost = 1f + MathF.Sin( _pulseAnim * MathF.PI ) * 0.25f;
			LocalScale = new Vector3( _baseScale.x * boost, _baseScale.y * boost, _baseScale.z * (1f + _pulseAnim * 1.3f) );
			if ( _renderer.IsValid() )
				_renderer.Tint = Color.Lerp( _baseTint, Color.White, _pulseAnim );
		}
		else
		{
			LocalScale = _baseScale;
			if ( _renderer.IsValid() )
				_renderer.Tint = _baseTint * (0.85f + 0.15f * MathF.Sin( Time.Now * 4f ));
		}
	}

	protected override void OnFixedUpdate()
	{
		if ( Scene.IsEditor )
			return;

		var padTop = WorldPosition + Vector3.Up * 12f;

		foreach ( var player in Scene.GetAllComponents<HubPlayer>() )
		{
			if ( !player.IsValid() || player.IsSpectating || player.IsProxy )
				continue;

			var delta = player.WorldPosition - padTop;
			if ( delta.x * delta.x + delta.y * delta.y > TriggerRadius * TriggerRadius )
				continue;

			if ( delta.z < -25f || delta.z > 58f )
				continue;

			if ( _cooldowns.TryGetValue( player.GameObject.Id, out var since ) && since < Cooldown )
				continue;

			_cooldowns[player.GameObject.Id] = 0f;

			var toCenter = (-WorldPosition).WithZ( 0f );
			var dir = toCenter.LengthSquared > 1f ? toCenter.Normal : Vector3.Forward;
			player.LaunchFromPad( dir * ForwardBoost + Vector3.Up * LaunchSpeed );
			_pulseAnim = 1f;

			HubAudioManager.PlayWorld( HubAudioManager.SfxJumpPad, WorldPosition );
			HubVfx.SpawnEnergyRing( Scene, WorldPosition + Vector3.Up * 14f, new Color( 0.12f, 0.94f, 1f, 1f ), 3.8f, 0.42f );
		}
	}
}
