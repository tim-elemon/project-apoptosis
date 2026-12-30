using System;
using System.Collections.Generic;
using System.Linq;
using Apoptosis.Rules;
using Godot;
using P = Apoptosis.Rules.Tuning.Perks;

namespace Apoptosis;

public sealed class NKTKit(Match match, Fighter me) : Kit(match, me)
{
    // Execution: how it goes on.
    private sealed class Run
    {
        public int Left = P.ExecLeaps, Made;
        public readonly HashSet<Enemy> Struck = [];
        public Enemy? Target;
        public double LandsAt;
    }

    private int _skins, _grind;
    private double _grindUntil, _loadAt, _spareReadyAt;
    private Vector3 _aim = me.Look;
    private Run? _run;

    private int Grind => Now < _grindUntil ? _grind : 0;

    // --- The Grappling Hook ----------------------------------------------------------------------------------------------

    public override void Ability(Vector3 eye, Vector3 way, bool held)
    {
        if (Now < Me.AbilityReadyAt || Now - Me.LastCast < 0.25)
            return;
        Me.LastCast = Now;
        var reach = way * (float)CombatMath.NktHookRange;
        var hit = M.Cast(eye, reach, true);
        var end = hit?.At ?? eye + reach;
        if ((hit?.What.GetParent() as Enemy ?? NearMiss(eye, way, eye.DistanceTo(end))) is { } enemy)
        {
            Me.AbilityReadyAt = Spend();
            M.HookEnemy(enemy, Me, 0);
            if (Has("double_lash") && M.Enemies.Find(e => e != enemy && e.Middle.DistanceTo(enemy.Middle) <= CombatMath.NktLashRadius) is { } other)
            {
                M.HookEnemy(other, Me, 1);
                M.Flash(Me, "double_lash");
            }
            M.Feedback(Me, "hit");
            return;
        }
        if (hit != null) // out of range costs nothing: the rope snaps back
        {
            Me.AbilityReadyAt = Spend();
            Me.ReelAt = end;
            Me.ReelFar = end.DistanceTo(Me.At) >= CombatMath.NktBurstFlight;
            Me.ReelUntil = Now + end.DistanceTo(eye) / Tuning.Movement.HookSpeed + 0.7;
            Me.ReelCut.Clear();
        }
        M.Show(nameof(Match.ShowHook), Me.Id, end, 0, hit != null);
    }

    // When the hook is ready again after a use. Twin Hooks keeps a second one waiting.
    private double Spend()
    {
        var ready = Now + Me.Class.Ability.Cooldown;
        if (Me.Ulting("rip_cord", Now))
            return Now;
        if (!Has("twin_hooks"))
            return ready;
        var spare = _spareReadyAt;
        _spareReadyAt = ready;
        return spare;
    }

    // The enemy closest to the line, if nothing solid is in front of it.
    private Enemy? NearMiss(Vector3 eye, Vector3 way, float reach)
    {
        Enemy? best = null;
        var least = (float)CombatMath.NktHookAssist;
        foreach (var enemy in M.Enemies)
        {
            var to = enemy.Middle - eye;
            var along = to.Dot(way);
            var off = (to - way * along).Length() - enemy.Size;
            if (along > 0 && along < reach && off < least)
                (best, least) = (enemy, off);
        }
        return best;
    }

    // On the way along the rope, and its end.
    private void Reel()
    {
        if (Me.ReelAt is not { } goal)
            return;
        if (Now > Me.ReelUntil)
        {
            Me.ReelAt = null;
            Choke();
            return;
        }
        Me.MovedAt = Me.HookAt = Now;
        if (Has("razor_reel"))
            foreach (var enemy in M.Enemies.Where(e => !Me.ReelCut.Contains(e) && e.At.DistanceTo(Me.At) <= CombatMath.NktReelWidth + e.Size).ToList())
            {
                Me.ReelCut.Add(enemy);
                M.Flash(Me, "razor_reel");
                M.Show(nameof(Match.ShowImpact), enemy.At, Red, true);
                enemy.Slow(Now + CombatMath.NktReelSlow, CombatMath.NktReelSlowFactor);
                M.Harm(enemy, CombatMath.NktReelCut, Me);
            }
        if (Me.At.DistanceTo(goal) >= 12)
            return;
        Me.ReelAt = null;
        Choke();
        if (Has("killer_slam"))
        {
            M.Flash(Me, "killer_slam");
            M.Blast(Me.At, CombatMath.NktSlamRadius, CombatMath.NktSlamDamage, Red, Me);
        }
        if (!Me.ReelFar)
            return;
        // More hooks fly out at the closest enemies in sight: one ahead, one to each side.
        var near = Near(CombatMath.NktBurstReach).Where(e => !e.OnHook && M.Cast(Me.At, e.At - Me.At, false) == null).Take(CombatMath.NktBurstHooks).ToList();
        for (var i = 0; i < near.Count; i++)
            M.HookEnemy(near[i], Me, (i + 1) / 2 * (i % 2 == 1 ? 1 : -1));
    }

    private void Choke()
    {
        Me.ChokeUntil = Now + P.ChokeTime;
        M.Sync(Me);
    }

    // --- Perks, mutations, ultimates --------------------------------------------------------------------------------------

    public override bool Guard(double amount)
    {
        if (Me.Ulting("execution", Now) || Me.Ulting("death_grip", Now))
            return true;
        if (_skins == 0)
            return false;
        _skins--;
        M.Flash(Me, "flesh_shield");
        M.Show(nameof(Match.ShowImpact), Me.At, Red, true);
        return true;
    }

