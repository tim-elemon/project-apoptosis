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

    public Fighter Join(int id, Node3D body, string classId, int level)
    {
        var fighter = new Fighter { Id = id, Body = body, Class = Classes.Roster.First(c => c.Id == classId), Level = level };
        fighter.Ammo = fighter.Mode.MagSize;
        return Fighters[id] = fighter;
    }

    /// <summary>What a ray meets first: flesh, and enemies too if asked.</summary>
    public (Vector3 At, Vector3 Normal, Node3D What)? Cast(Vector3 from, Vector3 way, bool enemies)
    {
        (_ray.From, _ray.To, _ray.CollisionMask) = (from, from + way, enemies ? 1 | Enemy.Layer : 1);
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(_ray);
        return hit.Count == 0 ? null : ((Vector3)hit["position"], (Vector3)hit["normal"], (Node3D)hit["collider"].AsGodotObject());
    }

    // --- Shots ------------------------------------------------------------------------------------------------------------

    public void Fire(Vector3 eye, Vector3 way) => RpcId(Host, nameof(AskFire), eye, way);
    public void Reload() => RpcId(Host, nameof(AskReload));
    public void Ability(Vector3 eye, Vector3 way) => RpcId(Host, nameof(AskAbility), eye, way);

    private Fighter? Asking
    {
        get
        {
            if (Over)
                return null;
            var id = Multiplayer.GetRemoteSenderId();
            return Fighters.GetValueOrDefault(id == 0 ? Host : id) is { Hp: > 0 } alive ? alive : null;
        }
    }

    // One bullet or a whole shell. All pellets fly at once, so each finds its enemy before any of them does damage.
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true)]
    private void AskFire(Vector3 eye, Vector3 way)
    {
        if (Asking is not { } me || !way.IsFinite() || !eye.IsFinite() || way.Length() < 0.01f || eye.DistanceTo(me.Face) > FurthestEye || Now < me.ReloadUntil)
            return;
        if (CombatMath.AcceptShot(Now, me.LastShot, me.FireCooldown) is not { } time)
            return;
        if (me.Ammo <= 0)
        {
            StartReload(me);
            return;
        }
        var mode = me.Mode;
        me.LastShot = time;
        me.Ammo--;
        if (me.Ammo <= 0)
            StartReload(me);
        Sync(me);

        way = way.Normalized();
        var side = way.Cross(Vector3.Up).Length() > 0.01f ? way.Cross(Vector3.Up).Normalized() : Vector3.Right;
        var up = side.Cross(way);
        var color = ColorOf(mode);
        var hits = new List<(Enemy Enemy, bool Weak)>();
        var ends = new Vector3[mode.Pellets ?? 1];
        for (var i = 0; i < ends.Length; i++)
        {
            var spread = (float)(mode.SpreadRad ?? 0);
            var flight = (way + side * (GD.Randf() * 2 - 1) * spread + up * (GD.Randf() * 2 - 1) * spread).Normalized() * (float)mode.Range;
            var hit = Cast(eye, flight, true);
            ends[i] = hit?.At ?? eye + flight;
            if (hit?.What.GetParent() is not Enemy enemy)
                continue;
            var weak = hit.Value.What.Name == "Weak";
            hits.Add((enemy, weak));
            Rpc(nameof(ShowImpact), ends[i], color, weak);
        }
        Rpc(nameof(ShowShot), me.Id, eye + way * 3 + side * 0.45f - up * 0.32f, ends, color);
        var killed = false;
        foreach (var (enemy, weak) in hits)
            killed |= Damage(enemy, me, mode, weak);
        if (hits.Count > 0)
            RpcId(me.Id, nameof(ShowLanded), (hits.Exists(h => h.Weak), killed) switch
            {
                (true, true) => "weakpoint_kill", (false, true) => "kill", (true, false) => "weakpoint", _ => "hit",
            });
    }

    // True if that killed it.
    private bool Damage(Enemy enemy, Fighter by, AmmoMode mode, bool weak)
    {
        if (enemy.Hp <= 0)
            return false; // an earlier pellet
        var hit = CombatMath.ResolveHit(mode, by.Owned, new Target(TargetKind.Enemy, enemy.SlowUntil > Now, weak));
        return Harm(enemy, hit.Damage, by);
    }

    internal bool Harm(Enemy enemy, double amount, Fighter by)
    {
        if (enemy.Hp <= 0)
            return false;
        enemy.Hp = Math.Max(0, enemy.Hp - amount);
        if (enemy.Hp > 0)
            return false;
        Remove(enemy);
        // A quick kill on the hook gives the hook back.
        if (enemy.HookedBy == by && CombatMath.ShouldRefundHook(enemy.HookedAt, Now))
            by.AbilityReadyAt = Now;
        Sync(by);
        if (enemy.Def.Trait == Trait.Burst) // shot in time, it takes its neighbours along
            Blast(enemy.At, Tuning.Enemies.BurstRadius, Tuning.Enemies.BurstHarm, enemy.Color, by);
        return true;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true)]
    private void AskReload()
    {
        if (Asking is { } me)
            StartReload(me);
    }

    private void StartReload(Fighter me)
    {
        if (Now < me.ReloadUntil || me.Ammo >= me.Mode.MagSize)
            return;
        me.ReloadStart = Now;
        me.ReloadUntil = Now + CombatMath.GetReloadDuration(me.Mode.ReloadTime / me.Bonus.Reload, me.Owned, me.Hp / Fighter.MaxHp).Duration;
        Sync(me);
    }

    // --- The Grappling Hook -------------------------------------------------------------------------------------------------

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true)]
    private void AskAbility(Vector3 eye, Vector3 way)
    {
        if (Asking is not { } me || !way.IsFinite() || way.Length() < 0.01f || Now < me.AbilityReadyAt || Now - me.LastHook < 0.25)
            return;
        me.LastHook = Now;
        way = way.Normalized();
        if (!eye.IsFinite() || eye.DistanceTo(me.Face) >= FurthestEye)
            eye = me.Face;
        var reach = way * (float)CombatMath.NktHookRange;
        var hit = Cast(eye, reach, true);
        var end = hit?.At ?? eye + reach;
        if ((hit?.What.GetParent() as Enemy ?? NearMiss(eye, way, eye.DistanceTo(end))) is { } enemy)
        {
            me.AbilityReadyAt = Now + me.Class.Ability.Cooldown;
            HookEnemy(enemy, me, 0);
            RpcId(me.Id, nameof(ShowLanded), "hit");
        }
        else
        {
            if (hit != null) // out of range costs nothing: the rope snaps back
            {
                me.AbilityReadyAt = Now + me.Class.Ability.Cooldown;
                me.ReelAt = end;
                me.ReelFar = end.DistanceTo(me.Body.GlobalPosition) >= CombatMath.NktBurstFlight;
                me.ReelUntil = Now + end.DistanceTo(eye) / Tuning.Movement.HookSpeed + 0.7;
            }
            Rpc(nameof(ShowHook), me.Id, end, 0, hit != null);
        }
        Sync(me);
    }

    // The enemy closest to the line, if nothing solid is in front of it.
    private Enemy? NearMiss(Vector3 eye, Vector3 way, float reach)
    {
        Enemy? best = null;
        var least = (float)CombatMath.NktHookAssist;
        foreach (var enemy in Enemies)
        {
            var to = enemy.Middle - eye;
            var along = to.Dot(way);
            var off = (to - way * along).Length() - enemy.Size;
            if (along > 0 && along < reach && off < least)
                (best, least) = (enemy, off);
        }
        return best;
    }

    private void HookEnemy(Enemy enemy, Fighter by, int side)
    {
        enemy.Hook(by, side, Now);
        Rpc(nameof(ShowHook), by.Id, enemy.Middle, enemy.No, true);
    }

    // On arrival more hooks fly out at the closest enemies in sight: one ahead, one to each side.
    private void HookAround(Fighter me)
    {
        var at = me.Body.GlobalPosition;
        var near = Enemies.Where(e => !e.OnHook && e.At.DistanceTo(at) <= CombatMath.NktBurstReach && Cast(at, e.At - at, false) == null)
            .OrderBy(e => e.At.DistanceTo(at)).Take(CombatMath.NktBurstHooks).ToList();
        for (var i = 0; i < near.Count; i++)
            HookEnemy(near[i], me, (i + 1) / 2 * (i % 2 == 1 ? 1 : -1));
    }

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
        foreach (var me in Fighters.Values)
        {
            if (me.ReloadUntil > 0 && Now >= me.ReloadUntil)
            {
                me.Ammo = me.Mode.MagSize;
                me.ReloadUntil = 0;
                Sync(me);
            }
            if (me.ReelAt is not { } goal)
                continue;
            if (me.Hp <= 0 || Now > me.ReelUntil)
            {
                me.ReelAt = null;
            }
            else if (me.Body.GlobalPosition.DistanceTo(goal) < 12)
            {
                me.ReelAt = null;
                if (me.ReelFar)
                    HookAround(me);
            }
        }
        RunBolts(delta);
        for (var i = Enemies.Count - 1; i >= 0; i--)
            if (i < Enemies.Count) // one may take others along
                Enemies[i].Step(this, delta, Now);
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
        var free = Arena.Holes.Where(h => !Fighters.Values.Any(f => f.Hp > 0 && f.Body.GlobalPosition.DistanceTo(h.At) < Tuning.Waves.PlayerDistance)).ToList();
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
            var to = f.Body.GlobalPosition - enemy.At;
            var far = new Vector2(to.X, to.Z).Length();
            if (f.Hp > 0 && far <= CombatMath.AggroRange + f.Class.AggroBonus + enemy.Def.Sees && far < least)
                (best, least) = (f, far);
        }
        return best;
    }

    public void Hurt(Fighter who, double amount, Vector3 from)
    {
        who.Hp = Math.Max(0, who.Hp - amount);
        if (who.Hp <= 0)
        {
            (who.ReloadUntil, who.ReelAt) = (0, null);
            who.RespawnAt = Now + (_state.Phase == Phase.Testing ? 1.5 : CombatMath.GetRespawnDuration(++who.Deaths));
        }
        Sync(who);
        RpcId(who.Id, nameof(ShowBite), amount, from);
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
        _state.OnEnemyRemoved(Fighters.Keys);
        if (_state.Phase == Phase.Waiting)
            _untilWave = BetweenWaves;
    }

    // --- To the screens ---------------------------------------------------------------------------------------------------------

    private void Sync(Fighter f) => Rpc(nameof(ShowFighter), f.Id, f.Ammo, f.Hp, f.ReloadStart, f.ReloadUntil, f.AbilityReadyAt, f.RespawnAt);

    [Rpc(CallLocal = true)]
    private void ShowFighter(int id, int ammo, double hp, double reloadStart, double reloadUntil, double abilityReadyAt, double respawnAt)
    {
        if (!Fighters.TryGetValue(id, out var f))
            return;
        (f.Ammo, f.Hp, f.ReloadStart, f.ReloadUntil, f.AbilityReadyAt, f.RespawnAt) = (ammo, hp, reloadStart, reloadUntil, abilityReadyAt, respawnAt);
        (f.Body as Mate)?.Alive(hp > 0);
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
    private void ShowImpact(Vector3 at, Color color, bool weak) => Fx.Impact(at, color, weak);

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
    private void ShowHook(int owner, Vector3 at, int enemy, bool holds)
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
