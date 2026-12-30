namespace Apoptosis.Tests;

public class CombatMathTests
{
	[Fact]
	public void Uneven_arrival_never_drops_a_shot()
	{
		var last = 0.0;
		for (var shot = 1; shot <= 50; shot++)
			last = Assert.NotNull(CombatMath.AcceptShot(shot * 0.07 + (shot % 2 == 0 ? 0.02 : -0.02), last, 0.07));
	}

	[Fact]
	public void Spamming_cannot_beat_the_rate_of_the_weapon()
	{
		double last = 0;
		var accepted = 0;
		for (var tick = 1; tick <= 1000; tick++)
			if (CombatMath.AcceptShot(tick * 0.01, last, 0.1) is { } stored)
			{
				last = stored;
				accepted++;
			}
		Assert.True(accepted <= 101, $"{accepted} shots in 10 s");
	}

	[Fact]
	public void Enemies_swim_around_cover_and_over_low_mounds()
	{
		var (x, y, z) = CombatMath.SteerAroundObstacles(0, 10, 14, 0, 0, -30, [new(0, 0, 10, 18)], 1);
		Assert.True(Math.Abs(x) > 0.2 && y > 0.1);
		Assert.Equal(1, x * x + y * y + z * z, 0.01);
	}

	[Fact]
	public void Cover_does_not_protect_someone_who_stands_in_it()
	{
		var (x, _, z) = CombatMath.SteerAroundObstacles(0, 10, 14, 0, 0, -8, [new(0, 0, 10, 38)], 1);
		Assert.True(Math.Abs(x) < 0.01 && z < -0.99);
	}

	[Fact]
	public void The_nearest_player_in_range_is_the_target()
	{
		Assert.Equal(1, CombatMath.PickEnemyTarget(0, 0, [(30, 0, 24), (35, 0, 42)]));
		Assert.Null(CombatMath.PickEnemyTarget(0, 0, [(30, 0, 24)]));
		Assert.Equal(0, CombatMath.PickEnemyTarget(0, 0, [(30, 0, 24)], sees: 36));
	}
}
