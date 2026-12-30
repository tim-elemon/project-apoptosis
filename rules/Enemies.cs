namespace Apoptosis.Rules;

public enum AttackKind { Melee, Ranged }

// What an enemy does besides swimming and biting. Numbers in Tuning.Enemies.
public enum Trait { None, Burst, Charge, Split, Divide }

public sealed record Enemy
{
	public required string Id { get; init; }
	public required string Label { get; init; }
	public required string Species { get; init; }
	public required double Hp { get; init; }
	public required double Speed { get; init; }
	public required double OrganDamage { get; init; }
	public required double PlayerDamage { get; init; }
	public required double AttackCooldown { get; init; }
	public required AttackKind AttackKind { get; init; }
	public required double RangedRange { get; init; }
	public required double RangedDamage { get; init; }
	public required double RangedOrganDamage { get; init; }
	public required double SizeScale { get; init; }
	public required double[] Color { get; init; }
	public required string Asset { get; init; } // its model, by the name in docs/reference/model_sizes.txt
	public required double[] Body { get; init; } // hitbox before SizeScale; one number is a ball
	public required double[] Weak { get; init; } // weak point: height, how far forward, size
	public bool Rod { get; init; } // swims like a rod
	public bool Tail { get; init; } // long enough to be shot at
	public Trait Trait { get; init; }
	public double Sees { get; init; } // hunts players: notices them from this many studs further away
	public int? Pack { get; init; } // this many come out of a hole together and take one place in the wave
	public double? Worth { get; init; } // of a whole kill, for DNA and kill counts
	public string? Kin { get; init; } // shares the B-Cell's mark with this species
}

public sealed record Fatality
{
	public required string Headline { get; init; }
	public required string Detail { get; init; }
}

