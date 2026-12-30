using System;
using System.Collections.Generic;
using System.Linq;
using Apoptosis.Rules;
using Godot;

namespace Apoptosis;

/// <summary>One player in a match. The host decides everything here; the player's own screen gets a copy.</summary>
public sealed class Fighter
{
    public const double FullHp = 100;
    public const uint Layer = 8; // of what a teammate's shot can hit

    public required int Id { get; init; } // of the connection
    public required Node3D Body { get; init; } // its middle, as Movement has it
    public required int Level { get; set; }
    public Vector3 Look { get; set; } = Vector3.Forward; // flat

    // What the player is made of. Shown on every screen.
    public ClassDef Class { get; private set; } = Classes.NKT;
    public HashSet<string> Owned { get; } = []; // cards of this match
    public HashSet<string> Perks { get; } = [];
    public string Gun { get; private set; } = ""; // of level 9, or the usual one
    public string Ultimate { get; private set; } = "";

    // Shown too, but changes all the time.
    public int[] Rounds { get; private set; } = [];
    public int Slot { get; set; }
    public double Hp { get; set; } = FullHp;
    public double MaxHp { get; set; } = FullHp;
    public double ReloadStart { get; set; }
    public double ReloadUntil { get; set; } // 0: not reloading
    public double AbilityReadyAt { get; set; }
    public double RespawnAt { get; set; }
    public double RallyUntil { get; set; }
    public double SavageUntil { get; set; }
    public double BloodlustUntil { get; set; }
    public double UltReadyAt { get; set; }
    public double UltUntil { get; set; }
    public double ChokeUntil { get; set; }
    public double Boost { get; set; } = 1; // speed, fire rate, reload and damage
    public int ExtraPellets { get; set; }
    public double Kills { get; set; } // small ones count for less than one
    public int RerollsUsed { get; set; }
    public string[] Marks { get; set; } = []; // species, for Clonal Strike
    public string Wanted { get; set; } = ""; // the species of Most Wanted

    // Only the host needs these.
    public Kit Kit { get; set; } = null!; // what the class can do beyond shooting
    public bool Stale { get; set; } // its screen should hear of it, but not at once
    public int Deaths { get; set; }
    public double LastShot { get; set; } = -1;
    public double LastCast { get; set; } = -1;
    public double MovedAt { get; set; } = double.NegativeInfinity; // slide, wall jump or hook
    public double HookAt { get; set; } = double.NegativeInfinity;
    public double HurtAt { get; set; } = double.NegativeInfinity;
    public double? AimSince { get; set; }
    public int WeakStreak { get; set; }
    public int RecallKills { get; set; }
    public List<double> KillTimes { get; } = [];
    public string[] Offered { get; set; } = [];
    public Dictionary<string, double> FlashedAt { get; } = [];
    public double ChipsAt { get; set; } // when the next look at them is due
    public string[] ChipIds { get; set; } = [];
    public double[] ChipRows { get; set; } = [];
    public Vector3? ReelAt { get; set; } // where the hook is flying the player to
    public bool ReelFar { get; set; } // far enough for the hooks at the end
    public double ReelUntil { get; set; }
    public HashSet<Enemy> ReelCut { get; } = [];

    public AmmoMode Mode => Classes.GetMode(Class.Id, Class.ModeOrder[Slot], Gun)!;
    public int Ammo { get => Rounds[Slot]; set => Rounds[Slot] = value; }
    public Bonus Bonus => Progression.BonusOf(Class.Id, Level);
    public Vector3 At => Body.GlobalPosition;
    public Vector3 Face => At + Vector3.Up * 1.5f;
    public double Share => Hp / MaxHp;

    /// <summary>How large a Giant Cell has become.</summary>
    public float Grown => (float)(1 + Math.Max(0, MaxHp - FullHp) / Tuning.Perks.GiantHealth * Tuning.Perks.GiantGrowth);

    public double FireCooldown(double now) =>
        CombatMath.GetEffectiveFireCooldown(Mode.FireCooldown / Bonus.Fire, now < RallyUntil || now < SavageUntil, Owned, Share) / Boost;

    public bool Ulting(string id, double now) => Ultimate == id && now < UltUntil;

    /// <summary>Another class, or other perks: with full magazines.</summary>
    public void Become(string classId, IEnumerable<string> perks)
    {
        Class = Classes.Roster.First(c => c.Id == classId);
        Perks.Clear();
        Perks.UnionWith(perks);
        Gun = Pick(9);
        Ultimate = Pick(10);
        Slot = 0;
        Fill();
    }

    private string Pick(int level) => Progression.Tracks[Class.Id].Choices[level].Select(c => c.Id).FirstOrDefault(Perks.Contains) ?? "";

    public void Fill() => Rounds = [.. Class.ModeOrder.Select(m => Classes.GetMode(Class.Id, m, Gun)!.MagSize)];

    /// <summary>As at the start of a match.</summary>
    public void Fresh()
    {
        Owned.Clear();
        KillTimes.Clear();
        FlashedAt.Clear();
        (Hp, MaxHp, Boost, ExtraPellets, Kills, RerollsUsed, Deaths, WeakStreak, RecallKills, Slot) = (FullHp, FullHp, 1, 0, 0, 0, 0, 0, 0, 0);
        (ReloadUntil, AbilityReadyAt, RallyUntil, SavageUntil, BloodlustUntil, UltReadyAt, UltUntil, ChokeUntil, RespawnAt, ChipsAt) = (0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
        (MovedAt, HookAt, HurtAt) = (double.NegativeInfinity, double.NegativeInfinity, double.NegativeInfinity);
        (AimSince, ReelAt, Wanted, Marks, Offered) = (null, null, "", [], []);
        Fill();
    }

    // The rounds come last: there are one to three.
    public double[] Write() =>
    [
        Hp, MaxHp, ReloadStart, ReloadUntil, AbilityReadyAt, RespawnAt, RallyUntil, SavageUntil, BloodlustUntil, UltReadyAt, UltUntil, ChokeUntil, Boost, ExtraPellets, Kills, RerollsUsed, Slot,
        .. Rounds.Select(r => (double)r),
    ];

    public void Read(double[] row)
    {
        (Hp, MaxHp, ReloadStart, ReloadUntil, AbilityReadyAt, RespawnAt, RallyUntil, SavageUntil) = (row[0], row[1], row[2], row[3], row[4], row[5], row[6], row[7]);
        (BloodlustUntil, UltReadyAt, UltUntil, ChokeUntil, Boost, ExtraPellets, Kills, RerollsUsed, Slot) =
            (row[8], row[9], row[10], row[11], row[12], (int)row[13], row[14], (int)row[15], (int)row[16]);
        Rounds = [.. row[17..].Select(r => (int)r)];
    }
}
