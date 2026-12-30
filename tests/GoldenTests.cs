using System.Text.Json;

namespace Apoptosis.Tests;

// The proof that the rules are the original's: same tables, same answers.
[Collection("Changes Tuning")]
public class GoldenTests
{
	private static readonly JsonElement Tables = Golden.Load("tables");
	private static readonly JsonElement Calls = Golden.Load("calls");

	private static void SameTable(string name, object ours, params string[] allowed) =>
		Assert.Empty(Golden.Differences(Tables.GetProperty(name), ours, name, allowed));

	// What is not the same as in the original, on purpose. Every line here belongs on the list in HANDOFF.md.
	[Fact]
	public void Tuning_is_the_same() => SameTable("Tuning", typeof(Tuning), "Tuning.Touch", "Tuning.Border.Phone");

	[Fact]
	public void Combat_numbers_are_the_same() => SameTable("CombatMath", typeof(CombatMath),
		// Left over from an ability that no longer exists.
		"CombatMath.PULL_RANGE", "CombatMath.PULL_HALF_ANGLE_COS", "CombatMath.PULL_VORTEX_DAMAGE", "CombatMath.PULL_VORTEX_REFUND");

	[Fact]
	public void Tables_are_the_same()
	{
		SameTable("Classes", Classes.Roster);
		SameTable("Adaptations", Adaptations.Pool);
		SameTable("Weight", Adaptations.Weight);
		SameTable("Stages", Stages.List);
		SameTable("Difficulty", Difficulty.List);
		SameTable("Objectives", Objectives.List);
		SameTable("Progression", typeof(Progression), "Progression.BUILT"); // everything is built
		SameTable("Illnesses", Patients.Illnesses);
		SameTable("Look", Chips.Look);
		SameTable("Sounds", Chips.Sounds);
		SameTable("Enemies", Enemies.All);
		SameTable("Waves", Stages.List.ToDictionary(s => s.Id, s => WaveState.WavesFor(s.Id)));
		SameTable("Reports", Tables.GetProperty("Reports").EnumerateObject().ToDictionary(r => r.Name, r => Enemies.FatalityReport(r.Name)));
		SameTable("Guns", Progression.Tracks.ToDictionary(t => t.Value.Choices[9][0].Id,
			t => Classes.GetClass(t.Key)!.Modes.Keys.ToDictionary(m => m, m => Classes.GetMode(t.Key, m, t.Value.Choices[9][0].Id))));
	}

	private static double N(JsonElement e) => e.GetDouble();
	private static string S(JsonElement e) => e.GetString()!;
	private static bool B(JsonElement e) => e.GetBoolean();
	private static bool Nil(JsonElement e) => e.ValueKind == JsonValueKind.String && S(e) == "nil";
	private static double? Maybe(JsonElement e) => Nil(e) ? null : N(e);
	// Luau writes an empty list as an empty object.
	private static IEnumerable<JsonElement> List(JsonElement e) => e.ValueKind == JsonValueKind.Array ? e.EnumerateArray() : [];
	private static HashSet<string> Set(JsonElement e) => [.. List(e).Select(S)];
	private static List<int> Ints(JsonElement e) => [.. List(e).Select(x => x.GetInt32())];
	private static T Named<T>(JsonElement e) where T : struct, Enum => Enum.Parse<T>(S(e), true);
	private static Chips.State? Chip(JsonElement e) => Nil(e) ? null : new(N(e[0]), N(e[1]), N(e[2]));
	private static object?[] All((double X, double Z) v) => [v.X, v.Z];
	private static object?[] All((double, double, double) v) => [v.Item1, v.Item2, v.Item3];

	// The same simple dice as in tools/roblox/golden.luau.
	private static Func<double> Dice(int seed)
	{
		double k = seed;
		return () => (k = k * 16807 % 2147483647) / 2147483647;
	}

