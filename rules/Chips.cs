namespace Apoptosis.Rules;

// The small status chips: which cards and perks have one, and what their state means.
public static class Chips
{
	// `Ends` is 0, or a match time.
	public readonly record struct State(double Have, double Need, double Ends);

	public enum When { Flash, Lit, Grow }

	public sealed record Sound
	{
		public required When On { get; init; }
		public required double Volume { get; init; }
		public string? Card { get; init; }
		public double? Rest { get; init; }
		public double? From { get; init; }
		public double? To { get; init; }
	}

	// A picture and a short word. A card that is missing here works all the time and only shows in the [V] list.
	public static readonly Dictionary<string, string[]> Look =
	new()
	{
		["sticky_pseudopods"] = ["🕸️", "STICKY"],
		["triage_splash"] = ["➕", "TRIAGE"],
		["phagocytic_chain"] = ["🔗", "SPLIT"],
		["cross_presentation"] = ["🎯", "CROSS"],
		["mucus_trap"] = ["💧", "MUCUS"],
		["vortex_engulf"] = ["🌊", "SURGE"],
		["cytokine_echo"] = ["🔊", "ECHO"],
		["repair_conduit"] = ["🔌", "CONDUIT"],
		["antigen_tag"] = ["🧪", "ANTIGEN"],
		["engulfment_dash"] = ["👣", "STRIDE"],
		["complement_cascade"] = ["💥", "CASCADE"],
		["giant_cell"] = ["🗿", "GIANT"],
		["cytokine_storm"] = ["❄️", "STORM"],
		["engulf"] = ["👄", "ENGULF"],
		["combo_chamber"] = ["✌️", "COMBO"],
		["opsonin_shield"] = ["🛡️", "SHIELD"],
		["tissue_graft"] = ["🩹", "GRAFT"],
		["ligand_beacon"] = ["📡", "BEACON"],
		["swallow"] = ["🍽️", "FULL"],
		["oxidative_burst"] = ["💥", "BURST"],
		["netosis_anchor"] = ["⚓", "ANCHOR"],
		["rapid_phagocytosis"] = ["🔄", "LAST TEN"],
		["trap_overcharge"] = ["⚡", "SHOCK"],
		["myeloperoxidase"] = ["🔥", "BURN"],
		["bloodlust_momentum"] = ["🩸", "BLOODLUST"],
		["sticky_webbing"] = ["🕸️", "WEB"],
		["catalytic_reload"] = ["⏩", "CATALYST"],
		["adrenal_siphon"] = ["💉", "SIPHON"],
		["second_wind"] = ["💨", "WIND"],
		["swarm_signal"] = ["🐝", "SWARM"],
		["recycle"] = ["♻️", "RECYCLE"],
		["body_check"] = ["💪", "CHECK"],
		["chemotaxis"] = ["👃", "SCENT"],
		["trap_jump"] = ["🦘", "JUMP"],
		["blood_price"] = ["🩸", "PRICE"],
		["live_wire"] = ["🧨", "WIRE"],
		["affinity_maturation"] = ["📈", "AFFINITY"],
		["memory_recall"] = ["🧠", "RECALL"],
		["untouched_focus"] = ["👁️", "FOCUS"],
		["evasive_reload"] = ["🔄", "EVADE"],
		["chain_resonance"] = ["🔗", "CHAIN"],
		["clonal_echo"] = ["🐌", "SLOW"],
		["germinal_poise"] = ["⏳", "POISE"],
		["crosslink_shot"] = ["🎯", "CROSSLINK"],
		["pure_line"] = ["📏", "LONG"],
		["endless_chain"] = ["♾️", "ENDLESS"],
		["bank_shot"] = ["🎱", "BANK"],
		["held_breath"] = ["🫁", "BREATH"],
		["quickscope"] = ["⏱️", "QUICK"],
		["antibody_spikes"] = ["📌", "SPIKES"],
		["most_wanted"] = ["⭐", "WANTED"],
		["airborne"] = ["🪂", "AIRBORNE"],
		["blood_tether"] = ["🩸", "TETHER"],
		["serrated_barb"] = ["🪝", "BARB"],
		["double_lash"] = ["✌️", "LASH"],
		["point_blank_fury"] = ["🎯", "FURY"],
		["hook_reload"] = ["🔄", "RELOAD"],
		["killer_slam"] = ["💥", "SLAM"],
		["perforin_shrapnel"] = ["💣", "SHRAPNEL"],
		["savage_momentum"] = ["🐾", "SAVAGE"],
		["razor_reel"] = ["🪒", "RAZOR"],
		["chain_hook"] = ["⛓️", "CHAIN"],
		["meat_grinder"] = ["⚙️", "GRINDER"],
		["flesh_shield"] = ["🛡️", "SKIN"],
		["wall_hunter"] = ["🧗", "HUNTER"],
		["tight_choke"] = ["🤏", "CHOKE"],
		["throw"] = ["🤾", "THROW"],
		["twin_hooks"] = ["🪝", "HOOKS"],
	};

