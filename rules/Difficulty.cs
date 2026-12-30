namespace Apoptosis.Rules;

public sealed record Level
{
	public required string Id { get; init; }
	public required string Label { get; init; }
	public required string Condition { get; init; } // how the patient's chart puts it
	public required double[] Color { get; init; }
	public required double Count { get; init; } // number of enemies
	public required double Health { get; init; }
	public required double Harm { get; init; } // damage to players and organ
	public required double Speed { get; init; }
	public required double Regain { get; init; } // share of the lost organ health that comes back between waves
	public required double Dna { get; init; } // per kill
}

// How hard a match is: the organ's own toughness (Stages) times the bed's.
// Harder means more enemies first, and a little tougher and faster ones second.
public static class Difficulty
{
	public static readonly Level[] List =
	[
		new()
		{
			Id = "easy",
			Label = "EASY",
			Condition = "STABLE",
			Color = [0.5, 0.92, 0.68],
			Count = 1,
			Health = 1,
			Harm = 1,
			Speed = 1,
			Regain = 0.5,
			Dna = 1.65,
		},
		new()
		{
			Id = "medium",
			Label = "MEDIUM",
			Condition = "SERIOUS",
			Color = [1, 0.78, 0.36],
			Count = 1.3,
			Health = 1.1,
			Harm = 1.1,
			Speed = 1.03,
			Regain = 0.25,
			Dna = 1.9,
		},
		new()
		{
			Id = "hard",
			Label = "HARD",
			Condition = "CRITICAL",
			Color = [1, 0.38, 0.4],
			Count = 1.7,
			Health = 1.25,
			Harm = 1.2,
			Speed = 1.06,
			Regain = 0,
			Dna = 1.95,
		},
	];

	// The numbers for one organ on one bed. An unknown id counts as easy.
	public static Level Of(string stageId, string? id = null)
	{
		var bed = List.FirstOrDefault(l => l.Id == id) ?? List[0];
		var organ = Stages.GetById(stageId).Tough;
		return bed with
		{
			Count = bed.Count * organ.Count,
			Health = bed.Health * organ.Health,
			Harm = bed.Harm * organ.Harm,
			Speed = bed.Speed * organ.Speed,
			Dna = bed.Dna * organ.Dna,
		};
	}
}
