namespace Apoptosis.Rules;

public sealed record AmmoMode
{
	public required string Id { get; init; }
	public required string Label { get; init; }
	public required string Role { get; init; }
	public required double[] Color { get; init; }
	public required double FireCooldown { get; init; }
	public required int MagSize { get; init; }
	public required double ReloadTime { get; init; }
	public required double Range { get; init; }
	public required double Damage { get; init; }
	public required double Heal { get; init; }
	public required double SlowDuration { get; init; }
	public required double SlowFactor { get; init; }
	public required double SplashRadius { get; init; }
	public required double RecoilPitch { get; init; }
	public required double RecoilKick { get; init; }
	public required double AdsFov { get; init; }
	public int? Pellets { get; init; }
	public double? SpreadRad { get; init; }
	public double? Lob { get; init; } // thrown as a glob that bursts, at this speed
	public double? Cone { get; init; } // sprays everything within this half angle (radians), through enemies
	public double? Kick { get; init; } // throws the shooter backwards at this speed
}

public sealed record AbilityDef
{
	public required string Id { get; init; }
	public required string Name { get; init; }
	public required double Cooldown { get; init; }
	public required double Duration { get; init; }
	public required double HpCost { get; init; }
	public required string Description { get; init; }
}

public sealed record ClassDef
{
	public required string Id { get; init; }
	public required string DisplayName { get; init; }
	public required string Summary { get; init; }
	public required bool Unlocked { get; init; }
	public required double ApoptosisDrain { get; init; }
	public required double KillHeal { get; init; }
	public required double AggroBonus { get; init; }
	public required AbilityDef Ability { get; init; }
	public required string[] ModeOrder { get; init; }
	public required Dictionary<string, AmmoMode> Modes { get; init; }
}

public static class Classes
{
	public static readonly ClassDef Macrophage =
	new()
	{
		Id = "Macrophage",
		DisplayName = "MACROPHAGE",
		Summary = "Versatile rifle. [1] Damage [2] CC [3] Heal. [F] Rallying Ligands.",
		Unlocked = true,
		ApoptosisDrain = 0,
		KillHeal = 0,
		AggroBonus = 0,
		Ability = new()
		{
			Id = "rallying_ligands",
			Name = "RALLYING LIGANDS",
			Cooldown = 14.0,
			Duration = 6.0,
			HpCost = 0,
			Description = "Buff you & nearby allies: faster fire rate, move speed, and reload.",
		},
		ModeOrder = ["Phagocyte", "Cytokine", "Repair"],
		Modes = new()
		{
			["Phagocyte"] = new()
			{
				Id = "Phagocyte",
				Label = "PHAGOCYTE",
				Role = "Damage",
				Color = [0.95, 0.42, 0.25],
				FireCooldown = 0.11,
				MagSize = 24,
				ReloadTime = 1.2,
				Range = 240,
				Damage = 20,
				Heal = 0,
				SlowDuration = 0,
				SlowFactor = 1,
				SplashRadius = 0,
				RecoilPitch = 0.012,
				RecoilKick = 0.14,
				AdsFov = 54,
			},
			["Cytokine"] = new()
			{
				Id = "Cytokine",
				Label = "CYTOKINE",
				Role = "Crowd Control",
				Color = [0.28, 0.78, 0.95],
				FireCooldown = 0.34,
				MagSize = 10,
				ReloadTime = 1.4,
				Range = 190,
				Damage = 10,
				Heal = 0,
				SlowDuration = 3.0,
				SlowFactor = 0.45,
				SplashRadius = 8,
				RecoilPitch = 0.022,
				RecoilKick = 0.22,
				AdsFov = 58,
			},
			["Repair"] = new()
			{
				Id = "Repair",
				Label = "REPAIR",
				Role = "Ally Heal",
				Color = [0.32, 0.9, 0.48],
				FireCooldown = 0.22,
				MagSize = 12,
				ReloadTime = 1.1,
				Range = 150,
				Damage = 0,
				Heal = 18,
				SlowDuration = 0,
				SlowFactor = 1,
				SplashRadius = 0,
				RecoilPitch = 0.008,
				RecoilKick = 0.09,
				AdsFov = 60,
			},
		},
	};

