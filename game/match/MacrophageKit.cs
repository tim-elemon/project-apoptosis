using System;
using System.Linq;
using Apoptosis.Rules;
using Godot;
using P = Apoptosis.Rules.Tuning.Perks;

namespace Apoptosis;

public sealed class MacrophageKit(Match match, Fighter me) : Kit(match, me)
{
    private int _giant, _storm, _echo, _belly;
    private double _shrinkAt;
    private bool _fresh, _combo; // Combo Chamber waits for the next shot; it counts for this one

    /// <summary>This shot is Cytokine Echo's beam.</summary>
    public bool Echoes => Has("cytokine_echo") && _echo % CombatMath.EchoEvery == 0;

    public bool Combo { get => _combo; set => _combo = value; }

    public override void Ability(Vector3 eye, Vector3 way, bool held)
    {
        if (Now < Me.AbilityReadyAt)
            return;
        Me.AbilityReadyAt = Now + Me.Class.Ability.Cooldown;
        M.Show(nameof(Match.ShowRally), Me.At, (float)CombatMath.RallyRadius);
        if (Has("ligand_beacon")) // it takes the wave's place
            M.Place("LigandBeacon", Me, Me.At + Vector3.Up * 9, P.BeaconRadius, P.BeaconTime, 1); // out of everybody's face
        else
            foreach (var ally in M.Fighters.Values.Where(a => a == Me || a.At.DistanceTo(Me.At) <= CombatMath.RallyRadius))
            {
                ally.RallyUntil = Math.Max(ally.RallyUntil, Now + CombatMath.RallyDuration);
                M.Sync(ally);
            }
        if (Has("vortex_engulf"))
        {
            M.Flash(Me, "vortex_engulf");
            foreach (var enemy in Near(CombatMath.SurgeRadius))
                enemy.Shove(Me.At, (float)CombatMath.SurgeShove, Now);
            M.Blast(Me.At, CombatMath.SurgeRadius, CombatMath.SurgeDamage, Gold, Me);
        }
    }

    public override (double, double)? Ultimate(Vector3 eye, Vector3 way)
    {
        if (Me.Ultimate == "fever")
            return (P.FeverWait, P.FeverTime);
        if (Me.Ultimate == "regenerate")
        {
            M.MendOrgan(P.RegenOrgan);
            foreach (var ally in M.Fighters.Values)
                if (ally.Hp <= 0)
                    ally.RespawnAt = Now;
                else
                    M.Heal(ally, ally.MaxHp);
            return (P.RegenWait, 0);
        }
        var near = Near(P.SwallowReach).Take(P.SwallowMost).ToList();
        if (near.Count == 0)
        {
            M.Cue(Me, "NOBODY IN REACH");
            return null;
        }
        _belly = near.Count;
        foreach (var enemy in near)
        {
            M.Show(nameof(Match.ShowChain), enemy.At, Me.At, Gold);
            M.Harm(enemy, enemy.Hp, Me);
        }
        M.Cue(Me, $"ATE {_belly} · PRESS AGAIN TO SPIT");
        return (P.SwallowWait, 0);
    }

    // Everything eaten comes back out.
    public override bool Recast(Vector3 eye, Vector3 way)
    {
        if (_belly == 0)
            return false;
        var belly = _belly;
        _belly = 0;
        M.Throw(Me, Gold, 4, eye + way * 3, way * 160, 40, 4, (at, _, _) => M.Blast(at, P.SwallowRadius, belly * P.SwallowDamage, Gold, Me));
        return true;
    }

    public override void Step(double dt)
    {
        if (Has("engulf"))
            foreach (var enemy in M.Enemies.ToList())
                Engulf(enemy, (float)(P.EngulfSpeed * dt));
        if (Me.Ulting("fever", Now))
            foreach (var enemy in M.Enemies.ToList())
            {
                enemy.Slow(Now + 0.3, P.FeverSlow);
                enemy.Burn(Math.Max(enemy.BurnStacks, 1), Math.Max(enemy.BurnUntil, Now + 0.3), Me);
                M.Harm(enemy, P.FeverBurn * dt, Me);
            }
        foreach (var zone in M.Zones.Where(z => z.Owner == Me))
            foreach (var ally in M.Fighters.Values.Where(a => a.Hp > 0 && a.At.DistanceTo(zone.At) <= zone.Radius))
                if (zone.Kind == "TissueGraft")
                {
                    M.Heal(ally, P.GraftHeal * dt, true);
                }
                else if (zone.Kind == "LigandBeacon" && ally.RallyUntil < Now + 1)
                {
                    ally.RallyUntil = Now + 1.5;
                    M.Sync(ally);
                }
        if (_giant > 0 && Now > _shrinkAt)
        {
            _shrinkAt = Now + P.GiantFade;
            Grow(-1);
        }
    }

