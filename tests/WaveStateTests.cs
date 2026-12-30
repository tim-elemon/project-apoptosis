namespace Apoptosis.Tests;

[Collection("Changes Tuning")]
public class WaveStateTests
{
	private static void Drain(WaveState st, int[] players)
	{
		do
		{
			while (st.PopSpawn() != null) { }
			Assert.True(st.ActiveEnemies <= st.MaxAlive);
			st.OnEnemyRemoved(players);
		} while (st.ActiveEnemies > 0);
	}

	[Fact]
	public void Few_enemies_shoot_and_everybody_turns_up_on_time()
	{
		foreach (var stage in Stages.List)
		{
			var first = new Dictionary<string, int>();
			var waves = WaveState.WavesFor(stage.Id);
			for (var n = 1; n <= waves.Count; n++)
			{
				foreach (var s in waves[n - 1].Spawns)
					first.TryAdd(s.EnemyId, n);
				var shooters = waves[n - 1].Spawns.Where(s => Enemies.All[s.EnemyId].AttackKind == AttackKind.Ranged).Sum(s => s.Count);
				Assert.True(shooters <= waves[n - 1].Spawns.Sum(s => s.Count) * 0.1);
				Assert.True(n == 1 ? shooters == 0 : n < 3 || shooters > 0, $"{stage.Id} wave {n}: {shooters} shoot");
			}
			Assert.All(stage.Mix, m => Assert.Equal(m.From, first[m.Id]));
		}
	}

	[Fact]
	public void A_pack_comes_out_together()
	{
		var st = new WaveState(2);
		st.SetStage("lungs");
		for (var i = 0; i < 3; i++)
			st.StartNextWave(2);
		var line = st.RemainingSpawns.ToList();
		Assert.All(line.Skip(line.IndexOf("Influenza")).Take(Enemies.All["Influenza"].Pack!.Value), id => Assert.Equal("Influenza", id));
	}

	[Fact]
	public void A_wave_goes_on_while_the_buds_of_its_last_enemy_live()
	{
		var st = new WaveState(1);
		st.StartNextWave(1);
		while (st.RemainingSpawns.Count > 0 || st.ActiveEnemies > 1)
			if (st.PopSpawn() == null || st.ActiveEnemies > 1)
				st.OnEnemyRemoved([1]);
		st.OnEnemySplit(2);
		st.OnEnemyRemoved([1]);
		st.OnEnemyRemoved([1]);
		Assert.Equal(Phase.Wave, st.Phase);
		st.OnEnemyRemoved([1]);
		Assert.Equal(Phase.Waiting, st.Phase);
	}

	// 15 waves, an objective every third one but not in the last, and only a won one brings cards.
	[Fact]
	public void A_whole_match()
	{
		var st = new WaveState(2);
		int[] players = [1, 2];
		st.SetStage("lungs");
		var hands = 0;
		for (var w = 1; w <= 15; w++)
		{
			Assert.True(st.StartNextWave(2));
			if (w == 1)
				st.DamageOrgan(40);
			if (w == 2)
				Assert.True(st.OrganHp < st.OrganMaxHp, "the organ keeps some of its wounds");
			Assert.Equal(w % 3 == 0 && w < 15, st.Objective == ObjectiveState.Active);
			if (w == 6) // won while enemies are left: the cards come once those are dead
			{
				st.EndObjective(true, players);
				Assert.Equal(Phase.Wave, st.Phase);
			}
			Drain(st, players);
			if (st.Objective == ObjectiveState.Active)
			{
				Assert.Equal(Phase.Wave, st.Phase);
				st.EndObjective(w != 9, players);
			}
			if (w == 15)
				Assert.Equal(Phase.Victory, st.Phase);
			else if (w % 3 == 0 && w != 9)
			{
				hands++;
				Assert.Equal(Phase.Adaptation, st.Phase);
				Assert.False(st.RecordPick(1));
				Assert.True(st.RecordPick(2));
			}
			else
				Assert.Equal(Phase.Waiting, st.Phase);
		}
		Assert.Equal(3, hands);
	}

	[Fact]
	public void The_report_names_what_killed_the_patient()
	{
		var st = new WaveState(1);
		st.SetStage("lungs");
		st.StartNextWave(1);
		st.DamageOrgan(20, "Streptococcus");
		st.DamageOrgan(999, "Tuberculosis");
		st.DamageOrgan(50, "EColi");
		Assert.Equal(Phase.Defeat, st.Phase);
		Assert.Contains("tuberculosis", Enemies.FatalityReport(st.LastOrganAttackerId).Headline);
		var unknown = Enemies.FatalityReport(null);
		Assert.All(Enemies.All.Keys, id => Assert.NotEqual(unknown, Enemies.FatalityReport(id)));
	}

	[Fact]
	public void A_bigger_squad_faces_more_but_each_player_less()
	{
		var solo = new Dictionary<string, double>();
		foreach (var stage in Stages.List)
			foreach (var bed in Difficulty.List)
			{
				var last = 0.0;
				for (var squad = 1; squad <= 4; squad++)
				{
					var st = new WaveState(squad);
					st.SetStage(stage.Id, bed.Id);
					var n = 0.0;
					while (st.WaveIndex < st.TotalWaves)
					{
						st.StartNextWave(squad);
						n += st.RemainingSpawns.Sum(id => 1.0 / (Enemies.All[id].Pack ?? 1));
						Assert.True(st.MaxAlive <= 60);
					}
					Assert.True(n > last * 1.2 && (squad == 1 || n / squad < last / (squad - 1)), $"{stage.Id} {bed.Id} {squad}: {n}");
					last = n;
					if (squad == 1)
						solo[stage.Id + bed.Id] = n;
				}
			}
		Assert.True(solo["lungseasy"] < 437 * 0.65 && solo["hearthard"] > solo["lungseasy"] * 1.8, "alone it starts gently and gets hard");
	}

	[Fact]
	public void No_objective_twice_before_all_have_been_played()
	{
		var used = new HashSet<string>();
		for (var n = 1; n <= Objectives.List.Length; n++)
			Assert.True(used.Add(Objectives.Choose(used, (double)n / Objectives.List.Length)!.Id));
		Assert.Null(Objectives.Choose(used, 0.5));
	}

	[Fact]
	public void One_objective_can_be_tried_out_every_time()
	{
		Tuning.Objectives.Only = "plaque";
		try
		{
			Assert.Equal("plaque", Objectives.Choose(new HashSet<string> { "plaque" }, 0)?.Id);
		}
		finally
		{
			Tuning.Objectives.Only = "";
		}
	}

	[Fact]
	public void Damage_that_is_no_number_does_nothing()
	{
		var st = new WaveState(1);
		st.StartNextWave(1);
		st.DamageOrgan(double.NaN, "EColi");
		st.HealOrgan(double.NaN);
		Assert.Equal(st.OrganMaxHp, st.OrganHp);
		Assert.Null(st.LastOrganAttackerId);
	}

	[Fact]
	public void The_rules_do_not_need_Godot() =>
		Assert.DoesNotContain(typeof(WaveState).Assembly.GetReferencedAssemblies(), a => a.Name!.StartsWith("Godot"));
}
