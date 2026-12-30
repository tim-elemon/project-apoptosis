using System.Collections.Generic;
using Apoptosis.Rules;
using Godot;

namespace Apoptosis;

/// <summary>One player in a match. The host decides everything here; the player's own screen gets a copy.</summary>
public sealed class Fighter
{
    public const double MaxHp = 100;

    public required int Id { get; init; } // of the connection
    public required Node3D Body { get; init; } // its middle, as Movement has it
    public required ClassDef Class { get; init; }
    public required int Level { get; init; }
    public Vector3 Look { get; set; } = Vector3.Forward; // flat

    // Shown on the player's screen.
    public int Ammo { get; set; }
    public double Hp { get; set; } = MaxHp;
    public double ReloadStart { get; set; }
    public double ReloadUntil { get; set; } // 0: not reloading
    public double AbilityReadyAt { get; set; }
    public double RespawnAt { get; set; }

    // Only the host needs these.
    public HashSet<string> Owned { get; } = [];
    public int Deaths { get; set; }
    public double LastShot { get; set; } = -1;
    public double LastHook { get; set; } = -1;
    public Vector3? ReelAt { get; set; } // where the hook is flying the player to
    public bool ReelFar { get; set; } // far enough for the hooks at the end
    public double ReelUntil { get; set; }

    public AmmoMode Mode => Class.Modes[Class.ModeOrder[0]];
    public Bonus Bonus => Progression.BonusOf(Class.Id, Level);
    public Vector3 Face => Body.GlobalPosition + Vector3.Up * 1.5f;
    public double FireCooldown => CombatMath.GetEffectiveFireCooldown(Mode.FireCooldown / Bonus.Fire, false, Owned, Hp / MaxHp);
}
