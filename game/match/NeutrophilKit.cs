using System;
using System.Collections.Generic;
using System.Linq;
using Apoptosis.Rules;
using Godot;
using P = Apoptosis.Rules.Tuning.Perks;

namespace Apoptosis;

public sealed class NeutrophilKit(Match match, Fighter me) : Kit(match, me)
{
    private static readonly Color Web = Color.Color8(246, 232, 168), Orange = Color.Color8(255, 170, 70);

    private int _wind;
    private double _windUntil, _windFadeAt, _jumpUntil, _overEnds;
    private HashSet<Enemy>? _checked; // struck in this slide

    // My own trap nearest to the line of sight, if the line passes within `width` studs of its core.
    private Zone? Aimed(Vector3 eye, Vector3 way, double reach, double width) => Mine("NETosisTrap")
        .Select(z => (Trap: z, Along: (z.At - eye).Dot(way)))
        .Select(t => (t.Trap, t.Along, Off: (t.Trap.At - eye - way * t.Along).Length()))
        .Where(t => t.Along > 0 && t.Along <= reach && t.Off <= width).OrderBy(t => t.Off).FirstOrDefault().Trap;

    public override void Ability(Vector3 eye, Vector3 way, bool held)
    {
        var recycles = Has("recycle");
        if (recycles && Aimed(eye, way, P.RecycleReach, 5) is { } old)
        {
            M.Show(nameof(Match.ShowChain), old.At, Me.At, Web);
            M.Take(old);
            M.Heal(Me, CombatMath.NetHpCost);
            M.Flash(Me, "recycle");
            return;
        }
        var cost = Me.Class.Ability.HpCost + (recycles ? P.RecycleCost : 0);
        if (Now - Me.LastCast < CombatMath.NetDebounce || !CombatMath.CanPayAbilityHp(Me.Hp, cost))
            return;
        Me.LastCast = Now;
        M.Heal(Me, -cost);
        M.Throw(Me, Web, 2.2f, Me.Face + way * 3, way * (float)CombatMath.TrapProjSpeed, 0, CombatMath.TrapMaxRange / CombatMath.TrapProjSpeed, (at, _, _) =>
        {
            var radius = CombatMath.TrapRadius * (Has("netosis_anchor") ? CombatMath.TrapAnchorSize : 1);
            M.Show(nameof(Match.ShowBlast), at, (float)radius * 0.55f, Web);
            M.Place("NETosisTrap", Me, at, radius, CombatMath.TrapLifetime, CombatMath.TrapMaxActive);
        }, (float)CombatMath.TrapHitRadius);
    }

    public override bool Shot(AmmoMode mode, Vector3 eye, Vector3 way, Vector3 stop)
    {
        var reach = eye.DistanceTo(stop) + 3;
        if (mode.Cone is { } cone) // the traps it reaches eat what they hold from now on
            foreach (var trap in Mine("NETosisTrap").Where(z => !z.Acid))
            {
                var to = trap.At - eye;
                var wide = to.Length() > trap.Radius ? Math.Asin(trap.Radius / to.Length()) : Math.PI;
                if (to.Length() - trap.Radius <= reach && Math.Acos(Math.Clamp(to.Normalized().Dot(way), -1, 1)) <= cone + wide)
                    M.Sour(trap);
            }
        if (Has("live_wire") && Aimed(eye, way, reach, P.WireCore) is { } wired)
        {
            M.Take(wired);
            M.Blast(wired.At, P.WireRadius, P.WireDamage, Web, Me);
            M.Flash(Me, "live_wire");
        }
        return false;
    }

    public override bool Dry()
    {
        if (!Has("blood_price") || Me.Hp <= 1 + P.BloodPrice)
            return false;
        M.Heal(Me, -P.BloodPrice);
        M.Flash(Me, "blood_price");
        return true;
    }

    public override double TrapHurt(Zone trap) => (Has("recycle") ? P.RecycleHurt : 0) + (trap.Acid ? P.AcidHurt : 0);

    public override HitResult Hit(HitResult hit, Enemy? enemy)
    {
        var weakened = Has("chemotaxis") && enemy != null && enemy.Hp < enemy.MaxHp / 2;
        return hit with { Damage = Math.Floor(hit.Damage * Me.Boost * (weakened ? P.ChemoDamage : 1) + 0.5) };
    }

    public override void Moved(Moved what)
    {
        if (what == Apoptosis.Moved.TrapJump && Has("trap_jump") && Mine("NETosisTrap").Any(z => z.At.DistanceTo(Me.At) <= z.Radius + 15))
            _jumpUntil = Now + P.TrapJumpTime;
        else if (what == Apoptosis.Moved.Slide)
            _checked = [];
        else if (what == Apoptosis.Moved.SlideEnd)
            _checked = null;
    }

    private bool Low => Me.Hp <= Me.MaxHp * P.WindLow;

    // What Second Wind adds never takes the last of your health.
    public override double Drain => Me.Ulting("overdrive", Now) ? 0 : 1 + (Low ? 0 : _wind * P.WindDrain);

    // Overdrive: it hurts, but it cannot kill.
    public override bool Guard(double amount)
    {
        if (!Me.Ulting("overdrive", Now))
            return false;
        M.Heal(Me, -amount);
        return true;
    }

    // A small cell that hunts by itself and is gone after `bites`.
    private void Release(Vector3 at, double seconds, double bites) => M.Place("HunterCell", Me, at, 1, seconds, 24).Bites = bites;

