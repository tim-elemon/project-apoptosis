using System;
using System.Collections.Generic;
using System.Linq;
using Apoptosis.Rules;
using Godot;
using C = Apoptosis.Rules.CombatMath;

namespace Apoptosis;

/// <summary>A place or a small thing in the arena that belongs to a player: a trap, a patch, a turret, a hunter cell.</summary>
public sealed class Zone
{
    public required int No { get; init; }
    public required string Kind { get; init; }
    public required Fighter Owner { get; init; }
    public Vector3 At { get; set; }
    public double Radius { get; set; }
    public double Until { get; set; }
    public bool Acid { get; set; } // a trap the Acid Spray has hit
    public double Bites { get; set; } // a hunter cell has left
    public double RestUntil { get; set; }
    public HashSet<Enemy> Caught { get; } = []; // that Trap Overcharge has shocked
}

// What players leave behind, and what they throw.
public partial class Match
{
    // A lump of flesh that flies until it meets something.
    private sealed class Glob
    {
        public required int No;
        public required Fighter Owner;
        public required Color Color;
        public required Vector3 At, Speed;
        public required float Size, Fall;
        public required float? Reach; // of a trap on its way, which opens as soon as somebody is that close
        public required double Until;
        public required Action<Vector3, Enemy?, bool> Burst; // where, on whom, and whether on the weak point
    }

    public List<Zone> Zones { get; } = [];

    private readonly List<Glob> _globs = [];
    private int _zoneCount;
    private double _untilZones;

    /// <summary>Beyond `most` of a kind, the player's oldest one goes.</summary>
    internal Zone Place(string kind, Fighter owner, Vector3 at, double radius, double seconds, int most)
    {
        var mine = Zones.Where(z => z.Owner == owner && z.Kind == kind).ToList();
        if (mine.Count >= most)
            Take(mine[0]);
        Rpc(nameof(ShowZone), ++_zoneCount, kind, owner.Id, at, (float)radius, Now + seconds, false);
        return Zones[^1];
    }

    internal void Take(Zone zone) => Rpc(nameof(ShowZoneGone), zone.No);

    /// <summary>From now on the trap eats what it holds.</summary>
    internal void Sour(Zone trap) => Rpc(nameof(ShowAcid), trap.No);

    internal void Throw(Fighter owner, Color color, float size, Vector3 at, Vector3 speed, float fall, double seconds, Action<Vector3, Enemy?, bool> burst, float? reach = null)
    {
        var glob = new Glob { No = ++_boltCount, Owner = owner, Color = color, At = at, Speed = speed, Size = size, Fall = fall, Reach = reach, Until = Now + seconds, Burst = burst };
        _globs.Add(glob);
        Rpc(nameof(ShowBolt), glob.No, at, speed, color, size, fall, (float)seconds, reach != null);
    }

    private void RunGlobs(double dt)
    {
        foreach (var glob in _globs.ToList())
        {
            glob.Speed += Vector3.Down * glob.Fall * (float)dt;
            var step = glob.Speed * (float)dt;
            var way = step.Normalized();
            var wall = Cast(glob.At, step, false)?.At;
            var far = wall?.DistanceTo(glob.At) ?? step.Length();
            var (met, weak) = ((Enemy?)null, false);
            if (glob.Reach is { } reach)
            {
                met = Enemies.Find(e => e.At.DistanceTo(glob.At + step) <= reach + e.Size * 1.4);
                glob.At = met?.At ?? glob.At + way * far;
            }
            else
            {
                // How far it gets until it touches something that large, or null.
                float? Touch(Vector3 target, float radius)
                {
                    var along = Math.Clamp((target - glob.At).Dot(way), 0, far);
                    return (target - glob.At - way * along).Length() <= radius + glob.Size / 2 ? along : null;
                }
                foreach (var enemy in Enemies)
                {
                    var onWeak = Touch(enemy.WeakSpot, enemy.WeakSize / 2);
                    if ((onWeak ?? Touch(enemy.Middle, enemy.Size * 1.5f)) is { } along)
                        (met, weak, far) = (enemy, onWeak != null, along);
                }
                glob.At += way * far;
            }
            if (wall == null && met == null && Now < glob.Until)
                continue;
            _globs.Remove(glob);
            Rpc(nameof(ShowBoltGone), glob.No);
            if (Fighters.ContainsKey(glob.Owner.Id))
                glob.Burst(glob.At, met, weak);
        }
    }

