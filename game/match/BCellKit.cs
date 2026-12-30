using System;
using System.Collections.Generic;
using System.Linq;
using Apoptosis.Rules;
using Godot;
using P = Apoptosis.Rules.Tuning.Perks;

namespace Apoptosis;

public sealed class BCellKit(Match match, Fighter me) : Kit(match, me)
{
    // A Clonal Strike under way.
    private sealed class Flight
    {
        public required Queue<(Enemy Enemy, double At)> Left;
        public required int All;
        public required double ReadyAt;
        public int Killed;
    }

    private Flight? _flight;
    private Enemy? _lastHit;
    private bool _quick, _breath;
    private double _lastShot = double.NegativeInfinity;
    private int _wantedWave = -1;

    /// <summary>This shot has bounced off flesh.</summary>
    public bool Banked { get; set; }

    // --- Clonal Strike: a tap marks, holding strikes every enemy of the marked species ----------------------------------

    public override void Ability(Vector3 eye, Vector3 way, bool held)
    {
        if (!held)
        {
            Mark(eye, way);
            return;
        }
        var struck = M.Enemies.Where(e => Me.Marks.Contains(e.Species)).OrderBy(e => e.At.DistanceTo(eye)).ToList();
        if (Now < Me.AbilityReadyAt || struck.Count == 0)
        {
            M.Cue(Me, Me.Marks.Length == 0 ? "NOTHING MARKED" : struck.Count == 0 ? "NONE LEFT TO STRIKE" : "NOT READY");
            return;
        }
        // They fly out together and land one after the other, the closest first.
        var gap = Math.Min(P.StrikeGap, P.StrikeSpan / struck.Count);
        Me.AbilityReadyAt = Now + Me.Class.Ability.Cooldown;
        _flight = new Flight { Left = new(struck.Select((e, i) => (e, Now + P.StrikeFly + i * gap))), All = struck.Count, ReadyAt = Me.AbilityReadyAt };
        Me.Marks = [];
        M.TellMarks(Me);
        M.Show(nameof(Match.ShowVolley), Me.Id, struck.Select(e => e.No).ToArray(), (float)gap);
    }

    // The species under the crosshair, or else the closest one to it. Once more takes the mark off; one too many replaces the oldest.
    private void Mark(Vector3 eye, Vector3 way)
    {
        var target = M.Cast(eye, way * 400, true)?.What.GetParent() as Enemy;
        var best = P.MarkView;
        if (target == null)
            foreach (var enemy in M.Enemies)
            {
                var to = enemy.Middle - eye;
                var along = to.Dot(way);
                // From its edge: up close the middle of a big one can be far from where you aim at it.
                var off = ((to - way * along).Length() - enemy.Size * 1.5) / along;
                if (along > 0 && off < best)
                    (target, best) = (enemy, off);
            }
        if (target == null)
        {
            M.Cue(Me, "NO TARGET");
            return;
        }
        Me.Marks = Me.Marks.Contains(target.Species)
            ? [.. Me.Marks.Where(s => s != target.Species)]
            : [.. Me.Marks.Append(target.Species).TakeLast(P.Marks + (Has("isotype_switch") ? 1 : 0))];
        M.TellMarks(Me);
    }

    private void Strike(Flight flight)
    {
        while (flight.Left.TryPeek(out var next) && Now >= next.At)
        {
            flight.Left.Dequeue();
            var enemy = next.Enemy;
            if (enemy.Hp <= 0 || !M.Enemies.Contains(enemy))
                continue; // somebody else killed it first
            M.Show(nameof(Match.ShowStrike), enemy.Middle);
            if (Has("clonal_echo"))
            {
                enemy.Slow(Now + CombatMath.BcellClonalSlowDuration, CombatMath.BcellClonalSlowFactor);
                M.Flash(Me, "clonal_echo");
            }
            if (Has("crosslink_shot"))
                enemy.CrosslinkUntil = Now + 8;
            var dead = M.Harm(enemy, Math.Ceiling(enemy.MaxHp * CombatMath.GetBCellAbilityFrac((int)Me.Kills)), Me);
            flight.Killed += dead ? 1 : 0;
            M.Feedback(Me, dead ? "kill" : "weakpoint");
        }
        if (flight.Left.Count > 0)
            return;
        _flight = null;
        // After the kills, so the Most Wanted cannot hand the strike back while it is still going on.
        Me.AbilityReadyAt = flight.ReadyAt;
        M.Sync(Me);
        M.Cue(Me, $"STRUCK {flight.All}" + (flight.Killed > 0 ? $" · KILLED {flight.Killed}" : ""));
    }

    // --- The sniper ------------------------------------------------------------------------------------------------------

