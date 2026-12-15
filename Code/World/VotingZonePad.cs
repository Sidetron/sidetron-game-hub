namespace SidetronGameHub;

/// <summary>
/// Physical floor zone in the Sidetron Hub Plaza: walking onto this glowing pad casts
/// your vote for Vote Slot 0..3 during HubPhase.Voting (or opens Wardrobe if IsWardrobePad).
/// </summary>
[Title( "Voting Zone Pad" )]
[Category( "Sidetron Game Hub" )]
[Icon( "how_to_vote" )]
public sealed class VotingZonePad : Component
{
	[Property] public int SlotIndex { get; set; }
	[Property] public bool IsWardrobePad { get; set; }
	[Property] public float TriggerRadius { get; set; } = 105f;

	private ModelRenderer _renderer;
	private PointLight _light;
	private bool _localWasInside;

	protected override void OnAwake()
	{
		_renderer = Components.Get<ModelRenderer>();
		_light = Components.Get<PointLight>();
	}

	protected override void OnUpdate()
	{
		if ( Scene.IsEditor )
			return;

		var gm = GameHubManager.Instance;
		var local = HubPlayer.Local;

		if ( IsWardrobePad )
		{
			UpdateWardrobePad( local );
			return;
		}

		if ( !gm.IsValid() )
			return;

		var options = gm.GetVoteOptions();
		var active = gm.Phase == HubPhase.Voting && SlotIndex >= 0 && SlotIndex < options.Count;

		if ( _renderer.IsValid() )
		{
			if ( active )
			{
				var info = MinigameCatalog.Get( options[SlotIndex].Game );
				var baseCol = Color.Parse( info.AccentHex ) ?? Color.Cyan;
				var pulse = 0.78f + 0.22f * MathF.Sin( Time.Now * 5f + SlotIndex );
				_renderer.Tint = baseCol * pulse;
				if ( _light.IsValid() )
				{
					_light.Enabled = true;
					_light.LightColor = baseCol;
				}
			}
			else
			{
				_renderer.Tint = new Color( 0.18f, 0.22f, 0.32f, 1f );
				if ( _light.IsValid() )
					_light.Enabled = false;
			}
		}

		if ( !active || !local.IsValid() || local.IsSpectating )
		{
			_localWasInside = false;
			return;
		}

		var delta = (local.WorldPosition - WorldPosition).WithZ( 0f );
		var inside = delta.Length <= TriggerRadius && MathF.Abs( local.WorldPosition.z - WorldPosition.z ) < 80f;

		if ( inside && !_localWasInside )
		{
			_localWasInside = true;
			if ( local.VotedSlot != SlotIndex )
			{
				HubAudioManager.PlayUi( HubAudioManager.SfxVoteClick, 1.15f );
				HubVfx.SpawnEnergyRing( Scene, WorldPosition + Vector3.Up * 14f, _renderer.IsValid() ? _renderer.Tint : Color.Cyan, 3.6f, 0.35f );
				gm.RequestVoteSlot( local.GameObject.Id, SlotIndex );
			}
		}
		else if ( !inside )
		{
			_localWasInside = false;
		}
	}

	private void UpdateWardrobePad( HubPlayer local )
	{
		if ( _renderer.IsValid() )
		{
			var pulse = 0.8f + 0.2f * MathF.Sin( Time.Now * 4f );
			_renderer.Tint = new Color( 0.98f, 0.78f, 0.16f, 1f ) * pulse;
		}

		if ( !local.IsValid() || local.IsSpectating )
		{
			_localWasInside = false;
			return;
		}

		var delta = (local.WorldPosition - WorldPosition).WithZ( 0f );
		var inside = delta.Length <= TriggerRadius && MathF.Abs( local.WorldPosition.z - WorldPosition.z ) < 80f;

		if ( inside && !_localWasInside )
		{
			_localWasInside = true;
			local.SetWardrobeOpen( true );
		}
		else if ( !inside )
		{
			_localWasInside = false;
		}
	}
}