	private static readonly Dictionary<string, Func<JsonElement, object?[]>> Ours = new()
	{
		["bleed"] = q => [MoveMath.Bleed(N(q[0]), N(q[1]), N(q[2]), N(q[3]))],
		["steer"] = q => All(MoveMath.Steer(N(q[0]), N(q[1]), N(q[2]), N(q[3]), N(q[4]), N(q[5]), N(q[6]), N(q[7]))),
		["clip"] = q => All(MoveMath.Clip(N(q[0]), N(q[1]), N(q[2]), N(q[3]))),
		["wallJump"] = q => All(MoveMath.WallJump(N(q[0]), N(q[1]), N(q[2]), N(q[3]), N(q[4]), N(q[5]), N(q[6]), N(q[7]), N(q[8]))),
		["slideSpeed"] = q => [MoveMath.SlideSpeed(N(q[0]), N(q[1]), N(q[2]), N(q[3]), N(q[4]), N(q[5]), N(q[6]))],
		["spring"] = q => All(MoveMath.Spring(N(q[0]), N(q[1]), N(q[2]), N(q[3]), N(q[4]), N(q[5]))),
		["pulse"] = q => [OrganMotion.Pulse(S(q[0]), N(q[1]))],
		["relief"] = q => [OrganMotion.Relief(q[0].GetInt32(), N(q[1]), N(q[2]))],
		["floorHeight"] = q => [OrganMotion.FloorHeight(S(q[0]), N(q[1]), N(q[2]), N(q[3]))],
		["offset"] = q => All(OrganMotion.Offset(S(q[0]), Named<OrganMotion.Kind>(q[1]), N(q[2]), N(q[3]), N(q[4]), N(q[5]))),
		["resolveHit"] = q =>
		[
			CombatMath.ResolveHit(Classes.GetMode(S(q[0]), S(q[1]), S(q[2]))!, Set(q[3]), new Target(Named<TargetKind>(q[4]), B(q[5]), B(q[6]))),
		],
		["reload"] = q =>
		{
			var (time, catalytic) = CombatMath.GetReloadDuration(N(q[0]), Set(q[1]), N(q[2]), B(q[3]));
			return [time, catalytic, CombatMath.GetEffectiveFireCooldown(N(q[0]), B(q[3]), Set(q[1]), N(q[2]))];
		},
		["respawn"] = q => [CombatMath.GetRespawnDuration(q[0].GetInt32())],
		["abilityFrac"] = q => [CombatMath.GetBCellAbilityFrac(q[0].GetInt32())],
		["chain"] = q =>
		{
			var (count, radius, damage) = CombatMath.GetBCellChainParams(Set(q[0]), N(q[1]));
			return [count, radius, damage];
		},
		["refund"] = q => [CombatMath.ShouldRefundHook(Maybe(q[0]), N(q[1]))],
		["acceptShot"] = q => [CombatMath.AcceptShot(N(q[0]), N(q[1]), N(q[2]))],
		["canPay"] = q => [CombatMath.CanPayAbilityHp(N(q[0]), N(q[1]))],
		["swim"] = q =>
		{
			var (bob, pitch, sway, roll) = CombatMath.SampleSwimPose(N(q[0]), B(q[1]), B(q[2]));
			return [bob, pitch, sway, roll];
		},
		["steerAround"] = q => All(CombatMath.SteerAroundObstacles(N(q[0][0]), N(q[0][1]), N(q[0][2]), N(q[0][3]), N(q[0][4]), N(q[0][5]),
			[.. List(q[1]).Select(o => Nil(o[3]) ? new Obstacle(N(o[0]), N(o[1]), N(o[2])) : new Obstacle(N(o[0]), N(o[1]), N(o[2]), N(o[3])))],
			N(q[2]))),
		// Luau counts from 1.
		["target"] = q =>
			[CombatMath.PickEnemyTarget(N(q[0]), N(q[1]), [.. List(q[2]).Select(p => (N(p[0]), N(p[1]), N(p[2])))], N(q[3])) + 1],
		["apoptosis"] = q => [CombatMath.ApplyApoptosis(N(q[0]), N(q[1]), N(q[2]))],
		["roster"] = q => [Boarding.Roster(Ints(q[0]), Ints(q[1]))],
		["boardTick"] = q => [Boarding.Tick(Maybe(q[0]), q[1].GetInt32(), N(q[2]), N(q[3]), N(q[4])), Boarding.Sign(q[1].GetInt32(), Maybe(q[0]))],
		["chip"] = q =>
		{
			var (on, share, text) = Chips.Show(Chip(q[2]), N(q[3]));
			var (heard, speed) = Chips.Heard(S(q[0]), Chip(q[1]), Chip(q[2]), N(q[3]));
			return [on, share, text, heard, speed];
		},
		["mode"] = q =>
			[Classes.GetModeBySlot(S(q[0]), q[1].GetInt32()), Classes.CycleMode(S(q[0]), S(q[2]), q[3].GetInt32()), Classes.IsValidMode(S(q[0]), S(q[2]))],
		["cards"] = q =>
			[Adaptations.PickThree(Set(q[2]), Dice(q[0].GetInt32()), S(q[1]), B(q[3]), B(q[4])).Select(a => a.Id).ToList()],
		["objective"] = q => [Objectives.Choose(Set(q[0]), N(q[1]))?.Id],
		["level"] = q => All(Progression.LevelOf(N(q[0]))),
		["climb"] = q =>
		{
			var level = q[1].GetInt32();
			var bonus = Progression.BonusOf(S(q[0]), level);
			var (kind, text) = Progression.Describe(S(q[0]), level);
			return [bonus.Fire, bonus.Move, bonus.Reload, Progression.Rerolls(level), kind, text];
		},
		["canPick"] = q => [Progression.CanPick(S(q[0]), q[1].GetInt32(), N(q[2]), S(q[3]))],
		["bed"] = q =>
		{
			var l = Difficulty.Of(S(q[0]), S(q[1]));
			return [l.Id, l.Count, l.Health, l.Harm, l.Speed, l.Regain, l.Dna];
		},
		["patient"] = q =>
		{
			var next = Dice(q[0].GetInt32());
			var p = Patients.Admit(S(q[1]), q[2].GetInt32(), (a, b) => a + (int)Math.Floor(next() * (b - a + 1)));
			return [p.Name, p.Age, p.Bpm, p.Illnesses];
		},
		["vitals"] = q =>
		{
			var (bpm, condition) = Patients.Vitals(N(q[0]));
			return [bpm, condition];
		},
		["lineUps"] = q =>
		{
			var squad = q[2].GetInt32();
			var st = new WaveState(squad);
			st.SetStage(S(q[0]), S(q[1]));
			var waves = new List<object?>();
			while (st.StartNextWave(squad))
				waves.Add(new object[] { st.MaxAlive, st.SpawnInterval, st.RemainingSpawns.CountBy(id => id).ToDictionary() });
			return [.. waves];
		},
		["match"] = q => PlayMatch(q[0].GetInt32(), q[1]),
	};

