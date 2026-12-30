using Apoptosis.Rules;
using Xunit;
using Cue = Apoptosis.Rules.Doctors.Cue;

public class DoctorsTests
{
	// Plays it in steps of 0.05 s and writes down when what happened. `failing` says whether the heart fails at a time.
	private static List<(double At, Cue Cue, string? Line)> Play(double seconds, Func<double, bool> failing)
	{
		var doctors = new Doctors();
		var log = new List<(double, Cue, string?)>();
		for (var i = 0; i < seconds * 20; i++)
			if (doctors.Step(i == 0 ? 0 : 0.05, failing(i / 20.0), true) is { } cue)
				log.Add((i / 20.0, cue, doctors.Line(cue)));
		return log;
	}

	[Fact]
	public void A_round_is_call_charge_clear_shock_answer_and_comes_again()
	{
		var log = Play(22, _ => true);
		Assert.Equal([Cue.Call, Cue.Charge, Cue.Clear, Cue.Shock, Cue.Answer, Cue.Call, Cue.Charge, Cue.Clear, Cue.Shock, Cue.Answer], log.Select(l => l.Cue));
		foreach (var (at, l) in new[] { 0, 1.7, 3.2, 4.15, 5.95, 14 }.Zip(log))
			Assert.InRange(l.At, at - 0.01, at + 0.11);
		Assert.NotEqual(log[0].Line, log[5].Line);
	}

	[Fact]
	public void No_shock_once_the_heart_beats_again() =>
		Assert.Equal([Cue.Call, Cue.Charge, Cue.Saved], Play(10, t => t < 2).Select(l => l.Cue));

	[Fact]
	public void A_healthy_patient_needs_nobody() => Assert.Empty(Play(20, _ => false));
}
