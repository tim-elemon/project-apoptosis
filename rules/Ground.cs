namespace Apoptosis.Rules;

// The resting height of each organ's floor. Enemies swim above it, wherever the living floor is right now.
public static class Ground
{
	public static double FloorY(string stageId, double x, double z)
	{
		var phase = stageId == "lungs" ? 1.4 : stageId == "liver" ? 2.6 : 0.3;
		var dist = Math.Sqrt(x * x + z * z);
		var y = Math.Clamp((dist - 24) / 240, 0, 1) * 11.5
			+ Math.Sin(x * 0.032 + phase) * Math.Cos(z * 0.030 - phase) * 5.2
			+ Math.Sin((x + z) * 0.022 + phase * 0.7) * 3.4
			+ Math.Max(0, 1 - dist / 28) * 3.5;
		return stageId switch
		{
			// Two shallow basins with the bronchial saddle between them.
			"lungs" => y - 4.2 * Math.Exp(-((x + 160) * (x + 160) + z * z) / 16000) - 4.2 * Math.Exp(-((x - 160) * (x - 160) + z * z) / 16000)
				+ Math.Exp(-x * x / 1800) * Math.Clamp((Math.Abs(z) - 24) / 60, 0, 1) * 7.5,
			// The ridge between the two lobes.
			"liver" => y + Math.Exp(-(x + 28) * (x + 28) / 1400) * Math.Clamp((Math.Abs(z) - 26) / 55, 0, 1) * 6.5,
			_ => y,
		};
	}
}