    public override void Fire(AmmoMode mode, Vector3 way)
    {
        _quick = Has("quickscope") && Me.AimSince is { } since && Now - since <= P.QuickWindow;
        _breath = Has("held_breath") && Me.AimSince is { } from && Now - Math.Max(from, _lastShot) >= P.BreathTime;
        _lastShot = Now;
        Banked = false;
    }

    public override HitResult Hit(HitResult hit, Enemy? enemy)
    {
        _lastHit = enemy;
        double times = 1;
        if (hit.Weakpoint)
        {
            if (Has("affinity_maturation"))
                times += Me.WeakStreak * CombatMath.BcellAffinityPerStack;
            Me.WeakStreak = Math.Min(CombatMath.BcellAffinityMaxStacks, Me.WeakStreak + 1);
        }
        else
        {
            Me.WeakStreak = 0;
        }
        if (Has("untouched_focus") && Now - Me.HurtAt >= CombatMath.BcellUntouchedFocusTime)
            times *= CombatMath.BcellUntouchedFocusMult;
        if (_quick)
            M.Flash(Me, "quickscope");
        if (Banked)
            M.Flash(Me, "bank_shot");
        times *= (_quick ? P.QuickDamage : 1) * (Banked ? P.BankDamage : 1) * (_breath && hit.Weakpoint ? P.BreathWeak : 1);
        var damage = Math.Floor(hit.Damage * times + 0.5);
        if (enemy != null && enemy.CrosslinkUntil > Now)
        {
            damage += CombatMath.BcellCrosslinkBonus;
            enemy.CrosslinkUntil = 0;
            M.Flash(Me, "crosslink_shot");
        }
        return hit with { Damage = damage };
    }

    public override bool Shot(AmmoMode mode, Vector3 eye, Vector3 way, Vector3 stop)
    {
        if (Me.Ulting("antibody_storm", Now)) // the shot also splits to everyone in view; the one it hits directly gets both
        {
            var seen = M.Enemies.Where(e => e.At.DistanceTo(eye) <= mode.Range && (e.At - eye).Normalized().Dot(way) >= P.StormView && M.Cast(eye, e.At - eye, false) == null).ToList();
            foreach (var enemy in seen)
            {
                M.Streak(eye + way * 4 + Vector3.Down, enemy.At, Blue, 0.12f);
                M.Harm(enemy, mode.Damage * P.StormShare, Me);
            }
            if (seen.Count > 0)
                M.Feedback(Me, "hit");
        }
        if (!_breath)
            return false;
        // Held Breath: it ignores flesh and hits everything on its line.
        M.Streak(stop, eye + way * (float)mode.Range, Blue, 0.3f);
        var best = -1;
        foreach (var enemy in M.Enemies.ToList())
        {
            float Off(Vector3 point)
            {
                var along = (point - eye).Dot(way);
                return along > 0 && along <= mode.Range ? (point - eye - way * along).Length() : float.PositiveInfinity;
            }
            var weak = Off(enemy.WeakSpot) <= enemy.WeakSize / 2 + 0.4;
            if (!weak && Off(enemy.Middle) > enemy.Size * 1.5)
                continue;
            M.Show(nameof(Match.ShowImpact), enemy.Middle, Blue, weak);
            best = Math.Max(best, Array.IndexOf(Match.HitKinds, M.Land(enemy, Me, mode, weak)));
        }
        if (best >= 0)
        {
            M.Flash(Me, "held_breath");
            M.Feedback(Me, Match.HitKinds[best]);
        }
        return true;
    }

    private int MostSpikes => P.Spikes * (Has("bank_shot") ? 2 : 1);

    public override void Landed(AmmoMode mode, Vector3 at)
    {
        if (Has("antibody_spikes"))
            M.Place("AntibodySpike", Me, at, P.SpikeReach, P.SpikeTime, MostSpikes);
    }

    // --- Ultimates -------------------------------------------------------------------------------------------------------

    public override (double, double)? Ultimate(Vector3 eye, Vector3 way)
    {
        if (Me.Ultimate == "antibody_storm")
            return (P.StormWait, P.StormTime);
        if (Me.Ultimate == "perfect_match")
            return (P.MatchWait, P.MatchTime);
        var ahead = new Vector3(way.X, 0, way.Z) * 16;
        M.Place("PlasmaTurret", Me, (M.Cast(Me.At, ahead, false) == null ? Me.At + ahead : Me.At) + Vector3.Up, 3, P.TurretTime, 1);
        return (P.TurretWait, P.TurretTime);
    }