	// The sound of a pickup or a buff, by its file "cue_..." in assets/audio. `On` is when it plays: Flash when the card triggers,
	// Lit when it starts to work, Grow with every step it gains; `From` is how much deeper the first step sounds than
	// the last. `Rest` is the least time between two, for cards that trigger all the time.
	public static readonly Dictionary<string, Sound> Sounds =
	new()
	{
		["antigen_tag"] = new() { On = When.Flash, Volume = 0.9 },
		["recycle"] = new() { On = When.Flash, Volume = 0.7 },
		["opsonin_shield"] = new() { On = When.Flash, Volume = 0.6 },
		["rapid_phagocytosis"] = new() { On = When.Flash, Volume = 0.7 },
		["memory_recall"] = new() { On = When.Flash, Volume = 0.8 },
		["hook_reload"] = new() { On = When.Flash, Volume = 0.7 },
		["body_check"] = new() { On = When.Flash, Volume = 0.7 },
		["evasive_reload"] = new() { On = When.Flash, Volume = 0.7 },
		["vortex_engulf"] = new() { On = When.Flash, Volume = 0.9 },
		["wall_hunter"] = new() { On = When.Flash, Volume = 0.35 },
		["blood_tether"] = new() { On = When.Flash, Volume = 0.8 },
		["adrenal_siphon"] = new() { On = When.Flash, Volume = 0.35, Rest = 0.25 },
		["tissue_graft"] = new() { On = When.Flash, Volume = 0.7 },
		["flesh_shield"] = new() { On = When.Grow, Volume = 0.7 },
		["flesh_shield_block"] = new() { On = When.Flash, Card = "flesh_shield", Volume = 0.8 },
		["germinal_poise"] = new() { On = When.Flash, Volume = 0.7 },
		["repair_conduit"] = new() { On = When.Flash, Volume = 0.6, Rest = 0.5 },
		["most_wanted"] = new() { On = When.Flash, Volume = 0.9 },
		["engulfment_dash"] = new() { On = When.Flash, Volume = 0.6 },
		["ligand_beacon"] = new() { On = When.Lit, Volume = 0.6 },
		["giant_cell"] = new() { On = When.Grow, Volume = 0.6, From = 1, To = 0.65 },
		["combo_chamber"] = new() { On = When.Lit, Volume = 0.5 },
		["bloodlust_momentum"] = new() { On = When.Lit, Volume = 0.9 },
		["second_wind"] = new() { On = When.Grow, Volume = 0.6, From = 0.75, To = 1 },
		["trap_jump"] = new() { On = When.Lit, Volume = 0.9 },
		["affinity_maturation"] = new() { On = When.Grow, Volume = 0.6, From = 0.67, To = 1 },
		["untouched_focus"] = new() { On = When.Lit, Volume = 0.6 },
		["held_breath"] = new() { On = When.Lit, Volume = 0.6 },
		["savage_momentum"] = new() { On = When.Lit, Volume = 0.8 },
		["meat_grinder"] = new() { On = When.Grow, Volume = 0.6, From = 0.7, To = 1 },
		["tight_choke"] = new() { On = When.Lit, Volume = 0.5 },
		["chemotaxis"] = new() { On = When.Lit, Volume = 0.35, Rest = 6 },
	};

	// Whether it works right now, how far along it is (0 to 1), and the number to show.
	public static (bool On, double Share, string Text) Show(State? state, double now)
	{
		if (state is not { } s)
			return (false, 0, "");
		var left = Math.Max(0, s.Ends - now);
		if (s.Have == 0)
			return s.Ends == 0 ? (false, 0, "") : (false, Math.Clamp(1 - left / s.Need, 0, 1), Number(Math.Ceiling(left)));
		return (s.Ends > 0 || s.Have >= s.Need, Math.Clamp(s.Have / s.Need, 0, 1), s.Need > 1 ? Number(s.Have) : "");
	}

	// Whether a chip that went from one state to the next should be heard, and how fast its sound plays (never above 1).
	public static (bool Heard, double Speed) Heard(string id, State? before, State? after, double now)
	{
		if (!Sounds.TryGetValue(id, out var sound) || after is not { } s)
			return (false, 1);
		if (sound.On == When.Lit)
			return (Show(after, now).On && !Show(before, now).On, 1);
		if (sound.On == When.Grow && s.Have > (before?.Have ?? 0))
		{
			double from = sound.From ?? 1, to = sound.To ?? 1;
			return (true, from + (to - from) * Math.Clamp(s.Have / s.Need, 0, 1));
		}
		return (false, 1);
	}

	private static string Number(double value) => value.ToString("G6", System.Globalization.CultureInfo.InvariantCulture);
}