    private void Engulf(Enemy enemy, float pull)
    {
        var to = Me.At - enemy.At;
        if (enemy.Hp > enemy.MaxHp * P.EngulfBelow || to.Length() > P.EngulfPull + enemy.Size)
            return;
        if (to.Length() - pull > P.EngulfReach + enemy.Size * 1.5)
        {
            enemy.At += to.Normalized() * pull;
            return;
        }
        M.Show(nameof(Match.ShowEngulf), Me.Id, enemy.At, enemy.Color);
        M.Harm(enemy, enemy.Hp, Me);
        M.Heal(Me, P.EngulfHeal);
        M.Flash(Me, "engulf");
        M.Feedback(Me, "kill");
        M.Cue(Me, $"EATEN  +{P.EngulfHeal}");
    }

    private void Grow(int by)
    {
        _giant += by;
        Me.MaxHp += by * P.GiantHealth;
        Me.Hp = Math.Min(Me.MaxHp, Me.Hp + Math.Max(0, by) * P.GiantHealth);
        M.Sync(Me);
    }

    public override double Aggro => _giant * P.GiantAggro;

    public override void Switched() => _fresh = Has("combo_chamber");

    public override void Fire(AmmoMode mode, Vector3 way)
    {
        if (mode.Id == "Cytokine")
            _echo++;
        if (_fresh)
            M.Flash(Me, "combo_chamber");
        (_combo, _fresh) = (_fresh, false);
    }

    public override HitResult Hit(HitResult hit, Enemy? enemy)
    {
        var combo = _combo ? P.ComboTimes : 1;
        return hit with { Damage = Math.Floor(hit.Damage * combo * (1 + _giant * P.GiantDamage) + 0.5), Heal = hit.Heal * combo, SlowDuration = hit.SlowDuration * combo };
    }

    public override void Landed(AmmoMode mode, Vector3 at)
    {
        if (mode.Id != "Repair" || !Has("tissue_graft") || M.Zones.Any(z => z.Kind is "TissueGraft" or "LigandBeacon" && z.Owner == Me && z.At.DistanceTo(at) < z.Radius)) // one is here already
            return;
        M.Place("TissueGraft", Me, at, P.GraftRadius, P.GraftTime, P.Grafts);
        M.Flash(Me, "tissue_graft");
    }

    public override bool Bolt(Vector3 at)
    {
        var to = at - Me.At;
        if (!Has("opsonin_shield") || Me.AimSince == null || Me.Mode.Id != "Repair" || to.Length() > P.ShieldReach || to.Normalized().Dot(Me.Look) < P.ShieldView)
            return false;
        M.Show(nameof(Match.ShowImpact), at, Gold, true);
        M.PutBack(Me, P.ShieldRounds);
        M.Flash(Me, "opsonin_shield");
        return true;
    }

    public override void Kill(Enemy enemy, bool weak)
    {
        if (Has("cytokine_storm") && enemy.SlowUntil > Now && ++_storm >= P.StormKills)
        {
            _storm = 0;
            M.Flash(Me, "cytokine_storm");
            M.Cue(Me, "CYTOKINE STORM");
            M.Show(nameof(Match.ShowBlast), Me.At, 60f, Cyan);
            foreach (var other in M.Enemies)
                other.RootUntil = Math.Max(other.RootUntil, Now + P.StormFreeze);
        }
        if (!Has("giant_cell"))
            return;
        _shrinkAt = Now + P.GiantFade;
        if (_giant < P.GiantMost && Me.Hp > 0) // a glob in the air may still kill for the dead
            Grow(1);
    }

    public override Chips.State? Status(string id) => id switch
    {
        "cytokine_echo" => new(_echo % CombatMath.EchoEvery, CombatMath.EchoEvery, 0),
        "engulfment_dash" => On(Now < Me.RallyUntil, Me.RallyUntil),
        "giant_cell" => new(_giant, P.GiantMost, 0),
        "cytokine_storm" => new(_storm, P.StormKills, 0),
        "engulf" => On(M.Enemies.Any(e => e.Hp <= e.MaxHp * P.EngulfBelow && e.At.DistanceTo(Me.At) <= P.EngulfPull + e.Size)),
        "combo_chamber" => On(_fresh),
        "opsonin_shield" => On(Me.AimSince != null && Me.Mode.Id == "Repair"),
        "tissue_graft" => Places("TissueGraft", P.Grafts),
        "ligand_beacon" => Places("LigandBeacon"),
        "swallow" => new(_belly, Math.Max(1, _belly), 0),
        _ => null,
    };
}