    public override void Fire(AmmoMode mode, Vector3 way) => _aim = way;

    // The body flies at the closest enemy and bursts. Whoever that kills is thrown on in turn.
    private void ThrowBody(Enemy enemy, Vector3 aim)
    {
        var next = M.Enemies.Where(e => e.At.DistanceTo(enemy.At) is > 1 and var away && away < P.ThrowReach).MinBy(e => e.At.DistanceTo(enemy.At));
        var way = next == null ? aim : (next.At - enemy.At).Normalized();
        M.Throw(Me, enemy.Color, 2.6f * enemy.Size, enemy.At, way * (float)P.ThrowSpeed, 0, P.ThrowTime, (at, _, _) =>
        {
            if (M.Blast(at, P.ThrowRadius, P.ThrowDamage, Red, Me) is not { } dead || M.Enemies.Count == 0)
                return;
            ThrowBody(dead, way);
            M.Flash(Me, "throw");
        });
    }

    public override (double, double)? Ultimate(Vector3 eye, Vector3 way)
    {
        if (Me.Ultimate == "rip_cord")
        {
            Me.AbilityReadyAt = Now;
            return (P.CordWait, P.CordTime);
        }
        var near = Near(Me.Ultimate == "execution" ? P.ExecReach : P.GripReach);
        if (near.Count == 0)
        {
            M.Cue(Me, "NOBODY IN REACH");
            return null;
        }
        if (Me.Ultimate == "execution")
        {
            _run = new Run();
            return (P.ExecWait, P.ExecMost); // cut short after the last leap
        }
        for (var i = 0; i < near.Count; i++)
        {
            // Rows of seven, filled from the middle: 0, 1, -1, 2, -2, 3, -3.
            var place = i % 7;
            M.HookEnemy(near[i], Me, (place + 1) / 2 * (place % 2 == 1 ? 1 : -1), i / 7);
            near[i].RootUntil = Math.Max(near[i].RootUntil, Now + P.GripStun);
        }
        return (P.GripWait, P.GripGuard);
    }

    // Strikes whoever was reached, then flies at the next one.
    private void Leap(Run run)
    {
        if (Now < run.LandsAt)
            return;
        if (run.Target is { } reached)
        {
            M.Show(nameof(Match.ShowImpact), reached.At, Red, true);
            if (M.Harm(reached, P.ExecDamage, Me) && run.Left + run.Made < P.ExecMost)
                run.Left++;
            M.Feedback(Me, "hit");
        }
        run.Target = Near(P.ExecReach).Find(e => !run.Struck.Contains(e));
        if (run.Left == 0 || run.Target is not { } next)
        {
            _run = null;
            Me.UltUntil = Now;
            M.Sync(Me);
            return;
        }
        run.Left--;
        run.Made++;
        run.Struck.Add(next);
        run.LandsAt = Now + Math.Max(0.22, next.At.DistanceTo(Me.At) / P.ExecSpeed);
        M.Show(nameof(Match.ShowLeap), Me.Id, next.At);
    }

    public override (int, double) Pellets(int count, double spread) =>
        (count + Grind * P.GrindPellets, spread * (1 + Grind * P.GrindSpread) * (Has("tight_choke") && Now - Me.HookAt <= P.ChokeTime ? P.ChokeSpread : 1));

    public override void Step(double dt)
    {
        Reel();
        if (_run is { } run)
            Leap(run);
        if (Has("wall_hunter") && Now >= _loadAt)
        {
            _loadAt = Now + P.HunterLoad;
            if (Me.ReloadUntil == 0 && Me.Ammo < Me.Mode.MagSize && InAir)
            {
                M.PutBack(Me, 1);
                M.Flash(Me, "wall_hunter");
            }
        }
        var extra = Grind * P.GrindPellets;
        if (extra == Me.ExtraPellets)
            return;
        Me.ExtraPellets = extra;
        M.Sync(Me);
    }

    public override void Kill(Enemy enemy, bool weak)
    {
        if (Has("meat_grinder"))
            (_grind, _grindUntil) = (Math.Min(P.GrindMost, Grind + 1), Now + P.GrindTime);
        if (!enemy.QuickKill(Me, Now))
            return;
        if (Has("flesh_shield"))
            _skins = Math.Min(P.Skins, _skins + 1);
        if (Has("throw"))
        {
            ThrowBody(enemy, _aim);
            M.Flash(Me, "throw");
        }
        if (Has("chain_hook") && Near(P.ChainHookReach).Find(e => !e.OnHook) is { } next)
        {
            M.HookEnemy(next, Me, 0);
            M.Flash(Me, "chain_hook");
        }
    }

    public override Chips.State? Status(string id)
    {
        switch (id)
        {
            case "savage_momentum":
                return On(Now < Me.SavageUntil, Me.SavageUntil);
            case "razor_reel":
                return On(Me.ReelAt != null);
            case "meat_grinder":
                return new(Grind, P.GrindMost, Grind > 0 ? _grindUntil : 0);
            case "flesh_shield":
                return new(_skins, Math.Max(1, _skins), 0); // one is already enough
            case "wall_hunter":
                return On(InAir);
            case "tight_choke":
                return On(Now < Me.HookAt + P.ChokeTime, Me.HookAt + P.ChokeTime);
            case "twin_hooks":
                var first = Me.AbilityReadyAt;
                var count = (Now >= first ? 1 : 0) + (Now >= Math.Max(first, _spareReadyAt) ? 1 : 0);
                return count == 0 ? new(0, Me.Class.Ability.Cooldown, first) : new(count, 2, 0);
            default:
                return null;
        }
    }
}
