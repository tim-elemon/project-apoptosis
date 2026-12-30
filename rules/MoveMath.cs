namespace Apoptosis.Rules;

// Pure movement maths on plain numbers. Speeds are studs per second.
public static class MoveMath
{
	// Speed above `floor` fades by the share `drag` per second: a lot at first, then ever more gently, never with a jolt.
	public static double Bleed(double speed, double floor, double drag, double dt) =>
		speed > floor ? floor + (speed - floor) * Math.Exp(-drag * dt) : speed;

	// Turns and accelerates a horizontal velocity toward the wish direction (a unit vector, or 0,0 to brake).
	// Extra speed above runSpeed is kept and only bleeds off through `drag`; turning by itself costs nothing.
	public static (double X, double Z) Steer(
		double vx, double vz, double wishX, double wishZ, double runSpeed, double accel, double drag, double dt)
	{
		var speed = Math.Sqrt(vx * vx + vz * vz);
		var braking = wishX == 0 && wishZ == 0;
		var goal = braking ? 0 : Math.Max(runSpeed, Bleed(speed, runSpeed, drag, dt));
		double dx = wishX * goal - vx, dz = wishZ * goal - vz;
		var gap = Math.Sqrt(dx * dx + dz * dz);
		var move = accel * dt;
		if (gap <= move)
			return (wishX * goal, wishZ * goal);
		double nx = vx + dx / gap * move, nz = vz + dz / gap * move;
		var size = Math.Sqrt(nx * nx + nz * nz);
		var kept = Math.Min(speed, goal);
		if (vx * wishX + vz * wishZ > 0 && size > 0 && size < kept)
			return (nx / size * kept, nz / size * kept);
		return (nx, nz);
	}

	// Removes the part of a velocity that pushes into a wall whose flat unit normal is (nx, nz).
	public static (double X, double Z) Clip(double vx, double vz, double nx, double nz)
	{
		var into = Math.Min(0, vx * nx + vz * nz);
		return (vx - nx * into, vz - nz * into);
	}

	// Keeps all speed along the wall, adds a push away from it, and leans toward the held direction.
	public static (double X, double Z) WallJump(
		double vx, double vz, double nx, double nz, double wishX, double wishZ, double push, double steer, double maxSpeed)
	{
		var outward = vx * nx + vz * nz;
		double tx = vx - nx * outward, tz = vz - nz * outward;
		var wishOut = wishX * nx + wishZ * nz;
		var rx = tx + nx * Math.Max(push, outward) + (wishX - nx * wishOut) * steer;
		var rz = tz + nz * Math.Max(push, outward) + (wishZ - nz * wishOut) * steer;
		var speed = Math.Sqrt(rx * rx + rz * rz);
		var scale = speed > maxSpeed ? maxSpeed / speed : 1;
		return (rx * scale, rz * scale);
	}

	// Slide speed after one step. `climb` is studs risen per stud travelled: downhill gains, uphill costs.
	public static double SlideSpeed(
		double speed, double climb, double slowest, double slopePull, double drag, double maxSpeed, double dt)
	{
		var next = Bleed(speed - climb * slopePull * dt, slowest, drag, dt);
		return Math.Clamp(next, slowest, Math.Max(maxSpeed, speed));
	}

	// Exact damped spring step, stable at any frame rate. freq is in cycles per second, damping below 1 overshoots.
	public static (double X, double V) Spring(double x, double v, double target, double freq, double damping, double dt)
	{
		var w = freq * 2 * Math.PI;
		var decay = damping * w;
		var wave = w * Math.Sqrt(1 - damping * damping);
		var offset = x - target;
		double e = Math.Exp(-decay * dt), c = Math.Cos(wave * dt), s = Math.Sin(wave * dt);
		return (target + e * (offset * c + (v + decay * offset) / wave * s),
			e * (v * c - (w * w * offset + decay * v) / wave * s));
	}
}