    public override (double, double)? Ultimate(Vector3 eye, Vector3 way)
    {
        var cost = Me.MaxHp * P.BloodCost;
        if (Me.Hp <= cost)
        {
            M.Cue(Me, "NOT ENOUGH HEALTH");
            return null;
        }
        M.Heal(Me, -cost);
        switch (Me.Ultimate)
        {
            case "great_net":
                M.Place("GreatNet", Me, M.Practising ? Me.At : M.Arena.Organ + Vector3.Down * 9, P.NetRadius, P.NetTime, 1);
                return (P.BloodWait, P.NetTime);
            case "swarm_call":
                for (var i = 1; i <= P.SwarmCells; i++)
                    Release(Me.At + new Vector3(5, 4, 0).Rotated(Vector3.Up, i * Mathf.Tau / P.SwarmCells), P.SwarmTime, double.PositiveInfinity);
                return (P.BloodWait, P.SwarmTime);
        }
        M.PutBack(Me, 1000);
        Me.BloodlustUntil = Now + P.OverTime;
        _overEnds = Now + P.OverMost;
        return (P.BloodWait, P.OverTime);
    }

    public override void Step(double dt)
    {
        // Second Wind falls quickly without kills, or without the health to pay for it.
        if (_wind > 0 && Now >= _windFadeAt && (Now > _windUntil || Low))
        {
            _wind -= (int)Math.Ceiling(_wind * P.WindLoss);
            _windFadeAt = Now + P.WindFade;
        }
        var boost = Math.Round((1 + _wind * P.WindBoost) * (Now < _jumpUntil ? P.TrapJumpBoost : 1), 2);
        if (boost != Me.Boost)
        {
            Me.Boost = boost;
            M.Sync(Me);
        }
        if (_checked is { } struck && Has("body_check"))
            foreach (var enemy in M.Enemies.Where(e => !struck.Contains(e) && e.At.DistanceTo(Me.At) <= P.CheckReach + e.Size).ToList())
            {
                struck.Add(enemy);
                M.Show(nameof(Match.ShowImpact), enemy.At, Orange, true);
                M.Harm(enemy, P.CheckDamage, Me);
                M.PutBack(Me, P.CheckRounds);
                M.Flash(Me, "body_check");
                M.Feedback(Me, "hit");
            }
        // A low web. Whatever swims over it sticks, however high.
        foreach (var net in Mine("GreatNet"))
            foreach (var enemy in M.Enemies.Where(e => new Vector2(e.At.X - net.At.X, e.At.Z - net.At.Z).Length() <= net.Radius))
            {
                enemy.RootUntil = Math.Max(enemy.RootUntil, Now + 0.3);
                enemy.Webbed = true;
            }
        foreach (var cell in Mine("HunterCell").ToList())
            Hunt(cell, (float)(P.CellSpeed * dt));
    }

    private void Hunt(Zone cell, float step)
    {
        if (Now < cell.RestUntil)
        {
            cell.At += Vector3.Up * step * 0.2f; // draws back for the next bite
            return;
        }
        if (M.Enemies.MinBy(e => e.At.DistanceTo(cell.At)) is not { } prey)
            return;
        if (prey.At.DistanceTo(cell.At) > step + prey.Size)
        {
            cell.At += (prey.At - cell.At).Normalized() * step;
            return;
        }
        M.Show(nameof(Match.ShowBlast), prey.At, 4f, Orange);
        cell.RestUntil = Now + P.SwarmRest;
        if (--cell.Bites <= 0)
            cell.Until = 0;
        M.Harm(prey, P.CellDamage, Me);
    }

    public override void Kill(Enemy enemy, bool weak)
    {
        if (Has("second_wind"))
        {
            _wind++;
            _windUntil = Now + P.WindHold;
        }
        if (weak && Has("swarm_signal"))
        {
            Release(enemy.At, P.CellTime, 1);
            M.Flash(Me, "swarm_signal");
        }
        if (!Me.Ulting("overdrive", Now))
            return;
        Me.UltUntil = Math.Min(_overEnds, Me.UltUntil + P.OverKill);
        Me.BloodlustUntil = Math.Max(Me.BloodlustUntil, Me.UltUntil);
        M.Sync(Me);
    }

    public override Chips.State? Status(string id) => id switch
    {
        "netosis_anchor" or "recycle" or "live_wire" => Places("NETosisTrap") with { Ends = 0 },
        "trap_jump" => On(Now < _jumpUntil, _jumpUntil),
        "rapid_phagocytosis" => On(Me.Ammo < CombatMath.LastRounds),
        "myeloperoxidase" => new(M.Enemies.Where(e => e.BurnBy == Me).Select(e => e.BurnStacks).DefaultIfEmpty().Max(), CombatMath.BurnMax, 0),
        "bloodlust_momentum" => Now < Me.BloodlustUntil ? new(3, 3, Me.BloodlustUntil) : new(Me.KillTimes.Count(at => Now - at <= CombatMath.BloodlustWindow), 3, 0),
        "catalytic_reload" => new(Math.Floor((1 - Me.Share) * 10) / 10, 1, 0),
        "second_wind" => new(_wind, 10, _wind > 0 ? _windUntil : 0), // ten only for its sound: there is no limit
        "swarm_signal" => Places("HunterCell"),
        "body_check" => On(_checked != null),
        "chemotaxis" => On(M.Enemies.Any(e => e.Hp < e.MaxHp / 2)),
        "blood_price" => On(Me.Ammo == 0),
        _ => null,
    };
}
