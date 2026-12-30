using System;
using System.Collections.Generic;
using System.Linq;
using Apoptosis.Rules;
using Godot;

namespace Apoptosis;

/// <summary>
/// The rules of a running fight. Whoever hosts decides about shots, hooks, damage and enemies, also when playing alone;
/// methods called Ask... are requests from a player's screen, methods called Show... tell the screens what happened.
/// </summary>
public partial class Match : Node3D
{
    public const float OrganRadius = 11.5f;
    private const double StaleEvery = 1 / 12.0;
    private const float FurthestEye = 28; // what a screen says about its eyes only counts this close to the truth
    private const int Host = 1;

    public Arena Arena { get; private init; } = null!;
    public Level Level { get; set; } = Difficulty.Of("heart"); // the bed
    public Dictionary<int, Fighter> Fighters { get; } = [];
    public List<Enemy> Enemies { get; } = [];
    public Fighter? Me => Fighters.GetValueOrDefault(Multiplayer.GetUniqueId());
    public double Now => Arena.Now;

    public event Action<string>? Landed; // my shot: hit, weakpoint, kill, weakpoint_kill
    public event Action<double, Vector3>? Bitten; // I lost health, from there
    public event Action<Fighter, Vector3, Enemy?, bool>? Hooked; // who, where to, whom, and whether it holds
    public event Action? OrganHurt;

    private int _count;
    private readonly PhysicsRayQueryParameters3D _ray = new();

    // After the arena has moved, before the players do.
    public static Match Create(Arena arena, int waves = 0) => new() { Name = "Match", Arena = arena, Waves = waves, ProcessPhysicsPriority = -5 };

    public Fighter Join(int id, Node3D body, string classId, int level, params string[] perks)
    {
        var fighter = new Fighter { Id = id, Body = body, Level = level };
        fighter.Become(classId, Allowed(classId, level, perks));
        fighter.Kit = Kit.Of(this, fighter);
        // What a teammate's Repair shot can hit. It stops their other shots too.
        var flesh = new StaticBody3D { Name = "Flesh", CollisionLayer = Fighter.Layer, CollisionMask = 0 };
        flesh.AddChild(new CollisionShape3D { Shape = new CapsuleShape3D { Radius = 1.6f, Height = 5.4f } });
        body.AddChild(flesh);
        return Fighters[id] = fighter;
    }

    /// <summary>What a ray meets first: flesh, and if asked also enemies and, for a shot `by` somebody, their teammates.</summary>
    public (Vector3 At, Vector3 Normal, Node3D What)? Cast(Vector3 from, Vector3 way, bool enemies, Fighter? by = null)
    {
        (_ray.From, _ray.To, _ray.CollisionMask) = (from, from + way, 1 | (enemies ? Enemy.Layer : 0) | (by != null ? Fighter.Layer : 0));
        _ray.Exclude = by == null ? [] : [by.Body.GetNode<StaticBody3D>("Flesh").GetRid()];
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(_ray);
        return hit.Count == 0 ? null : ((Vector3)hit["position"], (Vector3)hit["normal"], (Node3D)hit["collider"].AsGodotObject());
    }

    // --- Who asks ----------------------------------------------------------------------------------------------------------

    private Fighter? Sender
    {
        get
        {
            var id = Multiplayer.GetRemoteSenderId();
            return Fighters.GetValueOrDefault(id == 0 ? Host : id);
        }
    }

    // While the match goes on and they are alive.
    private Fighter? Asking => Over || Sender is not { Hp: > 0 } alive ? null : alive;

    // --- Every step -----------------------------------------------------------------------------------------------------------

    public override void _PhysicsProcess(double delta)
    {
        Tell(delta);
        if (!Multiplayer.IsServer())
        {
            foreach (var enemy in Enemies)
                enemy.Follow(delta, Now);
            return;
        }
        RunWaves(delta);
        _untilStale -= delta;
        foreach (var me in Fighters.Values)
            Live(me, delta);
        RunZones(delta);
        RunGlobs(delta);
        RunBolts(delta);
        for (var i = Enemies.Count - 1; i >= 0; i--)
            if (i < Enemies.Count) // one may take others along
                Enemies[i].Step(this, delta, Now);
    }

