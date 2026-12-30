namespace Apoptosis.Rules;

// Commons are plainly weaker or come with a price; rares are strong and show up less, so drawing one feels good.
// Mutations change what a class is. They turn up from level 7, and seldom.
public enum Strength { Common, Uncommon, Rare, Mutation }

public sealed record Adaptation
{
	public required string Id { get; init; }
	public required string ClassId { get; init; }
	public required string Name { get; init; }
	public required string Description { get; init; }
	public required Strength Strength { get; init; }
	public bool Team { get; init; } // needs a teammate, so a solo player never sees it
}

public static class Adaptations
{
	// How often a card of each strength is drawn, compared with the others.
	public static readonly Dictionary<Strength, double> Weight = new()
	{
		[Strength.Common] = 10,
		[Strength.Uncommon] = 6,
		[Strength.Rare] = 2.5,
		[Strength.Mutation] = 1.5,
	};

	// Every card changes how you play. No plain stat bonuses, nothing that triggers on your own death.
	public static readonly Adaptation[] Pool =
	[
		// Macrophage
		new()
		{
			Id = "sticky_pseudopods",
			ClassId = "Macrophage",
			Name = "Sticky Pseudopods",
			Description = "Cytokine pins the enemy it hits. Pin two and they drag each other together.",
			Strength = Strength.Uncommon,
		},
		new()
		{
			Id = "triage_splash",
			ClassId = "Macrophage",
			Name = "Triage Splash",
			Description = "Healing a teammate also hurts every enemy in a wide circle around them.",
			Strength = Strength.Common,
			Team = true,
		},
		new()
		{
			Id = "phagocytic_chain",
			ClassId = "Macrophage",
			Name = "Phagocytic Chain",
			Description = "Phagocyte kills split into two globs that hit and slow nearby enemies.",
			Strength = Strength.Rare,
		},
		new()
		{
			Id = "cross_presentation",
			ClassId = "Macrophage",
			Name = "Cross-Presentation",
			Description = "Phagocyte hits on slowed enemies do 22 extra damage.",
			Strength = Strength.Uncommon,
		},
		new()
		{
			Id = "mucus_trap",
			ClassId = "Macrophage",
			Name = "Mucus Trap",
			Description = "Cytokine splashes leave a slowing net behind.",
			Strength = Strength.Uncommon,
		},
		new()
		{
			Id = "vortex_engulf",
			ClassId = "Macrophage",
			Name = "Ligand Surge",
			Description = "Rallying Ligands also sends out a wave that hurts enemies and throws them back.",
			Strength = Strength.Common,
		},
		new()
		{
			Id = "cytokine_echo",
			ClassId = "Macrophage",
			Name = "Cytokine Echo",
			Description = "Every third Cytokine shot is a thick beam that hurts everything in its way.",
			Strength = Strength.Common,
		},
		new()
		{
			Id = "repair_conduit",
			ClassId = "Macrophage",
			Name = "Repair Conduit",
			Description = "Healing a teammate brings Rallying Ligands back 3 s sooner.",
			Strength = Strength.Common,
			Team = true,
		},
		new()
		{
			Id = "antigen_tag",
			ClassId = "Macrophage",
			Name = "Antigen Reclaim",
			Description = "Weak point kills drop an antigen. Pick it up for 25 HP and 4 s of ability recharge.",
			Strength = Strength.Uncommon,
		},
		new()
		{
			Id = "engulfment_dash",
			ClassId = "Macrophage",
			Name = "Chemotactic Stride",
			Description = "Kills during Rallying Ligands make it last 1 s longer.",
			Strength = Strength.Rare,
		},
		new()
		{
			Id = "complement_cascade",
			ClassId = "Macrophage",
			Name = "Complement Cascade",
			Description = "Killing a slowed enemy sets off a huge shockwave that can chain.",
			Strength = Strength.Rare,
		},
		// Neutrophil
		new()
		{
			Id = "oxidative_burst",
			ClassId = "Neutrophil",
			Name = "Oxidative Burst",
			Description = "Weak point kills explode.",
			Strength = Strength.Uncommon,
		},
		new()
		{
			Id = "netosis_anchor",
			ClassId = "Neutrophil",
			Name = "NETosis Anchor",
			Description = "NETosis Traps are half as wide again and pull enemies towards their middle.",
			Strength = Strength.Common,
		},
		new()
		{
			Id = "rapid_phagocytosis",
			ClassId = "Neutrophil",
			Name = "Rapid Phagocytosis",
			Description = "Kills with the last 10 rounds of a magazine put 12 back.",
			Strength = Strength.Uncommon,
		},
		new()
		{
			Id = "trap_overcharge",
			ClassId = "Neutrophil",
			Name = "Trap Overcharge",
			Description = "A NETosis Trap shocks what it catches. The shock leaps to all it holds, stronger every time.",
			Strength = Strength.Common,
		},
		new()
		{
			Id = "myeloperoxidase",
			ClassId = "Neutrophil",
			Name = "Myeloperoxidase",
			Description = "Hits stack burns, up to five. A weak point hit on five sets them all off.",
			Strength = Strength.Rare,
		},
		new()
		{
			Id = "bloodlust_momentum",
			ClassId = "Neutrophil",
			Name = "Bloodlust Momentum",
			Description = "Three kills within 4 s: fire for 2.5 s without using ammo.",
			Strength = Strength.Rare,
		},
		new()
		{
			Id = "sticky_webbing",
			ClassId = "Neutrophil",
			Name = "Sticky Webbing",
			Description = "Killing an enemy caught in a web spreads the web to the ones around it.",
			Strength = Strength.Uncommon,
		},
		new()
		{
			Id = "catalytic_reload",
			ClassId = "Neutrophil",
			Name = "Catalytic Reload",
			Description = "The lower your health, the faster you fire and reload.",
			Strength = Strength.Uncommon,
		},
		new()
		{
			Id = "adrenal_siphon",
			ClassId = "Neutrophil",
			Name = "Adrenal Siphon",
			Description = "Weak point hits heal 4 HP, but every shot that misses costs 1 HP.",
			Strength = Strength.Common,
		},
		// B-Cell
		new()
		{
			Id = "affinity_maturation",
			ClassId = "BCell",
			Name = "Affinity Maturation",
			Description = "Weak point hits in a row do more and more damage, up to three.",
			Strength = Strength.Uncommon,
		},
		new()
		{
			Id = "memory_recall",
			ClassId = "BCell",
			Name = "Memory Recall",
			Description = "Every third weak point kill refills the magazine.",
			Strength = Strength.Rare,
		},
		new()
		{
			Id = "untouched_focus",
			ClassId = "BCell",
			Name = "Untouched Focus",
			Description = "Shots do 40% more damage while you have not been hit for 6 s.",
			Strength = Strength.Uncommon,
		},
		new()
		{
			Id = "evasive_reload",
			ClassId = "BCell",
			Name = "Evasive Reload",
			Description = "Dash during a reload to finish it at once.",
			Strength = Strength.Uncommon,
		},
		new()
		{
			Id = "chain_resonance",
			ClassId = "BCell",
			Name = "Chain Resonance",
			Description = "The chain bullet from a kill jumps to two enemies and hits harder.",
			Strength = Strength.Rare,
		},
		new()
		{
			Id = "clonal_echo",
			ClassId = "BCell",
			Name = "Clonal Echo",
			Description = "Clonal Strike also slows everything it hits.",
			Strength = Strength.Common,
		},
		new()
		{
			Id = "germinal_poise",
			ClassId = "BCell",
			Name = "Germinal Poise",
			Description = "At full health, weak point kills bring Clonal Strike back 2.5 s sooner.",
			Strength = Strength.Common,
		},
		new()
		{
			Id = "crosslink_shot",
			ClassId = "BCell",
			Name = "Crosslink Shot",
			Description = "Clonal Strike marks its targets. Your next shot on each does 42 extra damage.",
			Strength = Strength.Common,
		},
		new()
		{
			Id = "pure_line",
			ClassId = "BCell",
			Name = "Pure Line",
			Description = "Kills from more than 120 studs away double the reach of the chain bullet.",
			Strength = Strength.Common,
		},
		// Natural Killer T-Cell
		new()
		{
			Id = "blood_tether",
			ClassId = "NKT",
			Name = "Blood Tether",
			Description = "Killing a hooked enemy heals up to 30 HP. The faster you do it, the more.",
			Strength = Strength.Common,
		},
		new()
		{
			Id = "serrated_barb",
			ClassId = "NKT",
			Name = "Serrated Barb",
			Description = "Hooked enemies are hurt on arrival: the longer the pull, the more.",
			Strength = Strength.Common,
		},
		new()
		{
			Id = "double_lash",
			ClassId = "NKT",
			Name = "Double Lash",
			Description = "The hook also drags in a second enemy close to the first.",
			Strength = Strength.Uncommon,
		},
		new()
		{
			Id = "point_blank_fury",
			ClassId = "NKT",
			Name = "Point-Blank Fury",
			Description = "If every pellet of a shell hits, the blast leaps on to the 3 closest enemies.",
			Strength = Strength.Rare,
		},
		new()
		{
			Id = "hook_reload",
			ClassId = "NKT",
			Name = "Hook Reload",
			Description = "Killing a hooked enemy loads 2 shells.",
			Strength = Strength.Uncommon,
		},
		new()
		{
			Id = "killer_slam",
			ClassId = "NKT",
			Name = "Killer Slam",
			Description = "Hooking to a wall lands you with a shockwave.",
			Strength = Strength.Common,
		},
		new()
		{
			Id = "perforin_shrapnel",
			ClassId = "NKT",
			Name = "Perforin Shrapnel",
			Description = "Close kills erupt in a huge blast, but each one costs you 4 HP.",
			Strength = Strength.Rare,
		},
		new()
		{
			Id = "savage_momentum",
			ClassId = "NKT",
			Name = "Savage Momentum",
			Description = "Kills right after a slide, wall jump or hook heal 12 HP and speed up your fire.",
			Strength = Strength.Uncommon,
		},
		new()
		{
			Id = "razor_reel",
			ClassId = "NKT",
			Name = "Razor Reel",
			Description = "Hooking to a wall cuts and slows every enemy you fly past.",
			Strength = Strength.Uncommon,
		},
		// Mutations
		new()
		{
			Id = "giant_cell",
			ClassId = "Macrophage",
			Name = "Giant Cell",
			Description = "Kills make you grow, up to 12 times: 4% damage, 5 health and more attention each. 5 s without one shrinks you.",
			Strength = Strength.Mutation,
		},
		new()
		{
			Id = "cytokine_storm",
			ClassId = "Macrophage",
			Name = "Cytokine Storm",
			Description = "Kill 10 slowed enemies and the whole room freezes for 4 s.",
			Strength = Strength.Mutation,
		},
		new()
		{
			Id = "second_wind",
			ClassId = "Neutrophil",
			Name = "Second Wind",
			Description = "Kills stack without end: 4% speed, fire rate, reload and damage each, but a faster life drain. No kills, no stack.",
			Strength = Strength.Mutation,
		},
		new()
		{
			Id = "swarm_signal",
			ClassId = "Neutrophil",
			Name = "Swarm Signal",
			Description = "Weak point kills release a small cell that hunts the next enemy.",
			Strength = Strength.Mutation,
		},
		new()
		{
			Id = "endless_chain",
			ClassId = "BCell",
			Name = "Endless Chain",
			Description = "The chain bullet always finds the weak point, and jumps on for as long as it kills.",
			Strength = Strength.Mutation,
		},
		new()
		{
			Id = "isotype_switch",
			ClassId = "BCell",
			Name = "Isotype Switch",
			Description = "You can mark a fourth species for Clonal Strike.",
			Strength = Strength.Mutation,
		},
		new()
		{
			Id = "chain_hook",
			ClassId = "NKT",
			Name = "Chain Hook",
			Description = "Killing a hooked enemy hooks the next one by itself.",
			Strength = Strength.Mutation,
		},
		new()
		{
			Id = "meat_grinder",
			ClassId = "NKT",
			Name = "Meat Grinder",
			Description = "Each kill within 3 s of the last adds pellets to your blast and widens it, up to five times.",
			Strength = Strength.Mutation,
		},
	];

	public static Adaptation? GetById(string id) => Pool.FirstOrDefault(a => a.Id == id);

	public static IEnumerable<Adaptation> GetForClass(string classId) => Pool.Where(a => a.ClassId == classId);

	// Draws up to three different cards, the stronger ones less often. `random` gives a number from 0 up to 1.
	public static List<Adaptation> PickThree(
		IReadOnlySet<string> owned, Func<double> random, string classId, bool solo = false, bool mutations = false)
	{
		var available = GetForClass(classId)
			.Where(a => !owned.Contains(a.Id) && !(solo && a.Team) && (mutations || a.Strength != Strength.Mutation))
			.ToList();
		var total = available.Sum(a => Weight[a.Strength]);
		var picks = new List<Adaptation>();
		while (picks.Count < 3 && available.Count > 0)
		{
			var left = random() * total;
			var at = 0;
			while (at < available.Count - 1 && left >= Weight[available[at].Strength])
				left -= Weight[available[at++].Strength];
			picks.Add(available[at]);
			total -= Weight[available[at].Strength];
			available.RemoveAt(at);
		}
		return picks;
	}
}