	// Neutrophil: aggressive rapid-fire SMG, short lifespan drain, strong kill-heal, pulls aggro.
	public static readonly ClassDef Neutrophil =
	new()
	{
		Id = "Neutrophil",
		DisplayName = "NEUTROPHIL",
		Summary = "Short-lived aggressor. Fast drain, big kill-heal, pulls aggro. [F] NETosis Trap.",
		Unlocked = true,
		ApoptosisDrain = 4.0,
		KillHeal = 22,
		AggroBonus = 18,
		Ability = new()
		{
			Id = "netosis_trap",
			Name = "NETOSIS TRAP",
			Cooldown = 0,
			Duration = 0,
			HpCost = 18,
			Description = "Costs 18 HP (no CD). Deploy a chromatin web snare (max 2).",
		},
		ModeOrder = ["Burst"],
		Modes = new()
		{
			["Burst"] = new()
			{
				Id = "Burst",
				Label = "OXIDATIVE SMG",
				Role = "Aggression",
				Color = [1.0, 0.68, 0.22],
				FireCooldown = 0.07,
				MagSize = 36,
				ReloadTime = 1.0,
				Range = 185,
				Damage = 14,
				Heal = 0,
				SlowDuration = 0,
				SlowFactor = 1,
				SplashRadius = 0,
				RecoilPitch = 0.014,
				RecoilKick = 0.1,
				AdsFov = 58,
			},
		},
	};

	// B-Cell: scaling precision antibody sniper. Slow rate of fire and reload, high damage and zoom, one chain bullet on
	// a kill, and Clonal Strike: tap to mark species, hold to hit every enemy of them.
	public static readonly ClassDef BCell =
	new()
	{
		Id = "BCell",
		DisplayName = "B-CELL",
		Summary = "Precision sniper. High zoom, 1 chain shot on-kill. [F] Clonal Strike: mark 3 species, strike them all.",
		Unlocked = true,
		ApoptosisDrain = 0,
		KillHeal = 0,
		AggroBonus = 0,
		Ability = new()
		{
			Id = "clonal_strike",
			Name = "CLONAL STRIKE",
			Cooldown = 16.0,
			Duration = 0,
			HpCost = 0,
			Description = "Tap to mark up to 3 species, hold to strike every one of them (25% HP + 5% per 10 kills).",
		},
		ModeOrder = ["Antibody"],
		Modes = new()
		{
			["Antibody"] = new()
			{
				Id = "Antibody",
				Label = "ANTIBODY SNIPER",
				Role = "Precision",
				Color = [0.36, 0.72, 1.0],
				FireCooldown = 0.95,
				MagSize = 6,
				ReloadTime = 2.2,
				Range = 360,
				Damage = 72,
				Heal = 0,
				SlowDuration = 0,
				SlowFactor = 1,
				SplashRadius = 0,
				RecoilPitch = 0.036,
				RecoilKick = 0.28,
				AdsFov = 30,
			},
		},
	};

	// Natural Killer T-Cell: extreme aggression close-range shotgun and Grappling Hook. Hooks you to terrain or yanks
	// enemies to you; killing a hooked enemy within 1 s gives the hook back.
	public static readonly ClassDef NKT =
	new()
	{
		Id = "NKT",
		DisplayName = "NATURAL KILLER T",
		Summary = "Close-range scatter shotgun. Hook foes to yank them, or fly to terrain and yank three.",
		Unlocked = true,
		ApoptosisDrain = 0,
		KillHeal = 0,
		AggroBonus = 0,
		Ability = new()
		{
			Id = "grappling_hook",
			Name = "GRAPPLING HOOK",
			Cooldown = 6.5,
			Duration = 0,
			HpCost = 0,
			Description = "Drag an enemy to your face, or fly to terrain: arriving there hooks the 3 closest enemies. A quick kill refunds it.",
		},
		ModeOrder = ["Perforin"],
		Modes = new()
		{
			["Perforin"] = new()
			{
				Id = "Perforin",
				Label = "PERFORIN SHOTGUN",
				Role = "Shotgun",
				Color = [1.0, 0.28, 0.38],
				FireCooldown = 0.62,
				MagSize = 6,
				ReloadTime = 1.45,
				Range = 82,
				Damage = 16,
				Pellets = 7,
				SpreadRad = 0.095,
				Heal = 0,
				SlowDuration = 0,
				SlowFactor = 1,
				SplashRadius = 0,
				RecoilPitch = 0.042,
				RecoilKick = 0.30,
				AdsFov = 62,
			},
		},
	};

