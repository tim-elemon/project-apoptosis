namespace Apoptosis.Tests;

// The living arena: every organ moves differently, neighbours rise while others sink, and the floor never drops
// faster than gravity, so feet stay on it.
public class OrganMotionTests
{
	private const double Dt = 1.0 / 60;
	private const double Gravity = 196;

	public static TheoryData<string> Organs => ["heart", "lungs", "liver"];

	[Theory]
	[MemberData(nameof(Organs))]
	public void The_floor_moves_but_never_leaves_the_feet(string organ)
	{
		double fastest = 0, hardest = 0, centre = 0;
		foreach (var (x, z) in new[] { (0, 0), (30, 28), (70, -40), (-110, 60), (-60, -140), (170, 20) })
			for (var i = 1; i <= 60 * 30; i++)
			{
				double At(int step) => OrganMotion.FloorHeight(organ, x, z, 1e6 + (i + step) * Dt); // a match that runs for days
				double a = At(0), b = At(1), c = At(2);
				fastest = Math.Max(fastest, Math.Abs(b - a) / Dt);
				hardest = Math.Max(hardest, Math.Abs(c - 2 * b + a) / Dt / Dt);
				if (x == 0)
					centre = Math.Max(centre, Math.Abs(a));
			}
		Assert.InRange(fastest, 3, 25);
		Assert.True(hardest < Gravity, $"the floor drops away from the feet: {hardest}");
		Assert.True(centre < 1, $"the organ's pedestal moves {centre}");
	}

	[Theory]
	[MemberData(nameof(Organs))]
	public void Some_ground_rises_while_other_ground_sinks(string organ)
	{
		int rising = 0, sinking = 0;
		for (var x = -180; x <= 180; x += 20)
			for (var z = -180; z <= 180; z += 20)
			{
				var step = OrganMotion.FloorHeight(organ, x, z, 50.1) - OrganMotion.FloorHeight(organ, x, z, 50);
				rising += step > 0.1 ? 1 : 0;
				sinking += step < -0.1 ? 1 : 0;
			}
		Assert.True(rising > 30 && sinking > 30, $"{rising}/{sinking}");
	}

	[Theory]
	[MemberData(nameof(Organs))]
	public void Walls_and_ceiling_swing_and_the_wall_has_no_seam(string organ)
	{
		var times = Enumerable.Range(1, 600).Select(i => i / 20.0).ToArray();
		var wall = times.Select(t => OrganMotion.Offset(organ, OrganMotion.Kind.Wall, 180, 40, 0, t).X).ToArray();
		var ceiling = times.Select(t => OrganMotion.Offset(organ, OrganMotion.Kind.Ceiling, 180, 40, 0, t).Y).ToArray();
		Assert.InRange(wall.Max() - wall.Min(), 6, 24);
		Assert.InRange(ceiling.Max() - ceiling.Min(), 6, 24);

		var a = OrganMotion.Offset(organ, OrganMotion.Kind.Wall, -180, 40, 0.001, 7);
		var b = OrganMotion.Offset(organ, OrganMotion.Kind.Wall, -180, 40, -0.001, 7);
		Assert.True(Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y) + Math.Abs(a.Z - b.Z) < 0.01);
	}

	[Fact]
	public void A_lung_empties_completely_and_a_heart_rests_between_beats()
	{
		Assert.Equal(1, OrganMotion.Pulse("lungs", 3.4));
		Assert.True(OrganMotion.Pulse("lungs", 6.9) < 0.001);
		Assert.True(OrganMotion.Pulse("heart", 0.25) > 0.99);
		Assert.Equal(0, OrganMotion.Pulse("heart", 1.3));
	}

	[Fact]
	public void Floor_layouts_stay_within_six_studs()
	{
		for (var x = -200; x <= 200; x += 10)
			for (var z = -200; z <= 200; z += 10)
				for (var layout = 2; layout <= 4; layout++)
					Assert.InRange(OrganMotion.Relief(layout, x, z), -6, 6);
	}
}
