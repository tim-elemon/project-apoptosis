namespace Apoptosis.Rules;

// The doctors outside. While the heart fails they call, charge, shock and answer, again and again, until it beats.
public sealed class Doctors
{
	public enum Cue { Call, Charge, Clear, Shock, Answer, Saved }

	private static readonly (double At, Cue Cue)[] Round =
		[(0, Cue.Call), (1.7, Cue.Charge), (3.2, Cue.Clear), (4.15, Cue.Shock), (5.95, Cue.Answer)];
	private static readonly string[] Calls =
		["We're losing them! Get the paddles!", "Pressure is dropping! Charging to three hundred!", "No pulse! Charging, now!"];
	private static readonly string[] Answers = ["Nothing. Go again!", "Come on. Stay with us!", "Still no rhythm. Keep going!"];

	private int _round, _next;
	private double _time, _calm;

	// What happens now, if anything. `failing`: the heart has as good as stopped. `fighting`: the wave is still on.
	public Cue? Step(double dt, bool failing, bool fighting)
	{
		if (_round == 0)
			return failing ? Begin() : null;
		_time += dt;
		if (_next < Round.Length)
		{
			if (_time < Round[_next].At)
				return null;
			var cue = Round[_next++].Cue;
			if (cue == Cue.Clear && !failing)
				_next = Round.Length; // no need for a shock any more
			return cue is Cue.Clear or Cue.Answer && !failing ? null : cue;
		}
		if (_calm == 0 && failing)
			return _time >= Tuning.Patient.ShockEvery ? Begin() : null;
		_calm += dt; // a moment above the line is not a rescue yet
		if (_calm < 1.5)
			return null;
		if (failing)
			return Begin();
		_round = 0;
		return fighting ? Cue.Saved : null;
	}

	private Cue Begin()
	{
		(_round, _next, _time, _calm) = (_round + 1, 1, 0, 0);
		return Cue.Call;
	}

	// What they say with it.
	public string? Line(Cue cue) => cue switch
	{
		Cue.Call => Calls[(_round - 1) % Calls.Length],
		Cue.Clear => "Clear!",
		Cue.Answer => Answers[(_round - 1) % Answers.Length],
		Cue.Saved => "We have a pulse! They're coming back.",
		_ => null,
	};
}