// Scientifically accurate pathogens, spread over heart, lungs and liver.
public static class Enemies
{
	public static readonly Dictionary<string, Enemy> All =
	new()
	{
		["EColi"] = new()
		{
			Id = "EColi",
			Label = "E. COLI",
			Species = "Escherichia coli (ranged skirmisher)",
			Hp = 50,
			Speed = 8.6,
			OrganDamage = 12,
			PlayerDamage = 8,
			AttackCooldown = 3.8,
			AttackKind = AttackKind.Ranged,
			RangedRange = 64,
			RangedDamage = 5,
			RangedOrganDamage = 7,
			SizeScale = 2.2,
			Color = [0.54, 0.24, 0.68],
			Asset = "EColiModel",
			Body = [2.2, 2.2, 4.4],
			Weak = [0.08, 1.85, 1.85],
			Rod = true,
			Tail = true,
		},
		["Staphylococcus"] = new()
		{
			Id = "Staphylococcus",
			Label = "STAPHYLOCOCCUS",
			Species = "Staphylococcus aureus (heavy melee)",
			Hp = 76,
			Speed = 6.6,
			OrganDamage = 22,
			PlayerDamage = 15,
			AttackCooldown = 1.2,
			AttackKind = AttackKind.Melee,
			RangedRange = 0,
			RangedDamage = 0,
			RangedOrganDamage = 0,
			SizeScale = 2.35,
			Color = [0.88, 0.70, 0.18],
			Asset = "StaphModel",
			Body = [3.2],
			Weak = [0.12, 1.35, 1.95],
		},
		["Streptococcus"] = new()
		{
			Id = "Streptococcus",
			Label = "STREPTOCOCCUS",
			Species = "Streptococcus pneumoniae (fast melee)",
			Hp = 46,
			Speed = 9.8,
			OrganDamage = 13,
			PlayerDamage = 10,
			AttackCooldown = 0.92,
			AttackKind = AttackKind.Melee,
			RangedRange = 0,
			RangedDamage = 0,
			RangedOrganDamage = 0,
			SizeScale = 2.2,
			Color = [0.36, 0.68, 0.86],
			Asset = "StrepModel",
			Body = [2.0, 2.0, 3.8],
			Weak = [0.08, 1.65, 1.70],
		},
		["Tuberculosis"] = new()
		{
			Id = "Tuberculosis",
			Label = "TUBERCULOSIS",
			Species = "Mycobacterium tuberculosis (ranged mortar)",
			Hp = 98,
			Speed = 5.8,
			OrganDamage = 18,
			PlayerDamage = 12,
			AttackCooldown = 4.4,
			AttackKind = AttackKind.Ranged,
			RangedRange = 72,
			RangedDamage = 6,
			RangedOrganDamage = 9,
			SizeScale = 2.3,
			Color = [0.72, 0.84, 0.76],
			Asset = "TuberculosisModel",
			Body = [1.6, 1.6, 5.2],
			Weak = [0.08, 2.20, 1.55],
			Rod = true,
		},
		["Salmonella"] = new()
		{
			Id = "Salmonella",
			Label = "SALMONELLA",
			Species = "Salmonella enterica (flanking melee)",
			Hp = 48,
			Speed = 10.8,
			OrganDamage = 16,
			PlayerDamage = 12,
			AttackCooldown = 0.88,
			AttackKind = AttackKind.Melee,
			RangedRange = 0,
			RangedDamage = 0,
			RangedOrganDamage = 0,
			SizeScale = 2.2,
			Color = [0.88, 0.42, 0.24],
			Asset = "SalmonellaModel",
			Body = [2.0, 2.0, 4.2],
			Weak = [0.08, 1.78, 1.70],
			Rod = true,
			Tail = true,
		},
		["Klebsiella"] = new()
		{
			Id = "Klebsiella",
			Label = "KLEBSIELLA",
			Species = "Klebsiella pneumoniae (acid spitter)",
			Hp = 90,
			Speed = 6.8,
			OrganDamage = 18,
			PlayerDamage = 13,
			AttackCooldown = 4.0,
			AttackKind = AttackKind.Ranged,
			RangedRange = 56,
			RangedDamage = 6,
			RangedOrganDamage = 8,
			SizeScale = 2.35,
			Color = [0.62, 0.76, 0.32],
			Asset = "KlebsiellaModel",
			Body = [2.8, 2.8, 4.8],
			Weak = [0.10, 2.05, 1.95],
		},
		["Influenza"] = new()
		{
			Id = "Influenza",
			Label = "INFLUENZA",
			Species = "Influenza A virus (swarm)",
			Hp = 16,
			Speed = 15,
			OrganDamage = 5,
			PlayerDamage = 5,
			AttackCooldown = 1.0,
			AttackKind = AttackKind.Melee,
			RangedRange = 0,
			RangedDamage = 0,
			RangedOrganDamage = 0,
			SizeScale = 1.15,
			Color = [0.12, 0.68, 0.64],
			Asset = "InfluenzaModel",
			Body = [3.2],
			Weak = [0.05, 1.20, 1.90],
			Pack = 4,
			Worth = 0.25,
		},
		["Aspergillus"] = new()
		{
			Id = "Aspergillus",
			Label = "ASPERGILLUS",
			Species = "Aspergillus fumigatus (bursts into spores)",
			Hp = 58,
			Speed = 12.5,
			OrganDamage = 26,
			PlayerDamage = 24,
			AttackCooldown = 1.0,
			AttackKind = AttackKind.Melee,
			RangedRange = 0,
			RangedDamage = 0,
			RangedOrganDamage = 0,
			SizeScale = 2.1,
			Color = [0.36, 0.58, 0.44],
			Asset = "AspergillusModel",
			Body = [3.4, 3.4, 4.0],
			Weak = [0.05, 1.65, 1.90],
			Trait = Trait.Burst,
			Sees = 36,
		},
		["Entamoeba"] = new()
		{
			Id = "Entamoeba",
			Label = "ENTAMOEBA",
			Species = "Entamoeba histolytica (giant)",
			Hp = 300,
			Speed = 4.8,
			OrganDamage = 60,
			PlayerDamage = 30,
			AttackCooldown = 1.6,
			AttackKind = AttackKind.Melee,
			RangedRange = 0,
			RangedDamage = 0,
			RangedOrganDamage = 0,
			SizeScale = 2.7,
			Color = [0.40, 0.36, 0.78],
			Asset = "EntamoebaModel",
			Body = [5.6, 3.4, 5.0],
			Weak = [0.10, 2.20, 2.10],
			Worth = 2,
		},
		["Candida"] = new()
		{
			Id = "Candida",
			Label = "CANDIDA",
			Species = "Candida albicans (splits into buds)",
			Hp = 70,
			Speed = 7.6,
			OrganDamage = 18,
			PlayerDamage = 12,
			AttackCooldown = 1.1,
			AttackKind = AttackKind.Melee,
			RangedRange = 0,
			RangedDamage = 0,
			RangedOrganDamage = 0,
			SizeScale = 2.2,
			Color = [0.94, 0.84, 0.68],
			Asset = "CandidaModel",
			Body = [3.0, 3.0, 4.0],
			Weak = [0.05, 1.80, 1.80],
			Trait = Trait.Split,
			Worth = 0.5,
		},
		["CandidaBud"] = new()
		{
			Id = "CandidaBud",
			Kin = "Candida",
			Label = "BUD",
			Species = "Candida albicans (bud)",
			Hp = 18,
			Speed = 11.5,
			OrganDamage = 6,
			PlayerDamage = 6,
			AttackCooldown = 1.0,
			AttackKind = AttackKind.Melee,
			RangedRange = 0,
			RangedDamage = 0,
			RangedOrganDamage = 0,
			SizeScale = 1.1,
			Color = [0.94, 0.84, 0.68],
			Asset = "CandidaModel",
			Body = [3.0, 3.0, 4.0],
			Weak = [0.05, 1.80, 1.80],
			Worth = 0.25,
		},
		["Trypanosoma"] = new()
		{
			Id = "Trypanosoma",
			Label = "TRYPANOSOMA",
			Species = "Trypanosoma cruzi (charges)",
			Hp = 64,
			Speed = 8.4,
			OrganDamage = 20,
			PlayerDamage = 18,
			AttackCooldown = 1.4,
			AttackKind = AttackKind.Melee,
			RangedRange = 0,
			RangedDamage = 0,
			RangedOrganDamage = 0,
			SizeScale = 2.0,
			Color = [0.20, 0.72, 0.42],
			Asset = "TrypanosomaModel",
			Body = [2.2, 2.2, 6.0],
			Weak = [0.05, 2.70, 1.60],
			Rod = true,
			Trait = Trait.Charge,
			Sees = 56,
		},
		// Only in the Tumor objective. It sits where it grew and divides (ObjectiveRules).
		["TumorCell"] = new()
		{
			Id = "TumorCell",
			Label = "TUMOR CELL",
			Species = "Carcinoma (divides)",
			Hp = 110, // two sniper shots to the body, one to the core
			Speed = 0,
			OrganDamage = 0,
			PlayerDamage = 12,
			AttackCooldown = 1.3,
			AttackKind = AttackKind.Melee,
			RangedRange = 0,
			RangedDamage = 0,
			RangedOrganDamage = 0,
			SizeScale = 2.4,
			Color = [0.62, 0.38, 0.72],
			Asset = "TumorModel",
			Body = [3.2],
			Weak = [0.05, 1.45, 1.80],
			Trait = Trait.Divide,
		},
	};

