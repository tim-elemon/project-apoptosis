namespace Apoptosis.Tests;

// What must stay true about cards, perks, patients and beds, whatever their numbers become.
public class ContentTests
{
	private static readonly HashSet<string> None = [];

	[Theory]
	[InlineData("Macrophage", 13)]
	[InlineData("Neutrophil", 11)]
	[InlineData("BCell", 11)]
	[InlineData("NKT", 11)]
	public void Every_class_has_its_cards_and_a_hand_never_repeats_one(string classId, int count)
	{
		var all = Adaptations.GetForClass(classId).ToList();
		Assert.Equal(count, all.Count);
		var hand = Adaptations.PickThree(None, Random.Shared.NextDouble, classId);
		Assert.Equal(3, hand.Distinct().Count());
		Assert.All(hand, a => Assert.Equal(classId, a.ClassId));
		Assert.Empty(Adaptations.PickThree(all.Select(a => a.Id).ToHashSet(), Random.Shared.NextDouble, classId, mutations: true));
	}

	[Fact]
	public void No_card_pays_for_dying() =>
		Assert.DoesNotContain(Adaptations.Pool, a => a.Description.Contains("dying", StringComparison.OrdinalIgnoreCase));

	[Fact]
	public void Stronger_cards_are_rarer_and_some_wait_for_company_or_level_7()
	{
		var random = new Random(1);
		var drawn = Enumerable.Range(0, 4000).SelectMany(_ => Adaptations.PickThree(None, random.NextDouble, "Macrophage", solo: true)).ToList();
		Assert.DoesNotContain(drawn, a => a.Team || a.Strength == Strength.Mutation);
		double Each(Strength s) => (double)drawn.Count(a => a.Strength == s) / drawn.Where(a => a.Strength == s).Distinct().Count();
		Assert.True(Each(Strength.Common) > Each(Strength.Uncommon) * 1.15 && Each(Strength.Uncommon) > Each(Strength.Rare) * 1.5);

		var mutations = Enumerable.Range(0, 2000).SelectMany(_ => Adaptations.PickThree(None, random.NextDouble, "NKT", mutations: true))
			.Count(a => a.Strength == Strength.Mutation);
		Assert.InRange(mutations, 100, 1000);
	}

	[Fact]
	public void Every_class_climbs_the_whole_ladder_with_its_own_choices()
	{
		var seen = new HashSet<string>();
		foreach (var def in Classes.Roster)
		{
			var boosts = Progression.BonusOf(def.Id, 4);
			Assert.Equal(1.05 * 1.1, boosts.Fire * boosts.Move * boosts.Reload, 1e-6);
			foreach (var level in Progression.ChoiceLevels)
			{
				var options = Progression.Tracks[def.Id].Choices[level];
				// The Macrophage's third perk was taken out and has no replacement yet.
				Assert.Equal(level == 9 ? 1 : level == 3 && def.Id == "Macrophage" ? 2 : 3, options.Length);
				foreach (var choice in options)
				{
					Assert.True(seen.Add(choice.Id) && Adaptations.GetById(choice.Id) == null, choice.Id);
					Assert.True(choice.Description.Length <= 100, $"{choice.Name}: too long for its card");
				}
			}
		}
	}

	[Fact]
	public void A_choice_needs_the_level_and_the_class()
	{
		var atThree = Progression.Cost[0] + Progression.Cost[1];
		Assert.True(Progression.CanPick("NKT", 3, atThree, "wall_hunter"));
		Assert.False(Progression.CanPick("NKT", 3, atThree - 1, "wall_hunter"));
		Assert.False(Progression.CanPick("NKT", 3, atThree, "engulf"));
		Assert.False(Progression.CanPick("NKT", 4, 1e9, "wall_hunter"));
		Assert.False(Progression.CanPick("Nobody", 3, 1e9, "swing"));
	}

	[Fact]
	public void Every_card_has_a_chip_and_every_chip_sound_a_file()
	{
		Assert.All(Adaptations.Pool, a => Assert.True(Chips.Look.ContainsKey(a.Id) || a.Id == "isotype_switch", a.Id));
		var root = AppContext.BaseDirectory;
		while (!Directory.Exists(Path.Combine(root, "assets", "audio")))
			root = Path.GetDirectoryName(root)!;
		Assert.All(Chips.Sounds, s =>
		{
			Assert.True(Chips.Look.ContainsKey(s.Value.Card ?? s.Key), s.Key);
			Assert.True(File.Exists(Path.Combine(root, "assets", "audio", "cue_" + s.Key + ".wav")), s.Key);
		});
	}

	[Fact]
	public void Every_illness_belongs_to_an_enemy_of_that_organ()
	{
		foreach (var stage in Stages.List)
			Assert.Equal(stage.Enemies.Order(), Patients.Illnesses[stage.Id].Keys.Order());
	}

	[Fact]
	public void Patients_differ_and_sicker_ones_have_more_illnesses()
	{
		var random = new Random(1);
		foreach (var stage in Stages.List)
		{
			var names = new HashSet<string>();
			for (var i = 0; i < 300; i++)
			{
				var severity = i % 3 + 1;
				var p = Patients.Admit(stage.Id, severity, (a, b) => random.Next(a, b + 1));
				Assert.InRange(p.Illnesses.Length, severity == 3 ? 2 : 1, severity == 1 ? 1 : 2);
				Assert.Equal(p.Illnesses.Length, p.Illnesses.Distinct().Count());
				Assert.InRange(p.Bpm, 60, 134);
				names.Add(p.Name);
			}
			Assert.True(names.Count > 150);
		}
	}

	[Fact]
	public void The_pulse_rises_as_the_organ_fails()
	{
		var pulse = Enumerable.Range(0, 101).Select(i => Patients.Vitals(1 - i / 100.0).Bpm).ToList();
		Assert.Equal(pulse.Order().Distinct(), pulse);
		Assert.True(pulse[^1] <= 180);
	}

	[Fact]
	public void Every_organ_and_every_bed_is_harder_than_the_one_before()
	{
		static void Harder(Level a, Level b) => Assert.True(
			a.Count > b.Count && a.Health > b.Health && a.Harm > b.Harm && a.Speed > b.Speed && a.Dna > b.Dna, $"{a} / {b}");
		for (var s = 0; s < Stages.List.Length; s++)
			for (var d = 0; d < Difficulty.List.Length; d++)
			{
				var here = Difficulty.Of(Stages.List[s].Id, Difficulty.List[d].Id);
				if (d > 0)
					Harder(here, Difficulty.Of(Stages.List[s].Id, Difficulty.List[d - 1].Id));
				if (s > 0)
					Harder(here, Difficulty.Of(Stages.List[s - 1].Id, Difficulty.List[d].Id));
			}
	}
}
