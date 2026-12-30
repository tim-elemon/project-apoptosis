namespace Apoptosis.Rules;

public sealed record Choice
{
	public required string Id { get; init; }
	public required string Name { get; init; }
	public required string Description { get; init; }
}

public enum Stat { Fire, Move, Reload }

public sealed record Boost(Stat Stat, string Text);

// Multipliers.
public readonly record struct Bonus(double Fire, double Move, double Reload);

public sealed record Track
{
	public required Boost Small { get; init; } // level 2
	public required Boost Large { get; init; } // level 4
	public required Dictionary<int, Choice[]> Choices { get; init; } // by level: pick one
}

// What a class earns with DNA. Every class climbs the same ten levels; only the bonuses and the choices differ, so a
// new class needs one entry in Tracks and nothing else here.
public static class Progression
{
	public const int Max = 10;
	// DNA from each level to the next. A kill is worth 1 on Easy lungs and 3 on Hard heart; a full match has about 285.
	public static readonly double[] Cost = [150, 250, 400, 600, 800, 1000, 1300, 1600, 2000];
	public const double TeamShare = 1.0 / 3; // of a teammate's kill
	public const double Small = 0.05;
	public const double Large = 0.10;

	// Levels that ask for a choice.
	public static readonly int[] ChoiceLevels = [3, 5, 9, 10];

	private static readonly Boost FireRate = new(Stat.Fire, "+5% fire rate");
	private static readonly Boost MoveSpeed = new(Stat.Move, "+5% move speed");
	private static readonly Boost ReloadSpeed = new(Stat.Reload, "+10% reload speed");

	public static readonly Dictionary<string, Track> Tracks =
	new()
	{
		["Macrophage"] = new()
		{
			Small = FireRate,
			Large = ReloadSpeed,
			Choices = new()
			{
				[3] = [
					new()
					{
						Id = "engulf",
						Name = "Engulf",
						Description = "Enemies below 35% health glow. Get close and you pull them in and eat them for 12 HP.",
					},
					new()
					{
						Id = "combo_chamber",
						Name = "Combo Chamber",
						Description = "The first shot after switching ammo counts triple.",
					},
				],
				[5] = [
					new()
					{
						Id = "opsonin_shield",
						Name = "Opsonin Shield",
						Description = "While you aim with Repair, enemy bolts from the front each give you 4 rounds.",
					},
					new()
					{
						Id = "tissue_graft",
						Name = "Tissue Graft",
						Description = "Repair shots on flesh plant a healing patch. Kills inside it make it grow. Two at most.",
					},
					new()
					{
						Id = "ligand_beacon",
						Name = "Ligand Beacon",
						Description = "Rallying Ligands stays where you cast it for 12 s and buffs everyone in a wide circle.",
					},
				],
				[9] = [
					new()
					{
						Id = "macrophage_mortar",
						Name = "Glob Mortar",
						Description = "Slow, heavy globs that burst. All three ammo types.",
					},
				],
				[10] = [
					new()
					{
						Id = "fever",
						Name = "Fever",
						Description = "For 10 s every enemy is slow and burns away. 90 s to recover.",
					},
					new()
					{
						Id = "swallow",
						Name = "Swallow",
						Description = "Eat up to 8 enemies near you. Use it again to spit them out as one blast. 90 s to recover.",
					},
					new()
					{
						Id = "regenerate",
						Name = "Regenerate",
						Description = "Heal the organ by 30% and bring back the whole squad. 120 s to recover.",
					},
				],
			},
		},
		["Neutrophil"] = new()
		{
			Small = MoveSpeed,
			Large = ReloadSpeed,
			Choices = new()
			{
				[3] = [
					new()
					{
						Id = "recycle",
						Name = "Recycle",
						Description = "Traps hurt what they hold but cost 5 HP more. Use your ability on one to take it back for 18 HP.",
					},
					new()
					{
						Id = "body_check",
						Name = "Body Check",
						Description = "Sliding into an enemy hurts it and loads 5 rounds.",
					},
					new()
					{
						Id = "chemotaxis",
						Name = "Chemotaxis",
						Description = "Enemies below half health glow through walls. Run 20% faster at them, hit them 20% harder.",
					},
				],
				[5] = [
					new()
					{
						Id = "trap_jump",
						Name = "Trap Jump",
						Description = "Your own traps launch you. For 3 s you are 25% faster, also at firing, and hit 25% harder.",
					},
					new()
					{
						Id = "blood_price",
						Name = "Blood Price",
						Description = "Keep firing with an empty magazine. Each round costs 1 HP.",
					},
					new() { Id = "live_wire", Name = "Live Wire", Description = "Shoot your own trap to burst it." },
				],
				[9] = [
					new()
					{
						Id = "neutrophil_spray",
						Name = "Acid Spray",
						Description = "A short, wide spray through enemies. It turns your traps to acid that eats what they hold.",
					},
				],
				[10] = [
					new()
					{
						Id = "great_net",
						Name = "Great Net",
						Description = "Web the floor around the organ for 10 s. Costs half your health.",
					},
					new()
					{
						Id = "swarm_call",
						Name = "Swarm Call",
						Description = "Five small cells hunt for you. Costs half your health.",
					},
					new()
					{
						Id = "overdrive",
						Name = "Overdrive",
						Description = "For 6 s you cannot die or run dry. Kills add time. Costs half your health.",
					},
				],
			},
		},
		["BCell"] = new()
		{
			Small = FireRate,
			Large = ReloadSpeed,
			Choices = new()
			{
				[3] = [
					new()
					{
						Id = "bank_shot",
						Name = "Bank Shot",
						Description = "Shots bounce off flesh once, towards an enemy near their path, and then do 60% more damage.",
					},
					new()
					{
						Id = "held_breath",
						Name = "Held Breath",
						Description = "Aim for 1.2 s: the next shot goes through everything and hits weak points 50% harder.",
					},
					new()
					{
						Id = "quickscope",
						Name = "Quickscope",
						Description = "Shots within 0.35 s of aiming do 45% more damage.",
					},
				],
				[5] = [
					new()
					{
						Id = "antibody_spikes",
						Name = "Antibody Spikes",
						Description = "Shots on flesh leave a big spike that stings the first enemy near it. 4 at most, 8 with Bank Shot.",
					},
					new()
					{
						Id = "most_wanted",
						Name = "Most Wanted",
						Description = "One species per wave is marked for you. Each kill brings Clonal Strike back 1 s sooner.",
					},
					new()
					{
						Id = "airborne",
						Name = "Airborne",
						Description = "Aiming in the air lets you glide, and kills in the air return a dash.",
					},
				],
				[9] = [
					new()
					{
						Id = "bcell_repeater",
						Name = "Repeater",
						Description = "Fires three times as fast and reloads quickly, with less damage and less zoom.",
					},
				],
				[10] = [
					new()
					{
						Id = "antibody_storm",
						Name = "Antibody Storm",
						Description = "For 8 s every shot also splits to all enemies in view. 90 s to recover.",
					},
					new()
					{
						Id = "plasma_turret",
						Name = "Plasma Turret",
						Description = "For 20 s a cell shoots what you last hit. Its shots slow and bounce on twice. 90 s to recover.",
					},
					new()
					{
						Id = "perfect_match",
						Name = "Perfect Match",
						Description = "For 8 s enemies crawl and weak points glow through walls. 90 s to recover.",
					},
				],
			},
		},
		["NKT"] = new()
		{
			Small = MoveSpeed,
			Large = ReloadSpeed,
			Choices = new()
			{
				[3] = [
					new()
					{
						Id = "flesh_shield",
						Name = "Flesh Shield",
						Description = "Killing a hooked enemy leaves its skin on you. It blocks the next hit. Two at most.",
					},
					new()
					{
						Id = "wall_hunter",
						Name = "Wall Hunter",
						Description = "Shells load by themselves while you are in the air.",
					},
					new()
					{
						Id = "tight_choke",
						Name = "Tight Choke",
						Description = "For 1.5 s after a hook your pellets fly close together.",
					},
				],
				[5] = [
					new()
					{
						Id = "swing",
						Name = "Swing",
						Description = "Hold the hook on flesh to swing from it. Let go to fly on.",
					},
					new()
					{
						Id = "throw",
						Name = "Throw",
						Description = "The body of an enemy killed on the hook bursts on the closest one. If that kills, it flies on.",
					},
					new() { Id = "twin_hooks", Name = "Twin Hooks", Description = "Two hook charges." },
				],
				[9] = [
					new()
					{
						Id = "nkt_double",
						Name = "Double Barrel",
						Description = "Two huge, wide shots, then a reload. The kick throws you backwards.",
					},
				],
				[10] = [
					new()
					{
						Id = "death_grip",
						Name = "Death Grip",
						Description = "Drag every enemy within 70 studs in front of you. Nothing hurts you for 3 s. 75 s to recover.",
					},
					new()
					{
						Id = "rip_cord",
						Name = "Rip Cord",
						Description = "For 8 s your hook has no cooldown. 60 s to recover.",
					},
					new()
					{
						Id = "execution",
						Name = "Execution",
						Description = "Leap through the 6 nearest enemies. Every kill adds a leap, up to 12. 75 s to recover.",
					},
				],
			},
		},
	};

