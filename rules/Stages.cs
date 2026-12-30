namespace Apoptosis.Rules;

// `From`: first wave it shows up in. `Share`: weight among the melee, or among the ranged enemies, of a wave.
public sealed record Mix
{
	public required string Id { get; init; }
	public required int From { get; init; }
	public required double Share { get; init; }
}

// Multiplies the numbers of every bed in this organ (Difficulty).
public sealed record Toughness
{
	public required double Count { get; init; }
	public required double Health { get; init; }
	public required double Harm { get; init; }
	public required double Speed { get; init; }
	public required double Dna { get; init; }
}

public sealed record Stage
{
	public required string Id { get; init; }
	public required string OrganName { get; init; }
	public required string ShortLabel { get; init; }
	public required string Shape { get; init; }
	public required double OrganMaxHp { get; init; }
	public required double[] PadColor { get; init; }
	public required Mix[] Mix { get; init; }
	public required Toughness Tough { get; init; }
	public IEnumerable<string> Enemies => Mix.Select(m => m.Id);
}

public static class Stages
{
	// From the easiest organ to the hardest. The lobby shows them in this order, left to right.
	public static readonly Stage[] List =
	[
		new()
		{
			Id = "lungs",
			OrganName = "LUNGS (ALVEOLAR CAVERN)",
			ShortLabel = "LUNGS",
			Shape = "corridors",
			OrganMaxHp = 380,
			PadColor = [0.56, 0.72, 0.88],
			Mix = [
				new() { Id = "Streptococcus", From = 1, Share = 3 },
				new() { Id = "Staphylococcus", From = 1, Share = 3 },
				new() { Id = "Influenza", From = 3, Share = 1.2 },
				new() { Id = "Aspergillus", From = 6, Share = 1.5 },
				new() { Id = "Klebsiella", From = 2, Share = 1 },
				new() { Id = "Tuberculosis", From = 8, Share = 1 },
			],
			Tough = new() { Count = 1, Health = 1, Harm = 1, Speed = 1, Dna = 1 },
		},
		new()
		{
			Id = "liver",
			OrganName = "LIVER (HEPATIC SINUSOIDS)",
			ShortLabel = "LIVER",
			Shape = "hex_hall",
			OrganMaxHp = 400,
			PadColor = [0.72, 0.38, 0.22],
			Mix = [
				new() { Id = "Salmonella", From = 1, Share = 3 },
				new() { Id = "Staphylococcus", From = 1, Share = 2 },
				new() { Id = "Streptococcus", From = 1, Share = 2 },
				new() { Id = "Candida", From = 5, Share = 2 },
				new() { Id = "Entamoeba", From = 7, Share = 0.7 },
				new() { Id = "Klebsiella", From = 2, Share = 1 },
			],
			Tough = new() { Count = 1.1, Health = 1.1, Harm = 1.1, Speed = 1.04, Dna = 1.14 },
		},
		new()
		{
			Id = "heart",
			OrganName = "HEART (MYOCARDIUM)",
			ShortLabel = "HEART",
			Shape = "circular",
			OrganMaxHp = 360,
			PadColor = [0.86, 0.24, 0.34],
			Mix = [
				new() { Id = "Staphylococcus", From = 1, Share = 2.5 },
				new() { Id = "Streptococcus", From = 1, Share = 2.5 },
				new() { Id = "Salmonella", From = 3, Share = 2 },
				new() { Id = "Trypanosoma", From = 5, Share = 2 },
				new() { Id = "Candida", From = 7, Share = 1.5 },
				new() { Id = "EColi", From = 2, Share = 1 },
			],
			Tough = new() { Count = 1.2, Health = 1.2, Harm = 1.15, Speed = 1.08, Dna = 1.25 },
		},
	];

	public static Stage GetById(string id) => List.FirstOrDefault(s => s.Id == id) ?? List[0];
}