    private double _untilStale;

    // What happens to a player by itself.
    private void Live(Fighter me, double dt)
    {
        if (me.ReloadUntil > 0 && Now >= me.ReloadUntil)
        {
            me.Ammo = me.Mode.MagSize;
            me.ReloadUntil = 0;
            Sync(me);
        }
        if (me.Hp > 0 && me.Class.ApoptosisDrain > 0 && _state.Phase is (Phase.Wave or Phase.Testing))
        {
            // Practising, only what a card adds.
            var share = Practising ? Math.Max(0, me.Kit.Drain - 1) : me.Kit.Drain;
            me.Hp = CombatMath.ApplyApoptosis(me.Hp, me.Class.ApoptosisDrain * share, dt);
            me.Stale |= share > 0;
            if (me.Hp <= 0)
                Die(me);
        }
        if (me.Hp > 0)
        {
            me.Kit.Step(dt);
            TellChips(me);
        }
        if (me.Stale && _untilStale <= 0)
            Sync(me);
        if (_untilStale <= 0 && me == Fighters.Values.Last())
            _untilStale = StaleEvery;
    }

    public Enemy Spawn(string id, Vector3? at = null)
    {
        Rpc(nameof(ShowSpawn), id, ++_count, at ?? FreeHole());
        return Enemies[^1];
    }

    [Rpc(CallLocal = true)]
    private void ShowSpawn(string id, int no, Vector3 at)
    {
        if (Enemies.Exists(e => e.No == no))
            return; // came while I was joining, and then again with the list of all
        var enemy = Enemy.Create(Rules.Enemies.All[id], no, at, Arena.Organ, Level, Now);
        Enemies.Add(enemy);
        AddChild(enemy);
    }

    /// <summary>A place in one of the holes that no player is near.</summary>
    public Vector3 FreeHole()
    {
        var free = Arena.Holes.Where(h => !Fighters.Values.Any(f => f.Hp > 0 && f.At.DistanceTo(h.At) < Tuning.Waves.PlayerDistance)).ToList();
        var hole = free.Count > 0 ? free[GD.RandRange(0, free.Count - 1)] : Arena.Holes[GD.RandRange(0, Arena.Holes.Length - 1)];
        return hole.At + hole.Kind switch
        {
            "floor" => new Vector3(GD.RandRange(-3, 3), GD.RandRange(0, 4), GD.RandRange(-3, 3)),
            "ceiling" => new Vector3(GD.RandRange(-4, 4), GD.RandRange(-4, 0), GD.RandRange(-4, 4)),
            _ => new Vector3(GD.RandRange(-3, 3), GD.RandRange(-2, 2), GD.RandRange(-3, 3)),
        };
    }

    /// <summary>The player this enemy goes for, or null for the organ.</summary>
    public Fighter? Prey(Enemy enemy)
    {
        Fighter? best = null;
        var least = double.PositiveInfinity;
        foreach (var f in Fighters.Values)
        {
            var to = f.At - enemy.At;
            var far = new Vector2(to.X, to.Z).Length();
            if (f.Hp > 0 && far <= CombatMath.AggroRange + f.Class.AggroBonus + f.Kit.Aggro + enemy.Def.Sees && far < least)
                (best, least) = (f, far);
        }
        return best;
    }

    public void Hurt(Fighter who, double amount, Vector3 from)
    {
        if (who.Kit.Guard(amount))
            return;
        who.HurtAt = Now;
        who.Hp = Math.Max(0, who.Hp - amount);
        if (who.Hp <= 0)
            Die(who);
        Sync(who);
        RpcId(who.Id, nameof(ShowBite), amount, from);
    }