	// Level, DNA gathered towards the next one, and DNA that one needs (0 at the top).
	public static (int Level, double Have, double Need) LevelOf(double dna)
	{
		var level = 1;
		foreach (var cost in Cost)
		{
			if (dna < cost)
				return (level, dna, cost);
			dna -= cost;
			level++;
		}
		return (level, 0, 0);
	}

	public static Bonus BonusOf(string classId, int level)
	{
		if (!Tracks.TryGetValue(classId, out var track))
			return new Bonus(1, 1, 1);
		double Of(Stat stat) => 1
			+ (level >= 2 && track.Small.Stat == stat ? Small : 0)
			+ (level >= 4 && track.Large.Stat == stat ? Large : 0);
		return new Bonus(Of(Stat.Fire), Of(Stat.Move), Of(Stat.Reload));
	}

	public static int Rerolls(int level) => (level >= 6 ? 1 : 0) + (level >= 8 ? 1 : 0);

	public static bool CanPick(string classId, int level, double dna, string id) =>
		Tracks.TryGetValue(classId, out var track)
		&& track.Choices.TryGetValue(level, out var options)
		&& LevelOf(dna).Level >= level
		&& (options.Any(c => c.Id == id) || level == 9 && id == ""); // the usual gun

	// One line per level for the loadout screen.
	public static (string Kind, string Text) Describe(string classId, int level) => level switch
	{
		2 => ("BOOST", Tracks[classId].Small.Text),
		3 => ("PERK", "Choose one permanent perk."),
		4 => ("BOOST", Tracks[classId].Large.Text),
		5 => ("NEW TRICK", "Choose a new ability for your kit."),
		6 or 8 => ("REROLL", "+1 reroll of your adaptation cards in every match."),
		7 => ("MUTATIONS", "Rare mutations can appear among your adaptation cards."),
		9 => ("GUN", "A different gun, if you want it."),
		10 => ("ULTIMATE", "Choose one ultimate."),
		_ => ("BASE", "The cell as you know it."),
	};
}