    private void RunZones(double dt)
    {
        _untilZones -= dt;
        var tell = _untilZones <= 0;
        if (tell)
            _untilZones = EnemiesEvery;
        foreach (var zone in Zones.ToList())
        {
            if (Now >= zone.Until)
            {
                Take(zone);
                continue;
            }
            if (zone.Kind == "NETosisTrap")
                Hold(zone, (float)dt);
            else if (zone.Kind == "Antigen" && zone.Owner is { Hp: > 0 } owner && owner.At.DistanceTo(zone.At) <= C.AntigenReach)
                PickUp(zone, owner);
            else if (zone.Kind == "HunterCell" && tell)
                Rpc(nameof(ShowZoneMoved), zone.No, zone.At, (float)zone.Radius);
        }
    }

    private void PickUp(Zone antigen, Fighter by)
    {
        Take(antigen);
        Heal(by, C.AntigenHeal);
        Flash(by, "antigen_tag");
        by.AbilityReadyAt = Math.Max(Now, by.AbilityReadyAt - C.AntigenCdTrim);
        Sync(by);
        Rpc(nameof(ShowBlast), antigen.At, 5f, Color.Color8(150, 236, 120));
    }

    // A NETosis Trap at work.
    private void Hold(Zone trap, float dt)
    {
        var owned = trap.Owner.Owned;
        var held = Enemies.Where(e => e.At.DistanceTo(trap.At) <= trap.Radius + e.Size * 1.1).ToList();
        var caught = new List<Enemy>();
        foreach (var enemy in held)
        {
            enemy.Web(Now + C.TrapStunDuration);
            if (owned.Contains("trap_overcharge") && trap.Caught.Add(enemy))
                caught.Add(enemy);
            var to = trap.At - enemy.At;
            if (owned.Contains("netosis_anchor") && to.Length() > 1.5f)
                enemy.At += to.Normalized() * Math.Min(to.Length(), 8 * dt);
        }
        foreach (var enemy in caught)
            Shock(trap, held, enemy);
        var hurt = trap.Owner.Kit.TrapHurt(trap);
        if (hurt > 0)
            foreach (var enemy in held)
                Harm(enemy, hurt * dt, trap.Owner);
    }

    // Trap Overcharge: from the enemy it caught just now through the others it holds, harder with every leap.
    private void Shock(Zone trap, List<Enemy> held, Enemy first)
    {
        var spark = Color.Color8(239, 222, 152);
        Flash(trap.Owner, "trap_overcharge");
        Vector3? from = null;
        var times = 1.0;
        foreach (var enemy in held.Where(e => e != first && e.Hp > 0).Take(C.TrapOverchargeMost - 1).Prepend(first).ToList())
        {
            var at = enemy.Middle;
            Rpc(nameof(ShowBlast), at, 5f, spark);
            if (from is { } last)
                Rpc(nameof(ShowChain), last, at, spark);
            from = at;
            Harm(enemy, C.TrapOverchargeDamage * times, trap.Owner);
            times += C.TrapOverchargeGrowth;
        }
    }

    // --- To the screens ---------------------------------------------------------------------------------------------------

    public event Action<Zone>? ZonePlaced;

    [Rpc(CallLocal = true)]
    private void ShowZone(int no, string kind, int owner, Vector3 at, float radius, double until, bool acid)
    {
        if (!Fighters.TryGetValue(owner, out var by) || Zones.Exists(z => z.No == no))
            return;
        var zone = new Zone { No = no, Kind = kind, Owner = by, At = at, Radius = radius, Until = until, Acid = acid };
        Zones.Add(zone);
        ZonePlaced?.Invoke(zone);
    }

    [Rpc(CallLocal = true)]
    private void ShowZoneGone(int no) => Zones.RemoveAll(z => z.No == no);

    [Rpc(CallLocal = true)]
    private void ShowZoneMoved(int no, Vector3 at, float radius)
    {
        if (Zones.Find(z => z.No == no) is { } zone)
            (zone.At, zone.Radius) = (at, radius);
    }

    [Rpc(CallLocal = true)]
    private void ShowAcid(int no)
    {
        if (Zones.Find(z => z.No == no) is { } zone)
            zone.Acid = true;
    }
}
