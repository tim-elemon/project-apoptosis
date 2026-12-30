namespace Apoptosis.Rules;

// Who waits at a patient's bed, and for how long.
public static class Boarding
{
	public const int Max = 4;

	// Players who were already waiting keep their place; newcomers fill what is left.
	public static List<int> Roster(IReadOnlyCollection<int> waiting, IReadOnlyCollection<int> onPad) =>
		[.. waiting.Where(onPad.Contains), .. onPad.Except(waiting).Take(Math.Max(0, Max - waiting.Count(onPad.Contains)))];

	// Seconds left, or null while nobody waits. 0 means: go.
	public static double? Tick(double? left, int count, double dt, double wait, double fullWait)
	{
		if (count == 0)
			return null;
		var now = left - dt ?? wait;
		if (count >= Max)
			now = Math.Min(now, fullWait);
		return Math.Max(0, now);
	}

	public static string Sign(int count, double? left) =>
		left is { } seconds ? $"{count}/{Max} · Entering patient in {Math.Ceiling(seconds):0}" : "Step up to enter";
}