    // Shoots what I hit last while it can see it, otherwise whatever is closest.
    private void Turret(Zone turret)
    {
        if (Now < turret.RestUntil)
            return;
        turret.RestUntil = Now + P.TurretEvery;
        double Far(Enemy e) => e == _lastHit ? 0 : e.At.DistanceTo(turret.At);
        var target = M.Enemies.Where(e => e.At.DistanceTo(turret.At) <= P.TurretReach).OrderBy(Far).FirstOrDefault(e => M.Cast(turret.At, e.At - turret.At, false) == null);
        // Its shot slows, and goes on to the closest enemies it has not hit yet.
        var from = turret.At;
        var struck = new HashSet<Enemy>();
        for (var i = 0; i <= P.TurretBounces && target != null; i++)
        {
            var at = target.At;
            struck.Add(target);
            M.Streak(from, at, Blue, 0.14f);
            M.Show(nameof(Match.ShowImpact), at, Blue, false);
            target.Slow(Now + P.TurretSlow, CombatMath.BcellClonalSlowFactor);
            M.Harm(target, P.TurretDamage, Me);
            from = at;
            target = M.Enemies.Where(e => !struck.Contains(e) && e.At.DistanceTo(at) < P.TurretBounceReach && M.Cast(at, e.At - at, false) == null).MinBy(e => e.At.DistanceTo(at));
        }
    }

    // --- Every step ------------------------------------------------------------------------------------------------------

    public override void Step(double dt)
    {
        if (_flight is { } flight)
            Strike(flight);
        if (Me.Ulting("perfect_match", Now))
            foreach (var enemy in M.Enemies)
                enemy.Slow(Now + 0.3, P.MatchSlow);
        foreach (var turret in Mine("PlasmaTurret").ToList())
            Turret(turret);
        foreach (var spike in Mine("AntibodySpike").ToList())
        {
            if (M.Enemies.Find(e => e.At.DistanceTo(spike.At) <= spike.Radius + e.Size) is not { } enemy)
                continue;
            spike.Until = 0;
            M.Show(nameof(Match.ShowChain), spike.At, enemy.At, Blue);
            M.Flash(Me, "antibody_spikes");
            enemy.Slow(Now + P.SpikeSlow, CombatMath.BcellClonalSlowFactor);
            M.Harm(enemy, P.SpikeDamage, Me);
        }
        if (Has("most_wanted") && M.Enemies.Count > 0)
            Want();
    }

    // One species of the wave, whether it is here already or still on its way.
    private void Want()
    {
        // Without waves the next one is chosen when nobody is left.
        var over = M.Practising && M.Enemies.All(e => e.Species != Me.Wanted);
        if (_wantedWave == M.Wave && !over)
            return;
        var kinds = M.ComingIds.Select(Enemy.SpeciesOf).Concat(M.Enemies.Select(e => e.Species)).Distinct().ToArray();
        _wantedWave = M.Wave;
        Me.Wanted = kinds[GD.RandRange(0, kinds.Length - 1)];
        M.TellMarks(Me);
        M.Cue(Me, $"MOST WANTED: {Enemies.All[Me.Wanted].Label.ToUpperInvariant()}");
    }

    public override void Kill(Enemy enemy, bool weak)
    {
        if (!Has("most_wanted") || enemy.Species != Me.Wanted)
            return;
        M.Flash(Me, "most_wanted");
        Me.AbilityReadyAt = Math.Max(Now, Me.AbilityReadyAt - P.WantedTrim);
        M.Show(nameof(Match.ShowBlast), enemy.At, 8f, Blue);
        M.Sync(Me);
    }

    public override Chips.State? Status(string id)
    {
        switch (id)
        {
            case "affinity_maturation":
                return new(Me.WeakStreak, CombatMath.BcellAffinityMaxStacks, 0);
            case "memory_recall":
                return new(Me.RecallKills, CombatMath.BcellRecallKills, 0);
            case "untouched_focus":
                var calm = Me.HurtAt + CombatMath.BcellUntouchedFocusTime;
                return Now >= calm ? new(1, 1, 0) : new(0, CombatMath.BcellUntouchedFocusTime, calm);
            case "evasive_reload":
                return On(Now < Me.ReloadUntil);
            case "germinal_poise":
                return On(Me.Share > 0.99);
            case "crosslink_shot":
                return On(M.Enemies.Any(e => e.CrosslinkUntil > Now));
            case "held_breath":
                if (Me.AimSince is not { } since)
                    return new(0, 1, 0);
                var ready = Math.Max(since, _lastShot) + P.BreathTime;
                return Now >= ready ? new(1, 1, 0) : new(0, P.BreathTime, ready);
            case "quickscope":
                var ends = (Me.AimSince ?? double.NegativeInfinity) + P.QuickWindow;
                return On(Now < ends, ends);
            case "antibody_spikes":
                return Places("AntibodySpike", MostSpikes);
            case "most_wanted":
                return On(Me.Wanted != "");
            case "airborne":
                return On(Me.AimSince != null && InAir);
            default:
                return null;
        }
    }
}
