namespace Apoptosis.Rules;

// How each organ moves, as pure functions of place and shared match time, so every player and the host agree
// without sending anything. Heart: lub-dub that ripples outward while the walls squeeze and wring.
// Lungs: the whole room fills and empties. Liver: slow uneven waves crawling through the tissue.
public static class OrganMotion
{
	public enum Kind { Floor, Wall, Ceiling }

	private const double Heartbeat = 1.7;
	private const double Breath = 7.5;

	private static double Ease(double u)
	{
		u = Math.Clamp(u, 0, 1);
		return u * u * (3 - 2 * u);
	}

	private static double Thump(double t, double start, double width)
	{
		var u = (t - start) / width;
		return u <= 0 || u >= 1 ? 0 : Math.Pow(Math.Sin(u * Math.PI), 2);
	}

	// The rest of t / length, never negative: a beat that ripples outward asks for times before 0.
	private static double Within(double t, double length) => t - Math.Floor(t / length) * length;

	// The organ's own rhythm from 0 to 1. Also drives the glow of the veins and the heart model.
	public static double Pulse(string stageId, double t)
	{
		if (stageId == "lungs")
		{
			var b = Within(t, Breath);
			return b < 3.7 ? Ease(b / 3.2) : 1 - Ease((b - 3.7) / 2.6);
		}
		if (stageId == "liver")
			return 0.5 + 0.5 * Math.Sin(t * 0.9);
		var u = Within(t, Heartbeat);
		return Thump(u, 0, 0.5) + 0.6 * Thump(u, 0.5, 0.5);
	}

	// Calm under the organ, full strength from about 45 studs out.
	private static double Reach(double x, double z) => 0.12 + 0.88 * Ease((Math.Sqrt(x * x + z * z) - 10) / 34);

	// Four floor layouts; the arena moves to the next one between waves. Layout 1 is the plain floor.
	public static double Relief(int layout, double x, double z)
	{
		if (layout == 1)
			return 0;
		var turn = layout * 1.9;
		var along = x * Math.Cos(turn) + z * Math.Sin(turn);
		var across = z * Math.Cos(turn) - x * Math.Sin(turn);
		return Reach(x, z) * (3.6 * Math.Sin(along * 0.034 + turn) + 2.4 * Math.Cos(across * 0.047 - turn));
	}

	public static double FloorHeight(string stageId, double x, double z, double t)
	{
		double move;
		if (stageId == "lungs")
			move = 1
				- 2.4 * Pulse(stageId, t)
				+ 3.2 * Math.Sin(x * 0.05 + 0.8 * Math.Sin(z * 0.03) - t * 0.95)
				+ 1.6 * Math.Sin(z * 0.07 + t * 1.3);
		else if (stageId == "liver")
			move = 3.6 * Math.Sin(x * 0.06 + z * 0.025 - t * 1.05) + 2.2 * Math.Sin(z * 0.075 - x * 0.03 + t * 1.45);
		else
			move = 2.2 * Pulse(stageId, t - Math.Sqrt(x * x + z * z) / 140)
				+ 2.6 * Math.Sin(x * 0.055 + z * 0.03 - t * 1.1)
				+ 1.5 * Math.Sin(z * 0.06 - x * 0.025 + t * 0.85);
		return move * Reach(x, z);
	}

	// Offset of a piece of flesh from its resting place.
	public static (double X, double Y, double Z) Offset(string stageId, Kind kind, double x, double y, double z, double t)
	{
		var squirm = stageId == "liver" ? 2 : 1.1;
		if (kind == Kind.Floor)
		{
			var r = Reach(x, z);
			return (squirm * r * Math.Sin(z * 0.05 + t * 0.7),
				FloorHeight(stageId, x, z, t),
				squirm * r * Math.Cos(x * 0.05 + t * 0.6));
		}

		var pulse = Pulse(stageId, t);
		if (kind == Kind.Ceiling)
		{
			var down = stageId switch
			{
				"lungs" => 6 - 13 * pulse + 2 * Math.Sin(x * 0.04 + t * 1.1),
				"liver" => 5 * Math.Sin(x * 0.035 - t * 0.9) + 3.5 * Math.Sin(z * 0.045 + t * 1.2),
				_ => 7 * pulse + 3 * Math.Sin(x * 0.03 + z * 0.02 + t * 0.8),
			};
			return (squirm * 1.5 * Math.Sin(z * 0.04 + t * 0.6), -down, squirm * 1.5 * Math.Cos(x * 0.04 + t * 0.5));
		}

		var dist = Math.Max(1, Math.Sqrt(x * x + z * z));
		var angle = Math.Atan2(z, x);
		double inward, around;
		if (stageId == "lungs")
		{
			inward = 4 - 9 * pulse + 1.8 * Math.Sin(4 * angle + y * 0.08 + t * 1.1);
			around = Math.Sin(3 * angle - y * 0.05 + t * 0.7);
		}
		else if (stageId == "liver")
		{
			inward = 4.5 * Math.Sin(3 * angle + y * 0.045 - t * 1.25) + 2.5 * Math.Sin(5 * angle - y * 0.07 + t * 0.85);
			around = 3 * Math.Sin(2 * angle + y * 0.06 + t * 0.9);
		}
		else
		{
			inward = 6 * Pulse(stageId, t - y / 260) - 1.5 + 2.2 * Math.Sin(2 * angle + y * 0.05 - t * 0.9);
			around = 3.5 * pulse * (y / 60 - 1); // top and bottom twist against each other
		}
		double nx = x / dist, nz = z / dist;
		return (-nx * inward - nz * around,
			squirm * Math.Sin(2 * angle + y * 0.04 + t * 0.8),
			-nz * inward + nx * around);
	}
}