    // The marks and the wait for the ultimate stay; whatever else the kit remembers is gone.
    private void Die(Fighter who)
    {
        (who.ReloadUntil, who.ReelAt, who.AimSince, who.UltUntil) = (0, null, null, 0);
        who.RespawnAt = Now + (Practising ? 1.5 : CombatMath.GetRespawnDuration(++who.Deaths));
        who.Kit = Kit.Of(this, who);
        Sync(who);
    }

    // It did what it came for, so nobody gets the kill.
    public void ReachOrgan(Enemy enemy, double damage)
    {
        _state.DamageOrgan(damage, enemy.Def.Id);
        Rpc(nameof(ShowOrganHurt));
        Remove(enemy, true);
    }

    // `spent`: it did what it came for, so nothing is left of it to split.
    private void Remove(Enemy enemy, bool spent = false)
    {
        Rpc(nameof(ShowDeath), enemy.No, enemy.Middle);
        if (enemy.Def.Trait == Trait.Split && !spent)
        {
            var buds = Tuning.Enemies.Buds;
            _state.OnEnemySplit(buds);
            for (var i = 1; i <= buds; i++)
                Spawn("CandidaBud", enemy.At + new Basis(enemy.Facing).X * 4 * (i % 2 * 2 - 1) * ((i + 1) / 2));
        }
        var before = _state.Phase;
        _state.OnEnemyRemoved(Fighters.Keys);
        if (before == Phase.Wave)
            AfterWave();
    }

    // --- To the screens ---------------------------------------------------------------------------------------------------------

    internal void Sync(Fighter f)
    {
        f.Stale = false;
        Rpc(nameof(ShowFighter), f.Id, f.Write());
    }

    [Rpc(CallLocal = true)]
    private void ShowFighter(int id, double[] row)
    {
        if (!Fighters.TryGetValue(id, out var f))
            return;
        if (!Multiplayer.IsServer())
            f.Read(row);
        f.Body.GetNode<StaticBody3D>("Flesh").CollisionLayer = f.Hp > 0 ? Fighter.Layer : 0; // the dead stop no shots
        if (f.Body is not Mate mate)
            return;
        mate.Alive(f.Hp > 0);
        mate.Scale = Vector3.One * f.Grown;
    }

    [Rpc(CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Unreliable)]
    private void ShowShot(int shooter, Vector3 from, Vector3[] ends, Color color)
    {
        if (shooter == Multiplayer.GetUniqueId())
            return; // drawn at once, by the gun
        foreach (var end in ends)
            Fx.Tracer(from, end, color, ends.Length > 1 ? 0.05f : 0.07f);
    }

    [Rpc(CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Unreliable)]
    internal void ShowImpact(Vector3 at, Color color, bool weak) => Fx.Impact(at, color, weak);

    [Rpc(CallLocal = true)]
    private void ShowDeath(int no, Vector3 at)
    {
        if (Enemies.Find(e => e.No == no) is { } enemy)
            Fx.Death(at, enemy.Color, enemy.Size);
        ShowGone(no);
    }

    [Rpc(CallLocal = true)]
    private void ShowGone(int no)
    {
        if (Enemies.Find(e => e.No == no) is not { } enemy)
            return;
        Enemies.Remove(enemy);
        enemy.QueueFree();
    }

    [Rpc(CallLocal = true)]
    private void ShowLanded(string how) => Landed?.Invoke(how);

    [Rpc(CallLocal = true)]
    private void ShowBite(double amount, Vector3 from) => Bitten?.Invoke(amount, from);

    [Rpc(CallLocal = true)]
    private void ShowOrganHurt() => OrganHurt?.Invoke();

    [Rpc(CallLocal = true)]
    internal void ShowHook(int owner, Vector3 at, int enemy, bool holds)
    {
        if (!Fighters.TryGetValue(owner, out var by))
            return;
        var hooked = Enemies.Find(e => e.No == enemy);
        if (hooked != null)
            hooked.HookedBy = by;
        Hooked?.Invoke(by, at, hooked, holds);
    }

    public static Color ColorOf(AmmoMode mode) => new((float)mode.Color[0], (float)mode.Color[1], (float)mode.Color[2]);
}