	private static readonly Dictionary<string, Fatality> Fatalities =
	new()
	{
		["Tuberculosis"] = new()
		{
			Headline = "The patient has died of tuberculosis",
			Detail = "Mycobacterium tuberculosis caused irreversible tissue cavitation and hypoxia.",
		},
		["EColi"] = new()
		{
			Headline = "The patient has died of E. coli sepsis",
			Detail = "Escherichia coli triggered acute bacteremia and systemic organ failure.",
		},
		["Staphylococcus"] = new()
		{
			Headline = "The patient has died of staphylococcal shock",
			Detail = "Staphylococcus aureus breached the tissue barrier, leading to acute necrosis.",
		},
		["Streptococcus"] = new()
		{
			Headline = "The patient has died of streptococcal infection",
			Detail = "Streptococcus pneumoniae induced fatal inflammatory consolidation.",
		},
		["Salmonella"] = new()
		{
			Headline = "The patient has died of systemic salmonellosis",
			Detail = "Salmonella enterica overwhelmed host defenses with invasive septic shock.",
		},
		["Klebsiella"] = new()
		{
			Headline = "The patient has died of Klebsiella infection",
			Detail = "Klebsiella pneumoniae caused rapid necrotizing tissue collapse.",
		},
		["Influenza"] = new()
		{
			Headline = "The patient has died of influenza",
			Detail = "Influenza A virus destroyed the airway lining, leading to respiratory failure.",
		},
		["Aspergillus"] = new()
		{
			Headline = "The patient has died of invasive aspergillosis",
			Detail = "Aspergillus fumigatus grew into the blood vessels and caused fatal hemorrhage.",
		},
		["TumorCell"] = new()
		{
			Headline = "The patient has died of cancer",
			Detail = "A malignant tumor outgrew the healthy tissue and took over the organ.",
		},
		["Hemorrhage"] = new()
		{
			Headline = "The patient has bled to death",
			Detail = "Too many open wounds led to hemorrhagic shock and circulatory collapse.",
		},
		["Entamoeba"] = new()
		{
			Headline = "The patient has died of an amoebic abscess",
			Detail = "Entamoeba histolytica dissolved the surrounding tissue until the abscess ruptured.",
		},
		["Candida"] = new()
		{
			Headline = "The patient has died of invasive candidiasis",
			Detail = "Candida albicans entered the bloodstream and seeded abscesses in several organs.",
		},
		["Trypanosoma"] = new()
		{
			Headline = "The patient has died of Chagas disease",
			Detail = "Trypanosoma cruzi destroyed the muscle fibers and caused fatal organ failure.",
		},
	};

	// What the report says when the organ dies, by the last enemy that hurt it.
	public static Fatality FatalityReport(string? enemyId) =>
		enemyId != null && Fatalities.TryGetValue(All.GetValueOrDefault(enemyId)?.Kin ?? enemyId, out var report)
			? report
			: new()
			{
				Headline = "The patient has succumbed to infection",
				Detail = "Pathogen load exceeded host immune containment capacity.",
			};
}
