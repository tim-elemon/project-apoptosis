using System;
using System.Linq;
using System.Threading.Tasks;
using Apoptosis.Rules;
using Godot;

namespace Apoptosis;

/// <summary>Fires the shotgun, throws the hook and lets enemies swim to the organ. Run by tools/check.sh with a fixed step, faster than real time.</summary>
public partial class FightTest : Node3D
{
    private readonly Arena _arena = Arena.Create("heart");
    private readonly Player _player = new() { Name = "Player" };
    private Match _match = null!;
    private bool _good = true;

    private void Check(bool good, string what)
    {
        _good &= good;
        GD.Print(good ? "ok      " : "FAILED  ", what);
    }

    private float Free(Vector3 eye, Vector3 way) => _match.Cast(eye, way.Normalized() * 200, false) is { } hit ? hit.At.DistanceTo(eye) : 200;

    private async Task Steps(double seconds)
    {
        for (var i = 0; i < seconds * 120; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }

    // Seconds until it is so, or `most`.
    private async Task<double> Until(Func<bool> so, double most)
    {
        var start = _match.Now;
        while (!so() && _match.Now - start < most)
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        return _match.Now - start;
    }

    public override async void _Ready()
    {
        try
        {
            await Fight();
        }
        catch (Exception e)
        {
            Check(false, e.ToString()); // or it would wait forever
        }
        GD.Print(_good ? "fight passed" : "fight FAILED");
        GetTree().Quit(_good ? 0 : 1);
    }

    // A match of two waves: one enemy gets through, a player dies and returns, both waves are cleared. Then one is lost.
    private async Task Waves(Fighter me)
    {
        _match.Waves = 2;
        _match.Begin();
        await Until(() => _match.Enemies.Count > 0, 10);
        Check(_match.Board is { Phase: Phase.Wave, Wave: 1, Total: 2 }, $"wave 1 of 2, {_match.Board.Left} to come");
        _player.Place(_arena.Organ + new Vector3(0, 90, 0), 0); // out of their sight, or they would come for the player
        var waited = await Until(() => _match.Board.Organ < _match.Board.OrganMax, 60);
        Check(waited < 60, $"left alone, the first one bites the organ after {waited:0} s: {_match.Board.Organ:0} of {_match.Board.OrganMax:0} left");

        _player.Body.Reel(null, me.Body.GlobalPosition + Vector3.Up * 60);
        _match.Hurt(me, 1000, Vector3.Zero);
        await Steps(0.1);
        Check(!_player.Body.Reeling, "dying ends a flight along the hook");
        Check(me.Hp == 0 && me.RespawnAt > _match.Now, "a player dies");
        waited = await Until(() => me.Hp > 0, 30);
        Check(me.Hp == Fighter.FullHp && me.Body.GlobalPosition.DistanceTo(_arena.SpawnPos) < 20, $"and is back at the start after {waited:0.0} s");

        await Clear(0);
        Check(_match.Board is { Phase: Phase.Victory, Wave: 2 }, $"both waves cleared: {_match.Board.Phase} in wave {_match.Board.Wave}");
        _match.Again();
        Check(_match.Board.Phase != Phase.Defeat && _match.Enemies.Count == 0, "again from the start");
        await Until(() => _match.Enemies.Count > 0, 10);
        await Clear(100);
        Check(_match.Board is { Phase: Phase.Defeat, Organ: 0 } && _match.Enemies.Count == 0, $"the organ dies of too many bites: {_match.Board.Phase}, killed by {_match.Board.Killer}");
    }

    // Takes every enemy out as it comes, each with this much damage to the organ, until the match is over.
    private async Task Clear(double bite)
    {
        for (var i = 0; i < 1500 && !_match.Over; i++)
        {
            foreach (var foe in _match.Enemies.ToList())
                _match.ReachOrgan(foe, bite);
            await Steps(0.1);
        }
    }

    private async Task Fight()
    {
        Keys.Register();
        AddChild(_arena);
        AddChild(Fx.Create("heart"));
        AddChild(_match = Match.Create(_arena));
        var me = _match.Join(1, _player.Body, "NKT", 4);
        _player.Match = _match;
        AddChild(_player);
        AddChild(Hooks.Create(_match, _player));
        var landed = "";
        _match.Landed += how => landed = how;
        _match.Begin();
        _player.Place(_arena.SpawnPos + Vector3.Up * 4, Mathf.Pi);
        _arena.Still = true; // or the lane chosen now is another one later
        await Steps(1);
        await Until(() => _player.Body.Grounded, 5);

        me.Hp = 50;
        await Steps(3.05);
        Check(me.Hp is >= 53 and <= 54, $"health comes back, 1 a second: {me.Hp} after 3 s from 50");
        me.Ammo = 0;
        Input.ActionPress("fire");
        await Until(() => me.ReloadUntil > 0, 1);
        Input.ActionRelease("fire");
        Check(me.ReloadUntil > 0, "firing an empty gun reloads it");
        await Until(() => me.ReloadUntil == 0, 5);

        // The way it can see furthest, so that nothing stands between it and what it aims at.
        var eye = me.Face;
        var way = Enumerable.Range(0, 64).Select(i => new Vector3(Mathf.Sin(i * 0.1f), 0.12f, Mathf.Cos(i * 0.1f)).Normalized())
            .MaxBy(w => Math.Min(Free(eye, w), Free(eye, w * 70 + Vector3.Up * 3))); // also just above, for the hook that misses
        me.Look = new Vector3(way.X, 0, way.Z).Normalized();

        var foe = _match.Spawn("Staphylococcus", eye + way * 25);
        await Steps(0.05);
        var shells = me.Ammo;
        _match.Fire(me.Face, foe.Middle - me.Face);
        Check(me.Ammo == shells - 1 && foe.Hp < foe.MaxHp && landed != "", $"a shell of {me.Mode.Pellets} pellets: {foe.MaxHp - foe.Hp:0} of {foe.MaxHp:0} damage, {landed}");
        _match.Fire(me.Face, foe.Middle - me.Face);
        Check(me.Ammo == shells - 1, "no second shot before the gun is ready");
        for (var i = 0; i < 20 && foe.Hp > 0; i++)
        {
            await Until(() => me.ReloadUntil == 0, 3);
            await Steps(me.FireCooldown(_match.Now));
            _match.Fire(me.Face, foe.Middle - me.Face);
        }
        Check(foe.Hp == 0 && landed.EndsWith("kill") && _match.Enemies.Count == 0, $"shot dead, {landed}");
        _match.Reload();
        var waited = await Until(() => me.ReloadUntil == 0, 5);
        Check(me.Ammo == me.Mode.MagSize && waited > 0.5, $"full again after {waited:0.0} s");

        // Against the current of what a cheat could send.
        _match.Fire(me.Face + Vector3.Up * 60, way);
        _match.Fire(me.Face, new Vector3(float.NaN, 0, 0));
        Check(me.Ammo == me.Mode.MagSize, "shots from elsewhere or nowhere do not count");

        foe = _match.Spawn("Salmonella", me.Face + way * 70);
        await Steps(0.05);
        _match.Ability(me.Face, foe.Middle - me.Face + Vector3.Up * 3);
        Check(foe.OnHook, "a hook that just misses still catches");
        waited = await Until(() => foe.At.DistanceTo(me.Face) < 8, 3);
        Check(waited < 1, $"pulled in from 70 studs in {waited:0.00} s, now {foe.At.DistanceTo(me.Face):0.0} away");
        await Steps(0.4);
        Check(foe.OnHook, "held in front of the face");
        foe.Hp = 1;
        _match.Fire(me.Face, foe.Middle - me.Face);
        Check(foe.Hp == 0 && me.AbilityReadyAt <= _match.Now, "a quick kill gives the hook back");

        var wall = _match.Cast(me.Face, way * 240, false)!.Value.At;
        for (var i = 0; i < 3; i++)
            _match.Spawn(new[] { "Staphylococcus", "Streptococcus", "Salmonella" }[i], wall - way * 25 + new Vector3(i * 8 - 8, 12, 0)); // above the lane, where the player arrives
        await Steps(0.1);
        var from = me.Body.GlobalPosition;
        _match.Ability(me.Face, way);
        waited = await Until(() => _player.Body.Reeling, 0.2);
        await Until(() => !_player.Body.Reeling, 4);
        Check(from.DistanceTo(me.Body.GlobalPosition) > from.DistanceTo(wall) - 16, $"flew {from.DistanceTo(me.Body.GlobalPosition):0} of {from.DistanceTo(wall):0} studs along the hook");
        await Until(() => _match.Enemies.Exists(e => e.OnHook), 1);
        Check(_match.Enemies.Exists(e => e.OnHook), $"on arrival {_match.Enemies.Count(e => e.OnHook)} enemies are hooked too");
        await Kinds(me);
        await Waves(me);
    }

    // What the special enemies do, one after the other, above the player's head where nothing is in the way.
    private async Task Kinds(Fighter me)
    {
        async Task<Enemy> Come(string id, Vector3 off)
        {
            while (_match.Enemies.Count > 0)
                _match.ReachOrgan(_match.Enemies[^1], 0);
            _player.Place(_arena.SpawnPos + Vector3.Up * 4, Mathf.Pi);
            me.Hp = Fighter.FullHp;
            me.AbilityReadyAt = 0;
            await Steps(0.3);
            var one = _match.Spawn(id, me.Body.GlobalPosition + off);
            await Steps(0.02);
            return one;
        }

        var foe = await Come("EColi", new Vector3(0, 20, 35));
        await Until(() => me.Hp < Fighter.FullHp, 6);
        Check(me.Hp < Fighter.FullHp && foe.At.DistanceTo(me.Body.GlobalPosition) > 25, $"E. coli hits from {foe.At.DistanceTo(me.Body.GlobalPosition):0} studs away for {Fighter.FullHp - me.Hp:0.0}");

        foe = await Come("Klebsiella", new Vector3(0, 20, -78));
        var rest = foe.Def.RangedRange * 0.65;
        float Away() => foe.At.DistanceTo(_arena.Organ); // I am behind it, out of its sight
        await Until(() => Away() < rest + 1, 8);
        await Steps(1);
        Check(Math.Abs(Away() - rest) < 2, $"a shooter stops {Away():0.0} studs away, wanted {rest:0.0}");

        // It cannot get on: up, aside, and then back to a hole.
        foe = await Come("Staphylococcus", new Vector3(0, 20, 45));
        (foe.SlowUntil, foe.SlowFactor) = (double.MaxValue, 0);
        var from = foe.At;
        await Steps(1.2);
        var up = foe.At - from;
        await Steps(1.1);
        var aside = foe.At - from - up;
        await Steps(1.1);
        var hole = _arena.Holes.Min(h => h.At.DistanceTo(foe.At));
        Check(Math.Abs(up.Y - 10) < 1 && new Vector2(aside.X, aside.Z).Length() > 12 && hole < 8, $"a stuck one goes up {up.Y:0}, aside {new Vector2(aside.X, aside.Z).Length():0}, then to {hole:0.0} from a hole");

        foe = await Come("Aspergillus", new Vector3(0, 11, 0));
        var other = _match.Spawn("Staphylococcus", foe.At + Vector3.Up * 12);
        var waited = await Until(() => me.Hp < Fighter.FullHp, 3);
        Check(waited is > 0.5 and < 1.2 && other.Hp == other.MaxHp && !_match.Enemies.Contains(foe), $"Aspergillus bursts after {waited:0.00} s: {Fighter.FullHp - me.Hp:0} harm to me, none to its neighbour");

        foe = await Come("Aspergillus", new Vector3(0, 30, 0));
        other = _match.Spawn("Staphylococcus", foe.At + Vector3.Up * 12);
        await Steps(0.02);
        foe.Hp = 1;
        await Until(() => me.ReloadUntil == 0, 3);
        await Steps(me.FireCooldown(_match.Now));
        _match.Fire(me.Face, foe.Middle - me.Face);
        Check(foe.Hp == 0 && other.Hp <= other.MaxHp - Tuning.Enemies.BurstHarm && me.Hp == Fighter.FullHp, $"shot in time it hurts its neighbour for {other.MaxHp - other.Hp:0}, not me");

        foe = await Come("Candida", new Vector3(0, 14, 0));
        foe.Hp = 1;
        await Steps(me.FireCooldown(_match.Now));
        _match.Fire(me.Face, foe.Middle - me.Face);
        Check(_match.Enemies.Count(e => e.Def.Id == "CandidaBud") == 2, "a dead Candida leaves two buds");
        foe = await Come("Candida", new Vector3(0, 14, 0));
        _match.ReachOrgan(foe, 0);
        Check(_match.Enemies.Count == 0, "and none if it reached the organ");

        foe = await Come("Trypanosoma", new Vector3(0, 45, 0));
        var (fastest, at) = (0f, foe.At);
        await Until(() =>
        {
            fastest = Math.Max(fastest, foe.At.DistanceTo(at) * 120);
            at = foe.At;
            return fastest > 80;
        }, 2);
        Check(fastest is > 80 and < 100, $"Trypanosoma charges at {fastest:0}");

        foe = await Come("TumorCell", new Vector3(0, 30, 0));
        at = foe.At;
        await Steps(1);
        Check(foe.At == at, "a tumor cell stays where it is");
        _match.ReachOrgan(foe, 0);
    }
}