	private static object?[] PlayMatch(int squad, JsonElement moves)
	{
		var st = new WaveState(squad);
		var players = Enumerable.Range(1, squad).ToArray();
		return [.. moves.EnumerateArray().Select(move =>
		{
			var (name, a, b) = (S(move[0]), move[1], move[2]);
			object? answer = null;
			switch (name)
			{
				case "stage": st.SetStage(S(a), S(b)); break;
				case "test": st.EnterTesting(); break;
				case "next": answer = st.StartNextWave(a.GetInt32()); break;
				case "pop": for (var i = 0; i < a.GetInt32(); i++) answer = st.PopSpawn(); break;
				case "split": st.OnEnemySplit(a.GetInt32()); break;
				case "remove": for (var i = 0; i < a.GetInt32(); i++) st.OnEnemyRemoved(players); break;
				case "damage": st.DamageOrgan(N(a), S(b)); break;
				case "heal": st.HealOrgan(N(a)); break;
				case "objective": st.EndObjective(B(a), players); break;
				case "pick": answer = st.RecordPick(a.GetInt32()); break;
				case "tick": answer = st.TickAdaptation(N(a)); break;
				default: throw new InvalidOperationException(name);
			}
			return new[]
			{
				answer, st.Phase, st.StageId, st.WaveIndex, st.TotalWaves, st.OrganHp, st.OrganMaxHp, st.SquadSize,
				st.RemainingSpawns.Count, st.RemainingSpawns.FirstOrDefault(), st.SpawnInterval, st.MaxAlive, st.ActiveEnemies,
				st.PendingPicks.Count, st.AdaptationTimer, st.LastOrganAttackerId, st.Objective,
				name == "next" ? string.Join(' ', st.RemainingSpawns) : "",
			};
		})];
	}

	[Fact]
	public void Every_stored_calculation_is_compared() =>
		Assert.Equal(Calls.EnumerateObject().Select(c => c.Name).Order(), Ours.Keys.Order());

	public static TheoryData<string> Names => [.. Ours.Keys];

	[Theory]
	[MemberData(nameof(Names))]
	public void Answers_are_the_same(string name)
	{
		var wrong = Calls.GetProperty(name).EnumerateArray()
			.SelectMany((row, i) => Golden.Differences(row.GetProperty("a"), Ours[name](row.GetProperty("q")), $"{name}[{i}]", $"{name}[{i}][0].appliedTag")); // never set in Roblox
		Assert.Empty(wrong.Take(20));
	}

	[Fact]
	public void The_comparison_notices_a_difference()
	{
		using var theirs = JsonDocument.Parse("""{"a": 1, "list": [1, 2], "gone": true}""");
		Assert.Equal(3, Golden.Differences(theirs.RootElement, new { A = 1.00001, List = new[] { 1, 3 }, Extra = 0 }, "x").Count);
		Assert.Single(Golden.Differences(theirs.RootElement, new { A = 1, List = new[] { 1, 2 }, Gone = true, Extra = 5 }, "x"));
	}
}
