using M = Apoptosis.Rules.Tuning.Movement;

namespace Apoptosis.Tests;

// Momentum survives turning, walls never swallow it, and the wall-slide-wall chain gains speed.
public class MoveMathTests
{
	private const double Dt = 1.0 / 60;

	private static double Len((double X, double Z) v) => Math.Sqrt(v.X * v.X + v.Z * v.Z);

	private static (double X, double Z) OnGround((double X, double Z) v, double wishX, double accel) =>
		MoveMath.Steer(v.X, v.Z, wishX, 0, M.RunSpeed, accel, M.GroundDrag, Dt);

	private static double StopTime(double speed)
	{
		var v = (X: speed, Z: 0.0);
		var t = 0.0;
		for (; Len(v) > 0.05; t += Dt)
			v = OnGround(v, 0, M.GroundStop);
		return t;
	}

	[Fact]
	public void Full_run_speed_comes_within_a_fifth_of_a_second()
	{
		var v = (X: 0.0, Z: 0.0);
		for (var i = 0; i < 12; i++)
			v = OnGround(v, 1, M.GroundAccel);
		Assert.Equal(M.RunSpeed, v.X, 0.05);
	}

	[Fact]
	public void Letting_go_coasts_longer_when_fast_but_never_a_whole_second()
	{
		Assert.InRange(StopTime(M.RunSpeed), 0.15, 0.4);
		Assert.InRange(StopTime(M.MaxSpeed), StopTime(M.RunSpeed) * 2, 1);
	}

	private static double AfterDash(double accel, double drag, double seconds)
	{
		var speed = M.DashSpeed;
		for (var i = 0; i < seconds / Dt; i++)
		{
			var before = speed;
			speed = MoveMath.Bleed(speed, M.MaxSpeed, M.OverDrag, Dt);
			speed = MoveMath.Steer(speed, 0, 1, 0, M.RunSpeed, accel, drag, Dt).X;
			Assert.True(before - speed < 4, $"a jolt: {before} to {speed}");
		}
		return speed;
	}

	[Fact]
	public void A_dash_flows_into_the_run_without_a_jolt()
	{
		Assert.True(AfterDash(M.GroundAccel, M.GroundDrag, 0.5) > M.RunSpeed * 1.6);
		Assert.True(AfterDash(M.GroundAccel, M.GroundDrag, 3) < M.RunSpeed * 1.15, "but it does fade");
		Assert.True(AfterDash(M.AirAccel, M.AirDrag, 1.5) > M.MaxSpeed * 0.8, "in the air almost all of it stays");
		Assert.Equal(20, MoveMath.Bleed(20, M.RunSpeed, M.GroundDrag, Dt));
	}

	[Fact]
	public void Turning_in_the_air_keeps_the_speed()
	{
		var v = (X: 70.0, Z: 0.01);
		for (var i = 0; i < 60; i++)
			v = MoveMath.Steer(v.X, v.Z, 0, 1, M.RunSpeed, M.AirAccel, M.AirDrag, Dt);
		Assert.True(v.Z > 70 - 32 * M.AirDrag && Math.Abs(v.X) < 1);
	}

	[Fact]
	public void Pulling_back_brakes_instead_of_turning_the_speed_around() =>
		Assert.Equal(70 - M.AirAccel * Dt, MoveMath.Steer(70, 0, -1, 0, M.RunSpeed, M.AirAccel, M.AirDrag, Dt).X, 0.05);

	[Fact]
	public void Walls_only_take_the_speed_into_them()
	{
		Assert.Equal((0, 20), MoveMath.Clip(-30, 20, 1, 0));
		Assert.Equal((30, 20), MoveMath.Clip(30, 20, 1, 0));
	}

	private static (double X, double Z) WallJump(double vz, double nx, double wishX, double wishZ) =>
		MoveMath.WallJump(0, vz, nx, 0, wishX, wishZ, M.WallJumpPush, M.WallJumpSteer, M.MaxSpeed);

	[Fact]
	public void A_wall_jump_keeps_the_speed_along_the_wall_and_always_leaves_it()
	{
		var v = WallJump(50, 1, -1, 0);
		Assert.Equal(50, v.Z, 0.05);
		Assert.Equal(M.WallJumpPush, v.X, 0.05);
		Assert.Equal(M.MaxSpeed, Len(WallJump(500, 1, 0, 1)), 0.05);
	}

	private static double Slide(double speed, double climb) =>
		MoveMath.SlideSpeed(speed, climb, M.SlideSpeed, M.SlideSlopePull, M.SlideDrag, M.MaxSpeed, Dt);

	[Fact]
	public void Sliding_gains_downhill_costs_uphill_and_fades_on_the_flat()
	{
		Assert.True(Slide(70, -0.4) > 70 && Slide(70, 0.4) < 70 && Slide(70, 0) < 70);
		Assert.Equal(M.SlideSpeed, Slide(M.SlideSpeed, 1), 0.05);
		Assert.Equal(M.MaxSpeed, Slide(M.MaxSpeed, -1), 0.05);
		Assert.True(Slide(130, 0) > 129, "a boost from outside is never cut at once");
	}

	[Fact]
	public void The_chain_of_wall_jump_slide_and_wall_jump_builds_speed()
	{
		var first = Len(WallJump(M.RunSpeed, 1, 0, 1));
		var speed = Slide(Math.Max(first, M.SlideSpeed), 0) + M.SlideJumpBoost;
		Assert.True(first > M.RunSpeed && speed > first && Len(WallJump(speed, -1, 0, 1)) > speed);
	}

	[Theory]
	[InlineData(240)]
	[InlineData(60)]
	[InlineData(12)]
	public void Springs_settle_at_any_frame_rate(int fps)
	{
		var s = (X: 1.0, V: 0.0);
		for (var i = 0; i < 2 * fps; i++)
			s = MoveMath.Spring(s.X, s.V, 0, 3, 0.5, 1.0 / fps);
		Assert.True(Math.Abs(s.X) < 0.001 && Math.Abs(s.V) < 0.05);
	}
}
