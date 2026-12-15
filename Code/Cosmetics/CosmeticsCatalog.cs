namespace SidetronGameHub;

public enum CosmeticSlot
{
	Skin,
	Hat,
	Trail
}

public sealed record CosmeticItem(
	string Id,
	CosmeticSlot Slot,
	string Name,
	string Description,
	int UnlockPoints,
	Color PrimaryColor,
	string AccentHex
);

/// <summary>
/// Unlockable avatar skins/colors, 3D hats, and movement trails powered by persistent Global Points.
/// </summary>
public static class CosmeticsCatalog
{
	public static readonly IReadOnlyList<CosmeticItem> Skins = new List<CosmeticItem>
	{
		new( "skin_sky", CosmeticSlot.Skin, "Sky Blue", "Standard-Himmelblau", 0, new Color( 0.24f, 0.72f, 0.98f, 1f ), "#38bdf8" ),
		new( "skin_mint", CosmeticSlot.Skin, "Neon Mint", "Frisches Arcade-Grün", 0, new Color( 0.24f, 0.88f, 0.56f, 1f ), "#4ade80" ),
		new( "skin_sunset", CosmeticSlot.Skin, "Sunset Orange", "Feuriges Party-Orange", 150, new Color( 0.98f, 0.52f, 0.18f, 1f ), "#fb923c" ),
		new( "skin_gold", CosmeticSlot.Skin, "Gold Rush", "Glänzendes Champion-Gold", 350, new Color( 0.98f, 0.80f, 0.16f, 1f ), "#facc15" ),
		new( "skin_magenta", CosmeticSlot.Skin, "Hyper Pink", "Knalliges Cyber-Magenta", 600, new Color( 0.96f, 0.26f, 0.68f, 1f ), "#ec4899" ),
		new( "skin_violet", CosmeticSlot.Skin, "Plasma Violet", "Leuchtendes Plasma-Lila", 900, new Color( 0.66f, 0.34f, 0.98f, 1f ), "#a855f7" ),
		new( "skin_ruby", CosmeticSlot.Skin, "Royal Crimson", "Edles Rubinrot", 1400, new Color( 0.92f, 0.16f, 0.24f, 1f ), "#f43f5e" ),
		new( "skin_obsidian", CosmeticSlot.Skin, "Shadow Cyber", "Dunkles Stealth-Schwarz", 2200, new Color( 0.14f, 0.16f, 0.22f, 1f ), "#94a3b8" )
	};

	public static readonly IReadOnlyList<CosmeticItem> Hats = new List<CosmeticItem>
	{
		new( "hat_none", CosmeticSlot.Hat, "Kein Hut", "Klassischer Look ohne Kopfbedeckung", 0, Color.White, "#94a3b8" ),
		new( "hat_party", CosmeticSlot.Hat, "Party-Hütchen", "Bunter Party-Kegel für jede Runde", 200, new Color( 0.98f, 0.34f, 0.62f, 1f ), "#ec4899" ),
		new( "hat_visor", CosmeticSlot.Hat, "Cyber-Visor", "Leuchtendes Neon-Visier", 450, new Color( 0.14f, 0.92f, 1f, 1f ), "#22d3ee" ),
		new( "hat_tophat", CosmeticSlot.Hat, "Zylinder", "Eleganter schwarzer Zylinder mit Goldband", 750, new Color( 0.16f, 0.16f, 0.2f, 1f ), "#cbd5e1" ),
		new( "hat_viking", CosmeticSlot.Hat, "Wikinger-Hörner", "Kampfbereit für Sumo & Bumper-Arena", 1100, new Color( 0.78f, 0.80f, 0.86f, 1f ), "#e2e8f0" ),
		new( "hat_halo", CosmeticSlot.Hat, "Engels-Halo", "Schwebender goldener Heiligenschein", 1600, new Color( 1f, 0.90f, 0.28f, 1f ), "#fde047" ),
		new( "hat_crown", CosmeticSlot.Hat, "Sidetron-Krone", "Legendäre Champion-Krone", 2500, new Color( 1f, 0.82f, 0.12f, 1f ), "#facc15" )
	};

	public static readonly IReadOnlyList<CosmeticItem> Trails = new List<CosmeticItem>
	{
		new( "trail_none", CosmeticSlot.Trail, "Kein Trail", "Standard ohne Partikelspur", 0, Color.White, "#94a3b8" ),
		new( "trail_cyan", CosmeticSlot.Trail, "Cyber-Funken", "Leuchtend blaue Neon-Spur", 250, new Color( 0.18f, 0.88f, 1f, 1f ), "#38bdf8" ),
		new( "trail_fire", CosmeticSlot.Trail, "Flammen-Glut", "Heiße Funken hinter deinen Schritten", 550, new Color( 1f, 0.42f, 0.10f, 1f ), "#f97316" ),
		new( "trail_gold", CosmeticSlot.Trail, "Goldstaub", "Glitzernde Sieger-Partikel", 950, new Color( 1f, 0.84f, 0.16f, 1f ), "#facc15" ),
		new( "trail_pink", CosmeticSlot.Trail, "Plasma-Pink", "Knallige Synthwave-Spur", 1450, new Color( 0.98f, 0.28f, 0.74f, 1f ), "#ec4899" ),
		new( "trail_rainbow", CosmeticSlot.Trail, "Regenbogen-Prisma", "Farbwechselnde Legenden-Spur", 2400, new Color( 0.3f, 0.95f, 0.65f, 1f ), "#4ade80" )
	};

	public static CosmeticItem Find( string id )
	{
		foreach ( var s in Skins ) if ( s.Id == id ) return s;
		foreach ( var h in Hats ) if ( h.Id == id ) return h;
		foreach ( var t in Trails ) if ( t.Id == id ) return t;
		return null;
	}

	public static CosmeticItem GetSkin( string id ) => Skins.FirstOrDefault( s => s.Id == id ) ?? Skins[0];
	public static CosmeticItem GetHat( string id ) => Hats.FirstOrDefault( h => h.Id == id ) ?? Hats[0];
	public static CosmeticItem GetTrail( string id ) => Trails.FirstOrDefault( t => t.Id == id ) ?? Trails[0];
}
