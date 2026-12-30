namespace Apoptosis.Rules;

public sealed record Objective
{
	public required string Id { get; init; }
	public required string Name { get; init; }
	public required string Goal { get; init; }
}

// The tasks that come with some waves. Their numbers are in Tuning.Objectives.
public static class Objectives
{
	public static readonly Objective[] List =
	[
		new() { Id = "second_front", Name = "SECOND FRONT", Goal = "Protect the lymph node" },
		new() { Id = "hemorrhage", Name = "HEMORRHAGE", Goal = "Close the wounds by hand, or shoot them shut" },
		new() { Id = "oxygen_run", Name = "OXYGEN RUN", Goal = "Carry red blood cells from the arteries to the organ" },
		new() { Id = "tumor", Name = "TUMOR", Goal = "Kill every tumor cell, also where it spreads to" },
		new()
		{
			Id = "gene_splice",
			Name = "GENE SPLICE",
			Goal = "Bring the strand its partners: C with G, A with T (in RNA: A with U)",
		},
		new()
		{
			Id = "nerve_relay",
			Name = "NERVE RELAY",
			Goal = "Carry the signal from nerve to nerve before it fades",
		},
		new() { Id = "plaque", Name = "PLAQUE", Goal = "Break the deposits. They grow back when you stop shooting" },
		new() { Id = "pacemaker", Name = "PACEMAKER", Goal = "Stay close to it, and jump over its beats" },
	];

	public static Objective? GetById(string id) => List.FirstOrDefault(o => o.Id == id);

	// One that has not come up in this match. `roll` is a random number from 0 to 1.
	public static Objective? Choose(IReadOnlySet<string> used, double roll)
	{
		if (GetById(Tuning.Objectives.Only) is { } only)
			return only;
		var left = List.Where(o => !used.Contains(o.Id)).ToArray();
		return left.Length == 0 ? null : left[Math.Clamp((int)Math.Ceiling(roll * left.Length), 1, left.Length) - 1];
	}
}