	public static readonly ClassDef[] Roster = [Macrophage, Neutrophil, BCell, NKT];

	// The level 9 guns: what each changes about its class's modes. The mode ids stay, so cards and perks keep working.
	private static readonly Dictionary<string, Dictionary<string, AmmoMode>> Guns =
	new()
	{
		["macrophage_mortar"] = new()
		{
			["Phagocyte"] = Macrophage.Modes["Phagocyte"] with
			{
				Label = "GLOB MORTAR",
				FireCooldown = 0.8,
				MagSize = 6,
				ReloadTime = 1.5,
				Damage = 85,
				SplashRadius = 14,
				Lob = 135,
				RecoilPitch = 0.034,
				RecoilKick = 0.34,
			},
			["Cytokine"] = Macrophage.Modes["Cytokine"] with
			{
				Label = "CYTOKINE GLOB",
				FireCooldown = 0.8,
				MagSize = 5,
				ReloadTime = 1.6,
				Damage = 24,
				SlowDuration = 4,
				SplashRadius = 17,
				Lob = 125,
				RecoilPitch = 0.034,
				RecoilKick = 0.34,
			},
			["Repair"] = Macrophage.Modes["Repair"] with
			{
				Label = "REPAIR GLOB",
				FireCooldown = 0.8,
				MagSize = 5,
				ReloadTime = 1.4,
				Heal = 34,
				SplashRadius = 12,
				Lob = 125,
				RecoilPitch = 0.024,
				RecoilKick = 0.26,
			},
		},
		["neutrophil_spray"] = new()
		{
			["Burst"] = Neutrophil.Modes["Burst"] with
			{
				Label = "ACID SPRAY",
				Color = [0.86, 0.92, 0.24],
				FireCooldown = 0.09,
				MagSize = 60,
				ReloadTime = 1.1,
				Range = 48,
				Damage = 10,
				Cone = 0.24,
				RecoilPitch = 0.004,
				RecoilKick = 0.05,
				AdsFov = 64,
			},
		},
		["bcell_repeater"] = new()
		{
			["Antibody"] = BCell.Modes["Antibody"] with
			{
				Label = "REPEATER",
				Color = [0.3, 0.86, 1.0],
				FireCooldown = 0.31,
				MagSize = 16,
				ReloadTime = 1.2,
				Range = 280,
				Damage = 30,
				RecoilPitch = 0.016,
				RecoilKick = 0.15,
				AdsFov = 48,
			},
		},
		["nkt_double"] = new()
		{
			["Perforin"] = NKT.Modes["Perforin"] with
			{
				Label = "DOUBLE BARREL",
				FireCooldown = 0.24,
				MagSize = 2,
				ReloadTime = 1.15,
				Range = 100,
				Damage = 17,
				Pellets = 14,
				SpreadRad = 0.2,
				Kick = 62,
				RecoilPitch = 0.07,
				RecoilKick = 0.5,
			},
		},
	};

	public static ClassDef? GetClass(string classId) => Roster.FirstOrDefault(c => c.Id == classId);

	public static bool IsUnlocked(string classId) => GetClass(classId) is { Unlocked: true };

	// `gun` is the id of a level 9 gun; anything else means the usual one.
	public static AmmoMode? GetMode(string classId, string modeId, string? gun = null) =>
		GetClass(classId) is not { } def ? null
		: gun != null && Guns.TryGetValue(gun, out var modes) && modes.TryGetValue(modeId, out var mode) ? mode
		: def.Modes.GetValueOrDefault(modeId);

	public static bool IsValidMode(string classId, string modeId) => GetMode(classId, modeId) != null;

	// Slots count from 1, like the keys.
	public static string? GetModeBySlot(string classId, int slot) => GetClass(classId)?.ModeOrder.ElementAtOrDefault(slot - 1);

	public static string CycleMode(string classId, string currentModeId, int delta)
	{
		var order = GetClass(classId)!.ModeOrder;
		var index = Math.Max(0, Array.IndexOf(order, currentModeId)) + delta;
		return order[(index % order.Length + order.Length) % order.Length];
	}
}
