namespace SidetronGameHub;

/// <summary>
/// Serializable persistent player profile stored via s&box FileSystem.Data.
/// Preserves Lifetime Global Points, wins, unlocked cosmetics, and equipped avatar loadout.
/// </summary>
public sealed class PlayerProfileData
{
	public int LifetimeGlobalPoints { get; set; }
	public int TotalWins { get; set; }
	public string EquippedSkinId { get; set; } = "skin_sky";
	public string EquippedHatId { get; set; } = "hat_none";
	public string EquippedTrailId { get; set; } = "trail_none";
	public List<string> UnlockedIds { get; set; } = new() { "skin_sky", "skin_mint", "hat_none", "trail_none" };
}

/// <summary>
/// Saves and loads persistent Sidetron Game Hub profiles cleanly using sandbox-safe FileSystem.Data.
/// </summary>
public static class ProfileStorage
{
	private const string Folder = "sidetron_profiles";

	private static string GetPath( string profileKey )
	{
		var safe = new string( (profileKey ?? "local").Where( c => char.IsLetterOrDigit( c ) || c == '_' || c == '-' ).ToArray() );
		if ( string.IsNullOrEmpty( safe ) ) safe = "local";
		return $"{Folder}/{safe}.json";
	}

	public static PlayerProfileData Load( string profileKey )
	{
		try
		{
			var path = GetPath( profileKey );
			if ( FileSystem.Data.FileExists( path ) )
			{
				var loaded = FileSystem.Data.ReadJson<PlayerProfileData>( path );
				if ( loaded is not null )
				{
					loaded.UnlockedIds ??= new();
					EnsureDefaults( loaded );
					return loaded;
				}
			}
		}
		catch ( Exception ex )
		{
			Log.Warning( $"[SidetronGameHub] Could not load profile {profileKey}: {ex.Message}" );
		}

		var fresh = new PlayerProfileData();
		EnsureDefaults( fresh );
		return fresh;
	}

	public static void Save( string profileKey, PlayerProfileData profile )
	{
		if ( profile is null ) return;

		try
		{
			if ( !FileSystem.Data.DirectoryExists( Folder ) )
				FileSystem.Data.CreateDirectory( Folder );

			FileSystem.Data.WriteJson( GetPath( profileKey ), profile );
		}
		catch ( Exception ex )
		{
			Log.Warning( $"[SidetronGameHub] Could not save profile {profileKey}: {ex.Message}" );
		}
	}

	private static void EnsureDefaults( PlayerProfileData p )
	{
		foreach ( var def in new[] { "skin_sky", "skin_mint", "hat_none", "trail_none" } )
		{
			if ( !p.UnlockedIds.Contains( def ) )
				p.UnlockedIds.Add( def );
		}
	}
}
