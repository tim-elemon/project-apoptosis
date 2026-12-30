using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Apoptosis.Rules;
using Godot;
using C = Apoptosis.Rules.CombatMath;
using P = Apoptosis.Rules.Tuning.Perks;

namespace Apoptosis;

/// <summary>Tries every card, perk, gun and ultimate once in a real arena, and fails if one of them has no check here. Run by tools/check.sh with a fixed step.</summary>
public partial class CardTest : Node3D
{
    private readonly Arena _arena = Arena.Create("heart");
    private readonly Player _player = new() { Name = "Player" };
    private readonly Dictionary<string, (string Class, Func<Task> Try)> _tries = [];
    private readonly HashSet<string> _flashed = [];
    private readonly List<string> _bad = [];
    private Match _match = null!;
    private Fighter _me = null!;
    private Vector3 _way;
    private string _landed = "", _cue = "", _now = "";

    private double Now => _match.Now;

    private void Check(bool good, string what)
    {
        if (!good)
            _bad.Add($"{_now}: {what}");
        GD.Print(good ? "ok      " : "FAILED  ", _now.PadRight(20), what);
    }

    private static bool Near(double a, double b, double off = 0.6) => Math.Abs(a - b) <= off;

    private async Task Steps(double seconds)
    {
        for (var i = 0; i < seconds * 120; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }

    private async Task<double> Until(Func<bool> so, double most)
    {
        var start = Now;
        while (!so() && Now - start < most)
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        return Now - start;
    }

    public override async void _Ready()
    {
        try
        {
            await All();
        }
        catch (Exception e)
        {
            Check(false, e.ToString()); // or it would wait forever
        }
        foreach (var bad in _bad)
            GD.Print("FAILED  ", bad);
        GD.Print(_bad.Count == 0 ? "cards passed" : $"cards FAILED: {_bad.Count}");
        GetTree().Quit(_bad.Count == 0 ? 0 : 1);
    }

    private async Task All()
    {
        Keys.Register();
        _arena.Still = true; // from the start, so that every run has the same ground
        AddChild(_arena);
        AddChild(Fx.Create("heart"));
        AddChild(_match = Match.Create(_arena));
        _me = _match.Join(1, _player.Body, "NKT", 10);
        _player.Match = _match;
        AddChild(_player);
        var hooks = Hooks.Create(_match, _player);
        AddChild(hooks);
        AddChild(Acts.Create(_match, _player, hooks));
        AddChild(new Hud { Match = _match, Player = _player });
        _match.Landed += how => _landed = how;
        _match.Cued += text => _cue = text;
        _match.Flashed += id => _flashed.Add(id);
        _match.Begin();
        await Be("NKT"); // stands where every try starts
        await Steps(0.5);
        var eye = _me.Face;
        float Free(Vector3 from, Vector3 to) => _match.Cast(from, to.Normalized() * 200, false) is { } hit ? hit.At.DistanceTo(from) : 200;
        // The longest that ends at a wall, with room above it, and well past the organ, which would swallow whoever comes near.
        bool Good(Vector3 w) => Free(eye, w) is > 130 and < 200 && Free(eye, w * 40 + Vector3.Up * 16) > 60 && Free(eye, w * 40 + Vector3.Up * 32) > 60
            && (_arena.Organ - eye).Cross(w).Length() > Match.OrganRadius + 14;
        _way = Enumerable.Range(0, 640).Select(i => new Vector3(Mathf.Sin(i * 0.05f), 0.12f + i / 128 * 0.04f, Mathf.Cos(i * 0.05f)).Normalized()).MaxBy(w => Good(w) ? Free(eye, w) : 0);
        Check(Good(_way), $"an open lane of {Free(eye, _way):0} studs");

        Macrophage();
        Neutrophil();
        BCell();
        Nkt();
        var all = Adaptations.Pool.Select(a => a.Id).Concat(Progression.Tracks.Values.SelectMany(t => t.Choices.Values).SelectMany(c => c).Select(c => c.Id)).ToList();
        _now = "all";
        Check(all.All(_tries.ContainsKey), $"{all.Count} cards, perks, guns and ultimates have a check; missing: {string.Join(' ', all.Where(id => !_tries.ContainsKey(id)))}");
        var only = Shoot.Arg("only", "");
        foreach (var (id, (kind, attempt)) in _tries.Where(t => only == "" || only.Split(',').Contains(t.Key)))
        {
            _now = id;
            await Be(kind, id);
            await attempt();
        }
        _now = "a wave";
        if (only == "")
            await Wave();
    }

    // A new body of that class with that card or perk, alone at the start.
    private async Task Be(string kind, params string[] with)
    {
        foreach (var id in _match.Fighters.Keys.Where(id => id != 1).ToList())
        {
            _match.Fighters[id].Body.QueueFree();
            _match.Fighters.Remove(id);
        }
        while (_match.Enemies.Count > 0)
            _match.ReachOrgan(_match.Enemies[^1], 0);
        _match.Rebuild(kind, with.Where(id => Adaptations.GetById(id) == null).ToArray(), with.Where(id => Adaptations.GetById(id) != null).ToArray());
        _player.Body.Stop();
        _player.Place(_arena.SpawnPos + Vector3.Up * 4, Mathf.Atan2(-_way.X, -_way.Z));
        await Until(() => _player.Body.Grounded, 3);
        await Steps(0.05);
        _me.LastShot = -1;
        (_landed, _cue) = ("", "");
        _flashed.Clear();
    }

    // It keeps still, and survives unless `hp` says otherwise. From behind its weak spot is out of the way.
    private async Task<Enemy> Foe(float far, double hp = 1e5, Vector3 off = default, bool faces = false, string id = "Staphylococcus")
    {
        var at = _me.Face + _way * far + off;
        var foe = _match.Spawn(id, at);
        foe.Facing = Basis.LookingAt(faces ? _me.Face - at : at - _me.Face).GetRotationQuaternion();
        foe.RootUntil = 1e9;
        foe.Hp = hp;
        await Steps(0.02);
        return foe;
    }

    private async Task<double> Fire(Enemy foe, bool weak = false, double wait = 0)
    {
        await Until(() => _me.ReloadUntil == 0 && Now >= _me.LastShot + _me.FireCooldown(Now), 5);
        if (wait > 0)
            await Steps(wait);
        var before = foe.Hp;
        _match.Fire(_me.Face, (weak ? foe.WeakSpot : foe.Middle) - _me.Face);
        return before - foe.Hp;
    }

    private void Use(Vector3? way = null, bool held = false) => _match.Ability(_me.Face, way ?? _way, held);

    private void Ultimate()
    {
        _me.UltReadyAt = 0;
        _match.Ultimate(_me.Face, _way);
    }

    private Fighter Friend(Vector3 off)
    {
        var body = Mate.Create(Classes.NKT);
        AddChild(body);
        body.GlobalPosition = _me.At + off;
        body.MoveTo(body.GlobalPosition, 0, 0);
        var friend = _match.Join(2, body, "NKT", 1);
        friend.ChipsAt = double.PositiveInfinity; // nobody sits there to be told
        return friend;
    }

    private int Slot(string mode) => Array.IndexOf(_me.Class.ModeOrder, mode);

    private double Hit(double damage) => Math.Floor(damage + 0.5);

    private void Try(string kind, string id, Func<Task> attempt) => _tries[id] = (kind, attempt);

    // -------------------------------------------------------------------------------------------------------------------

    private void Macrophage()
    {
        const string kind = "Macrophage";
        Try(kind, "class macrophage", async () =>
        {
            var foe = await Foe(30);
            Check(Near(await Fire(foe), 20), "Phagocyte does 20");
            var rounds = _me.Ammo;
            _match.Slot(1);
            var near = await Foe(30, off: Vector3.Up * 6);
            Check(Near(await Fire(foe), 10) && near.Hp < 1e5 && foe.SlowUntil > Now + 2.9 && Near(foe.SlowFactor, 0.45, 0.01), "Cytokine does 10 around it and slows to 0.45");
            _match.Slot(0);
            Check(_me.Ammo == rounds, "each ammo keeps its own magazine");
            var friend = Friend(_way * 20);
            friend.Hp = 50;
            await Steps(0.1);
            _match.Slot(2);
            await Until(() => Now >= _me.LastShot + _me.FireCooldown(Now), 2);
            _match.Fire(_me.Face, friend.At - _me.Face);
            Check(Near(friend.Hp, 68, 1.1) && _landed == "heal", $"Repair heals 18: {friend.Hp:0}");
            Use();
            Check(_me.RallyUntil > Now + 5.9 && friend.RallyUntil > Now + 5.9 && Near(_me.AbilityReadyAt - Now, 14), "Rallying Ligands: 6 s for both, ready after 14");
        });
        Try(kind, "macrophage_mortar", async () =>
        {
            var foe = await Foe(30);
            var other = await Foe(30, off: Vector3.Up * 9);
            await Fire(foe);
            await Until(() => foe.Hp < 1e5, 3);
            Check(foe.Hp < 1e5 && other.Hp < 1e5, $"a glob flies there and bursts: {1e5 - foe.Hp:0} and {1e5 - other.Hp:0}");
        });
        Try(kind, "sticky_pseudopods", async () =>
        {
            _match.Slot(1);
            var (a, b) = (await Foe(40, off: Vector3.Up * 30), await Foe(40, off: Vector3.Up * 6));
            var hits = $"{await Fire(a):0} and {await Fire(b):0}";
            await Steps(1);
            Check(a.At.DistanceTo(b.At) < 13 && _flashed.Contains(_now), $"two pinned ones ({hits}) meet: {a.At.DistanceTo(b.At):0.0} apart");
        });
        Try(kind, "triage_splash", async () =>
        {
            var friend = Friend(_way * 20);
            var foe = await Foe(20, off: Vector3.Up * 15);
            await Steps(0.1);
            _match.Slot(2);
            _match.Fire(_me.Face, friend.At - _me.Face);
            Check(Near(1e5 - foe.Hp, 40), $"healing hurts who is near them for {1e5 - foe.Hp:0}");
        });
        Try(kind, "phagocytic_chain", async () =>
        {
            var foe = await Foe(30, 1);
            var other = await Foe(30, off: Vector3.Up * 12);
            await Fire(foe);
            Check(Near(1e5 - other.Hp, 13) && other.SlowUntil > Now + 2.9, $"a kill splits onto its neighbour for {1e5 - other.Hp:0} and slows it");
        });
        Try(kind, "cross_presentation", async () =>
        {
            var foe = await Foe(30);
            foe.Slow(Now + 5, 0.5);
            Check(Near(await Fire(foe), 42), "22 more on a slowed one");
        });
        Try(kind, "mucus_trap", async () =>
        {
            _match.Slot(1);
            await Fire(await Foe(30));
            Check(_match.Zones.Exists(z => z.Kind == "MucusTrap" && Near(z.Radius, 11)), "Cytokine leaves a net, 11 wide");
            var swims = await Foe(30, off: Vector3.Up * 2);
            swims.RootUntil = 0;
            await Steps(0.05);
            var from = swims.At;
            await Steps(0.25);
            Check(swims.At.DistanceTo(from) / 0.25 < swims.Def.Speed * 0.6, $"and who swims in it does {swims.At.DistanceTo(from) / 0.25:0.0} instead of {swims.Def.Speed}");
        });
        Try(kind, "vortex_engulf", async () =>
        {
            var foe = await Foe(20);
            var before = foe.At.DistanceTo(_me.At);
            Use();
            Check(Near(1e5 - foe.Hp, 40), "40 around me");
            await Steps(1);
            Check(Near(foe.At.DistanceTo(_me.At) - before, 20, 4), $"and thrown back {foe.At.DistanceTo(_me.At) - before:0} studs");
        });
        Try(kind, "cytokine_echo", async () =>
        {
            _match.Slot(1);
            var foe = await Foe(30);
            var behind = await Foe(60);
            var first = await Fire(foe);
            await Fire(foe);
            var before = behind.Hp;
            Check(Near(await Fire(foe), first + 45) && Near(before - behind.Hp, first + 45), "the third is a beam through both, 45 more");
        });
        Try(kind, "repair_conduit", async () =>
        {
            var friend = Friend(_way * 20);
            Use();
            await Steps(0.1);
            _match.Slot(2);
            var before = _me.AbilityReadyAt;
            _match.Fire(_me.Face, friend.At - _me.Face);
            Check(Near(before - _me.AbilityReadyAt, 3, 0.01), "healing a teammate takes 3 s off");
        });
        Try(kind, "antigen_tag", async () =>
        {
            _me.Hp = 50;
            Use();
            var before = _me.AbilityReadyAt;
            var foe = await Foe(20, 1, faces: true);
            await Fire(foe, true);
            var drop = _match.Zones.Find(z => z.Kind == "Antigen");
            Check(drop != null, "a weak point kill drops an antigen");
            if (drop == null)
                return;
            _player.Place(drop.At + Vector3.Up * 2, 0);
            await Steps(0.1);
            Check(_me.Hp >= 75 && Near(before - _me.AbilityReadyAt, 4, 0.01) && !_match.Zones.Contains(drop), "picked up: 25 health, 4 s less");
        });
        Try(kind, "engulfment_dash", async () =>
        {
            Use();
            var before = _me.RallyUntil;
            await Fire(await Foe(30, 1));
            Check(Near(_me.RallyUntil - before, 1, 0.01), "a kill during the buff adds 1 s");
        });
        Try(kind, "complement_cascade", async () =>
        {
            var (a, b, c) = (await Foe(30, 1), await Foe(30, 1, Vector3.Up * 20), await Foe(30, off: Vector3.Up * 40));
            a.Slow(Now + 5, 0.5);
            b.Slow(Now + 5, 0.5);
            await Fire(a);
            Check(b.Hp == 0 && Near(1e5 - c.Hp, 45), "a slowed kill blasts for 45, and that kill blasts on");
        });
        Try(kind, "giant_cell", async () =>
        {
            for (var i = 0; i < 13; i++)
                await Fire(await Foe(30, 1));
            Check(_me.MaxHp == 160 && Near(_me.Grown, 1.3, 0.001), $"12 kills count: {_me.MaxHp} health, {_me.Grown:0.00} times as large");
            Check(Near(await Fire(await Foe(30)), Hit(20 * 1.48)), "and 48% more damage");
            await Steps(P.GiantFade + 0.2);
            Check(_me.MaxHp == 155, "one is lost after 5 s");
            var late = await Foe(30, 1);
            _match.Hurt(_me, 1000, Vector3.Zero);
            _match.Harm(late, 5, _me);
            Check(late.Hp <= 0 && _me.Hp == 0, "a kill after my death does not wake me");
            await Until(() => _me.Hp > 0, 20);
        });
        Try(kind, "cytokine_storm", async () =>
        {
            for (var i = 0; i < 10; i++)
            {
                var foe = await Foe(30, 1);
                foe.Slow(Now + 5, 0.5);
                if (i == 9)
                    (await Foe(60, off: Vector3.Up * 9)).RootUntil = 0;
                await Fire(foe);
            }
            Check(_match.Enemies.Count == 1 && Near(_match.Enemies[0].RootUntil - Now, 4, 0.1) && _cue == "CYTOKINE STORM", "10 slowed kills freeze everybody for 4 s");
        });
        Try(kind, "engulf", async () =>
        {
            _me.Hp = 50;
            var foe = await Foe(14);
            foe.Hp = foe.MaxHp * 0.3;
            await Until(() => foe.Hp <= 0, 2);
            Check(foe.Hp <= 0 && Near(_me.Hp, 62, 1.1) && _cue == "EATEN  +12", $"drawn in and eaten: {_cue}");
        });
        Try(kind, "combo_chamber", async () =>
        {
            _match.Slot(1);
            _match.Slot(0);
            var foe = await Foe(30);
            Check(Near(await Fire(foe), 60) && Near(await Fire(foe), 20), "the first shot after a switch does 3 times as much");
        });
        Try(kind, "opsonin_shield", async () =>
        {
            _match.Slot(2);
            _me.Ammo = 1;
            _match.Tell(Moved.Aim);
            var foe = await Foe(30, id: "EColi");
            _match.Spit(foe, _me.At);
            await Until(() => _me.Ammo > 1, 2); // before it spits again by itself
            Check(_me.Hp == _me.MaxHp && _me.Ammo == 5, $"a bolt gives 4 rounds and no harm: {_me.Ammo}");
        });
        Try(kind, "tissue_graft", async () =>
        {
            _match.Slot(2);
            var down = Vector3.Down;
            _match.Fire(_me.Face, down);
            var graft = _match.Zones.Find(z => z.Kind == "TissueGraft");
            Check(graft != null && Near(graft.Radius, 10), "Repair on flesh plants a patch");
            _me.Hp = 50;
            await Steps(2.01);
            Check(_me.Hp is > 61 and < 66, $"which heals 6 a second: {_me.Hp:0} after 2 s from 50");
            var foe = await Foe(3, 1);
            foe.At = _me.At + Vector3.Up * 5;
            _match.Harm(foe, 5, _me);
            Check(Near(graft!.Radius, 12), "a kill inside makes it grow");
        });
        Try(kind, "ligand_beacon", async () =>
        {
            Use();
            await Steps(7);
            Check(_me.RallyUntil > Now, "the buff stays in its place");
            _player.Place(_me.At + Vector3.Up * 300, 0);
            await Steps(1.7);
            Check(_me.RallyUntil < Now, "and not with me");
        });
        Try(kind, "fever", async () =>
        {
            var foe = await Foe(60);
            Ultimate();
            await Steps(3);
            Check(foe.SlowUntil > Now && foe.SlowFactor <= 0.5 && Near(1e5 - foe.Hp, 60, 4), $"half as fast, and {1e5 - foe.Hp:0} harm in 3 s");
        });
        Try(kind, "swallow", async () =>
        {
            Ultimate();
            Check(_cue == "NOBODY IN REACH" && _me.UltReadyAt == 0, "with nobody near it costs nothing");
            for (var i = 0; i < 9; i++)
                await Foe(20, 50, Vector3.Up * i * 2);
            Ultimate();
            Check(_match.Enemies.Count == 1 && _cue == "ATE 8 · PRESS AGAIN TO SPIT", _cue);
            _match.Enemies[0].Hp = 1e5;
            _match.Ultimate(_me.Face, _match.Enemies[0].At - _me.Face);
            await Steps(1.5);
            Check(Near(1e5 - _match.Enemies[0].Hp, 360), $"spat out: {1e5 - _match.Enemies[0].Hp:0}");
        });
        Try(kind, "regenerate", async () =>
        {
            var friend = Friend(_way * 10);
            (_me.Hp, friend.Hp) = (10, 20);
            _match.Wound(0.5);
            Ultimate();
            await Steps(0.05);
            Check(_me.Hp == 100 && friend.Hp == 100, "everybody is healed");
        });
    }

    private void Neutrophil()
    {
        const string kind = "Neutrophil";
        async Task<Zone?> Trap(float far = 30)
        {
            _me.LastCast = -1;
            var foe = await Foe(far);
            Use(foe.At - _me.Face);
            await Until(() => _match.Zones.Exists(z => z.Kind == "NETosisTrap"), 2);
            return _match.Zones.FindLast(z => z.Kind == "NETosisTrap");
        }
        Try(kind, "class neutrophil", async () =>
        {
            Check(Near(await Fire(await Foe(30)), 14), "SMG does 14");
            var trap = await Trap();
            Check(trap != null && Near(_me.Hp, 82, 1.1), $"a trap costs 18: {_me.Hp:0}");
            var caught = _match.Enemies[^1];
            caught.RootUntil = 0;
            await Steps(0.1);
            Check(Near(caught.RootUntil - Now, C.TrapStunDuration, 0.1) && caught.Webbed, "and holds who is in it");
            for (var i = 0; i < 2; i++)
            {
                await Steps(0.4);
                Use(Vector3.Up);
                await Steps(1);
            }
            Check(_match.Zones.Count(z => z.Kind == "NETosisTrap") == 2 && !_match.Zones.Contains(trap!), "two at most, the oldest goes");
            while (_match.Enemies.Count > 0)
                _match.ReachOrgan(_match.Enemies[^1], 0);
            await Steps(0.4);
            _me.Hp = 18;
            Use();
            Check(_me.Hp == 18, "never with my last health");
            await Fire(await Foe(30, 1));
            Check(_me.Hp >= 40, "a kill heals 22");
        });
        Try(kind, "neutrophil_spray", async () =>
        {
            var trap = await Trap(25);
            var (foe, behind) = (_match.Enemies[^1], await Foe(44, off: Vector3.Up * 5));
            await Fire(foe);
            Check(Near(1e5 - behind.Hp, 10), $"goes through them, 10 each");
            Check(trap!.Acid, "turns the trap to acid");
            var before = foe.Hp;
            await Steps(1);
            Check(Near(before - foe.Hp, 25, 1), $"which eats {before - foe.Hp:0} a second");
        });
        Try(kind, "oxidative_burst", async () =>
        {
            var foe = await Foe(20, 1, faces: true);
            var other = await Foe(20, off: Vector3.Up * 9);
            await Fire(foe, true);
            Check(Near(1e5 - other.Hp, 28), $"a weak point kill blasts for {1e5 - other.Hp:0}");
        });
        Try(kind, "netosis_anchor", async () =>
        {
            var trap = await Trap();
            var foe = await Foe(30, off: Vector3.Up * 12);
            var before = foe.At.DistanceTo(trap!.At);
            await Steps(0.5);
            Check(Near(trap.Radius, 21) && Near(before - foe.At.DistanceTo(trap.At), 4, 0.5), "a trap 1.5 times as wide pulls to its middle at 8 a second");
        });
        Try(kind, "rapid_phagocytosis", async () =>
        {
            _me.Ammo = 5;
            await Fire(await Foe(30, 1));
            Check(_me.Ammo == 16, $"a kill with 4 left gives 12: {_me.Ammo}");
        });
        Try(kind, "trap_overcharge", async () =>
        {
            var trap = await Trap();
            var other = await Foe(30, off: Vector3.Up * 6);
            await Steps(0.1);
            Check(1e5 - other.Hp >= 26 && _flashed.Contains(_now), $"each catch shocks all of them: {1e5 - other.Hp:0}");
        });
        Try(kind, "myeloperoxidase", async () =>
        {
            var foe = await Foe(20, faces: true);
            for (var i = 0; i < 5; i++)
            {
                foe.Facing = Basis.LookingAt(foe.At - _me.Face).GetRotationQuaternion();
                await Steps(0.02);
                await Fire(foe);
            }
            Check(foe.BurnStacks == 5, $"hits stack burns: {foe.BurnStacks}");
            foe.Facing = Basis.LookingAt(_me.Face - foe.At).GetRotationQuaternion();
            await Steps(0.02);
            var before = foe.Hp;
            await Steps(1);
            Check(Near(before - foe.Hp, 20, 1), $"{before - foe.Hp:0} a second");
            Check(await Fire(foe, true) > 70 && foe.BurnStacks == 0, "and a weak point hit sets them off");
        });
        Try(kind, "bloodlust_momentum", async () =>
        {
            for (var i = 0; i < 3; i++)
                await Fire(await Foe(30, 1));
            var rounds = _me.Ammo;
            await Fire(await Foe(30));
            Check(_me.BloodlustUntil > Now && _me.Ammo == rounds, "3 quick kills: shots are free");
        });
        Try(kind, "sticky_webbing", async () =>
        {
            await Trap();
            var foe = _match.Enemies[^1];
            var other = await Foe(30, off: Vector3.Up * 15.2f);
            other.RootUntil = 0;
            foe.RootUntil = 1e9;
            await Steps(0.02);
            foe.Hp = 1;
            await Fire(foe);
            Check(other.RootUntil > Now + 1, "a webbed kill webs those around it");
        });
        Try(kind, "catalytic_reload", async () =>
        {
            var full = _me.FireCooldown(Now);
            _me.Hp = 10;
            Check(_me.FireCooldown(Now) < full * 0.65, $"fires {full / _me.FireCooldown(Now):0.00} times as fast near death");
            await Steps(0.01);
        });
        Try(kind, "adrenal_siphon", async () =>
        {
            _me.Hp = 50;
            await Fire(await Foe(20, faces: true), true);
            var sip = _me.Hp;
            await Until(() => Now >= _me.LastShot + 0.2, 1);
            _match.Fire(_me.Face, Vector3.Up);
            Check(sip >= 54 && Near(sip - _me.Hp, 1, 1.01), $"a weak point gives 4, a miss takes 1: {sip:0}, {_me.Hp:0}");
        });
        Try(kind, "second_wind", async () =>
        {
            for (var i = 0; i < 6; i++)
                await Fire(await Foe(30, 1));
            await Steps(0.05);
            Check(Near(_me.Boost, 1.24, 0.001) && _me.Kit.Drain > 2.1, $"6 kills: {_me.Boost} times as good, {_me.Kit.Drain:0.0} times the drain");
            await Steps(3.5);
            Check(_me.Boost < 1.24, "it fades without kills");
        });
        Try(kind, "swarm_signal", async () =>
        {
            var foe = await Foe(20, 1, faces: true);
            var other = await Foe(50);
            await Fire(foe, true);
            await Steps(1.5);
            Check(Near(1e5 - other.Hp, 40) && _match.Zones.Count == 0, $"a weak point kill sends a hunter: {1e5 - other.Hp:0}");
        });
        Try(kind, "recycle", async () =>
        {
            var trap = await Trap();
            Check(Near(_me.Hp, 77, 1.1), $"a trap costs 5 more: {_me.Hp:0}");
            var foe = _match.Enemies[^1];
            var before = foe.Hp;
            await Steps(1);
            Check(Near(before - foe.Hp, 15, 1), "hurts 15 a second");
            var hp = _me.Hp;
            Use(trap!.At - _me.Face);
            Check(_me.Hp >= Math.Min(100, hp + 18) - 0.01 && _match.Zones.Count == 0, "and gives 18 back");
        });
        Try(kind, "body_check", async () =>
        {
            _me.Ammo = 10;
            var foe = await Foe(8);
            _match.Tell(Moved.Slide);
            await Steps(0.05);
            Check(Near(1e5 - foe.Hp, 30) && _me.Ammo == 15, "sliding into one: 30, and 5 rounds");
        });
        Try(kind, "chemotaxis", async () =>
        {
            var foe = await Foe(40);
            foe.Hp = foe.MaxHp * 0.45;
            Check(Near(await Fire(foe), Hit(14 * 1.2)), "20% more on a weak one");
            _player.Body.Launch(new Vector3(_way.X, 0, _way.Z) * 30 + Vector3.Up * 20);
            await Steps(0.2);
            Check(_player.Chasing && Near(_player.Body.SpeedMult / _me.Bonus.Move, 1.2, 0.01), "and faster towards it");
        });
        Try(kind, "trap_jump", async () =>
        {
            Use(Vector3.Down);
            await Steps(0.6);
            Check(_player.Body.Speed.Y > 20 || _me.At.Y > _arena.SpawnPos.Y + 12, $"my trap throws me up: {_player.Body.Speed.Y:0}");
            Check(Near(_me.Boost, 1.25, 0.001), "and makes me 25% better");
        });
        Try(kind, "blood_price", async () =>
        {
            _me.Ammo = 0;
            var foe = await Foe(30);
            Check(Near(await Fire(foe), 14) && Near(_me.Hp, 99, 0.3), $"an empty gun fires for 1 health: {_me.Hp:0.0}");
        });
        Try(kind, "live_wire", async () =>
        {
            var trap = await Trap(25);
            _match.ReachOrgan(_match.Enemies[^1], 0);
            var foe = await Foe(25, off: Vector3.Up * 12);
            _match.Fire(_me.Face, trap!.At - _me.Face);
            Check(Near(1e5 - foe.Hp, 55) && _match.Zones.Count == 0, $"shooting the core bursts it for {1e5 - foe.Hp:0}");
        });
        Try(kind, "great_net", async () =>
        {
            _me.Hp = 40;
            Ultimate();
            Check(_cue == "NOT ENOUGH HEALTH" && _me.Hp == 40, "too weak: nothing happens");
            _me.Hp = 100;
            var foe = await Foe(40);
            foe.RootUntil = 0;
            Ultimate();
            await Steps(0.1);
            Check(Near(_me.Hp, 50, 1.1) && foe.RootUntil > Now && foe.Webbed, "for half my health it holds everybody over it");
        });
        Try(kind, "swarm_call", async () =>
        {
            var foe = await Foe(30);
            Ultimate();
            Check(_match.Zones.Count(z => z.Kind == "HunterCell") == 5, "5 hunters");
            await Steps(3);
            Check(1e5 - foe.Hp >= 400, $"who keep biting: {1e5 - foe.Hp:0} in 3 s");
        });
        Try(kind, "overdrive", async () =>
        {
            Ultimate();
            _match.Hurt(_me, 500, Vector3.Zero);
            Check(_me.Hp >= 1, "nothing kills me");
            var (rounds, ends) = (_me.Ammo, _me.UltUntil);
            await Fire(await Foe(30, 1));
            Check(_me.Ammo == rounds && Near(_me.UltUntil - ends, 0.8, 0.01), "shots are free and a kill adds 0.8 s");
        });
    }

    private void BCell()
    {
        const string kind = "BCell";
        async Task Mark(params Enemy[] foes)
        {
            foreach (var foe in foes)
                Use(foe.At - _me.Face);
            await Steps(0.02);
        }
        Try(kind, "class bcell", async () =>
        {
            var foe = await Foe(40);
            Check(Near(await Fire(foe), 72), "the sniper does 72");
            var next = await Foe(40, off: Vector3.Up * 15);
            foe.Hp = 1;
            await Fire(foe);
            Check(Near(1e5 - next.Hp, 54), $"a kill sends a chain bullet for {1e5 - next.Hp:0}");
            Use(Vector3.Down);
            Check(_cue == "NO TARGET" || _me.Marks.Length == 1, "a tap needs a target");
            _me.Marks = [];
            Use(held: true);
            Check(_cue == "NOTHING MARKED", _cue);
            await Mark(next);
            Check(_me.Marks.SequenceEqual(["Staphylococcus"]), "a tap marks the species");
            await Mark(next);
            Check(_me.Marks.Length == 0, "once more takes it off");
            await Mark(next);
            next.Hp = next.MaxHp;
            Use(held: true);
            await Steps(0.6);
            Check(Near(next.Hp, next.MaxHp * 0.75, 1) && _cue == "STRUCK 1" && _me.Marks.Length == 0 && _me.AbilityReadyAt > Now + 14, $"holding strikes for a quarter: {_cue}");
            string[] four = ["Staphylococcus", "Streptococcus", "Salmonella", "EColi"];
            _match.ReachOrgan(next, 0);
            foreach (var id in four)
            {
                foe = await Foe(40, id: id);
                await Mark(foe);
                _match.ReachOrgan(foe, 0);
            }
            Check(_me.Marks.SequenceEqual(four[1..]), "3 marks, the oldest goes");
            await Mark(await Foe(40, id: "CandidaBud"));
            Check(_me.Marks[^1] == "Candida", "a bud counts as Candida");
            _match.Hurt(_me, 1000, Vector3.Zero);
            Check(_me.Marks.Length == 3, "they survive my death");
            await Until(() => _me.Hp > 0, 5);
        });
        Try(kind, "bcell_repeater", async () =>
        {
            Check(Near(await Fire(await Foe(40)), 30) && _me.Ammo == 15 && _me.Mode.AdsFov == 48, "30 damage, 16 rounds");
        });
        Try(kind, "affinity_maturation", async () =>
        {
            var foe = await Foe(30, faces: true);
            var first = await Fire(foe, true);
            var last = 0.0;
            for (var i = 0; i < 4; i++)
                last = await Fire(foe, true);
            Check(Near(last / first, 1.54, 0.01), $"weak points in a row: {first:0}, then up to {last:0}");
        });
        Try(kind, "memory_recall", async () =>
        {
            for (var i = 0; i < 3; i++)
                await Fire(await Foe(30, 1, faces: true), true);
            Check(_me.Ammo == 6, "the third weak point kill fills the magazine");
        });
        Try(kind, "untouched_focus", async () =>
        {
            _me.HurtAt = Now;
            var foe = await Foe(40);
            var usual = await Fire(foe);
            _me.HurtAt = Now - 6;
            Check(Near(await Fire(foe), Hit(usual * 1.4)), "40% more when nothing hit me for 6 s");
        });
        Try(kind, "evasive_reload", async () =>
        {
            await Fire(await Foe(40));
            _match.Reload();
            _match.Tell(Moved.Dash);
            await Steps(0.03);
            Check(_me.Ammo == 6 && _me.ReloadUntil == 0, "a dash ends a reload");
        });
        Try(kind, "chain_resonance", async () =>
        {
            var foe = await Foe(30, 1, faces: true);
            var (a, b) = (await Foe(30, off: Vector3.Up * 12), await Foe(30, off: Vector3.Up * 20));
            await Fire(foe, true);
            Check(Near(1e5 - a.Hp, Math.Floor(144 * 0.95), 1) && a.Hp == b.Hp, $"2 more at 95%, on the weak point: {1e5 - a.Hp:0}");
        });
        Try(kind, "clonal_echo", async () =>
        {
            var foe = await Foe(40);
            await Mark(foe);
            Use(held: true);
            await Steps(0.6);
            Check(foe.SlowUntil > Now + 2 && foe.SlowFactor == 0.5, "the strike slows to half");
        });
        Try(kind, "germinal_poise", async () =>
        {
            _me.AbilityReadyAt = Now + 10;
            var before = _me.AbilityReadyAt;
            await Fire(await Foe(30, 1, faces: true), true);
            Check(Near(before - _me.AbilityReadyAt, 2.5, 0.01), "a weak point kill at full health takes 2.5 s off");
        });
        Try(kind, "crosslink_shot", async () =>
        {
            var foe = await Foe(40);
            await Mark(foe);
            Use(held: true);
            await Steps(0.6);
            Check(Near(await Fire(foe), 114) && Near(await Fire(foe), 72), "42 more on the next shot");
        });
        Try(kind, "pure_line", async () =>
        {
            var foe = await Foe(125, 1);
            var far = await Foe(125, off: Vector3.Up * 9 - _way * 55); // in the open lane, further than the usual 38
            await Fire(foe);
            Check(far.Hp < 1e5, "from afar the chain reaches twice as far");
        });
        Try(kind, "endless_chain", async () =>
        {
            var foes = new List<Enemy>();
            for (var i = 0; i < 5; i++)
                foes.Add(await Foe(40, i < 4 ? 1 : 1e5, Vector3.Up * 14 * i));
            await Fire(foes[0]);
            Check(foes[..4].All(f => f.Hp <= 0) && foes[4].Hp < 1e5, "jumps on while it kills");
        });
        Try(kind, "isotype_switch", async () =>
        {
            foreach (var id in new[] { "Staphylococcus", "Streptococcus", "Salmonella", "EColi" })
            {
                var foe = await Foe(40, id: id);
                await Mark(foe);
                _match.ReachOrgan(foe, 0);
            }
            Check(_me.Marks.Length == 4, "4 marks");
        });
        Try(kind, "bank_shot", async () =>
        {
            var foe = await Foe(40, off: Vector3.Up * 5);
            // Onto the floor, half way there.
            var flat = new Vector3(foe.At.X - _me.Face.X, 0, foe.At.Z - _me.Face.Z);
            var best = 0.0;
            for (var i = 4; i < 20 && best == 0; i++)
            {
                await Until(() => _me.ReloadUntil == 0 && Now >= _me.LastShot + 1, 5);
                var before = foe.Hp;
                _match.Fire(_me.Face, flat * i / 20 + Vector3.Down * 8);
                best = before - foe.Hp;
            }
            Check(Near(best, Hit(72 * 1.6)) || Near(best, 230, 1), $"off the floor and into it: {best:0}");
        });
        Try(kind, "held_breath", async () =>
        {
            var (foe, behind) = (await Foe(30), await Foe(50));
            _match.Tell(Moved.Aim);
            await Steps(1.25);
            await Fire(foe);
            Check(foe.Hp < 1e5 && behind.Hp < 1e5, "after 1.2 s of aim it goes through everything");
        });
        Try(kind, "quickscope", async () =>
        {
            var foe = await Foe(40);
            _match.Tell(Moved.Aim);
            Check(Near(await Fire(foe), Hit(72 * 1.45)) && Near(await Fire(foe), 72), "45% more right after aiming");
        });
        Try(kind, "antibody_spikes", async () =>
        {
            for (var i = 0; i < 5; i++)
            {
                await Until(() => _me.ReloadUntil == 0 && Now >= _me.LastShot + 1, 4);
                _match.Fire(_me.Face, new Vector3(_way.X, -0.3f, _way.Z));
            }
            Check(_match.Zones.Count(z => z.Kind == "AntibodySpike") == 4, "4 spikes at most");
            var foe = _match.Spawn("Staphylococcus", _match.Zones[0].At + Vector3.Up * 8);
            (foe.RootUntil, foe.Hp) = (1e9, 1e5);
            await Steps(0.05);
            Check(Near(1e5 - foe.Hp, 50, 1) || Near((1e5 - foe.Hp) % 50, 0, 1) && foe.Hp < 1e5, $"stab who comes near: {1e5 - foe.Hp:0}");
        });
        Try(kind, "most_wanted", async () =>
        {
            var foe = await Foe(40, 1);
            await Steps(0.05);
            Check(_me.Wanted == "Staphylococcus" && _cue.StartsWith("MOST WANTED: "), _cue);
            var before = _me.AbilityReadyAt = Now + 10;
            await Fire(foe);
            Check(Near(before - _me.AbilityReadyAt, 1, 0.01), "each takes 1 s off");
        });
        Try(kind, "airborne", async () =>
        {
            _player.Place(_me.At + Vector3.Up * 60, 0);
            Input.ActionPress("aim");
            await Steps(0.6);
            Check(_player.Body.Speed.Y >= -7.1, $"aiming in the air falls at {-_player.Body.Speed.Y:0.0}");
            _player.Body.Dash(new Movement.Wish(Vector3.Zero, Vector3.Forward, false, false));
            var before = _player.Body.Dashes;
            await Fire(await Foe(40, 1));
            Input.ActionRelease("aim");
            Check(_player.Body.Dashes > before + 0.9, "and a kill gives a dash back");
        });
        Try(kind, "antibody_storm", async () =>
        {
            var (foe, other) = (await Foe(40), await Foe(40, off: Vector3.Up * 12));
            Ultimate();
            var took = await Fire(foe);
            Check(Near(took, 72 * 1.6) && Near(1e5 - other.Hp, 43.2), $"60% for everybody in view: {took:0.0} and {1e5 - other.Hp:0.0}");
        });
        Try(kind, "plasma_turret", async () =>
        {
            var (foe, other) = (await Foe(30, off: Vector3.Up * 6), await Foe(30, off: Vector3.Up * 16));
            Ultimate();
            await Steps(2.05);
            Check(1e5 - foe.Hp >= 72 && other.Hp < 1e5 && foe.SlowUntil > Now, $"shoots by itself and bounces: {1e5 - foe.Hp:0} and {1e5 - other.Hp:0}");
        });
        Try(kind, "perfect_match", async () =>
        {
            var foe = await Foe(60);
            Ultimate();
            await Steps(0.1);
            Check(foe.SlowUntil > Now && foe.SlowFactor <= 0.2, "everybody at a fifth of their speed");
        });
    }

    private void Nkt()
    {
        const string kind = "NKT";
        // Hooks it, waits until it is here, and shoots it dead.
        async Task<Enemy> Hooked(double hp = 1, float far = 40, float wait = 0.6f)
        {
            _me.AbilityReadyAt = 0;
            _me.LastCast = -1;
            var foe = await Foe(far, 1e5);
            Use(foe.At - _me.Face);
            await Steps(wait);
            foe.Hp = hp;
            return foe;
        }
        Try(kind, "nkt_double", async () =>
        {
            Check(_me.Ammo == 2 && _me.Mode.Pellets == 14 && _me.Mode.Kick == 62, "2 shells of 14 pellets, kick 62");
            Check(await Fire(await Foe(8)) > 150, "that hurt");
        });
        Try(kind, "blood_tether", async () =>
        {
            _me.Hp = 40;
            await Fire(await Hooked());
            Check(_me.Hp is > 50 and <= 72, $"a hooked kill heals: {_me.Hp:0} from 40");
        });
        Try(kind, "serrated_barb", async () =>
        {
            var foe = await Hooked(1e5, 60, 0.05f);
            await Until(() => foe.Hp < 1e5, 3);
            Check(Near(1e5 - foe.Hp, 27, 3), $"half a point for each stud pulled: {1e5 - foe.Hp:0} from 60 away");
        });
        Try(kind, "double_lash", async () =>
        {
            var other = await Foe(40, off: Vector3.Up * 12);
            await Hooked(1e5, wait: 0.05f);
            Check(other.OnHook, "hooks its neighbour too");
        });
        Try(kind, "point_blank_fury", async () =>
        {
            var foe = await Foe(5);
            var other = await Foe(5, off: _way * 20 + Vector3.Up * 14);
            await Fire(foe);
            Check(other.Hp < 1e5, $"all pellets in: the next one gets {1e5 - other.Hp:0}");
        });
        Try(kind, "hook_reload", async () =>
        {
            _me.Ammo = 2;
            await Fire(await Hooked());
            Check(_me.Ammo == 3, $"a hooked kill loads 2 shells: {_me.Ammo}");
        });
        Try(kind, "killer_slam", async () =>
        {
            var wall = _match.Cast(_me.Face, _way * 230, false)!.Value.At;
            var foe = _match.Spawn("Staphylococcus", wall - _way * 12 + Vector3.Up * 10);
            (foe.RootUntil, foe.Hp) = (1e9, 1e5);
            await Steps(0.02);
            Use();
            await Until(() => foe.Hp < 1e5, 3);
            Check(Near(1e5 - foe.Hp, 38, 1), $"arriving blasts for {1e5 - foe.Hp:0}");
        });
        Try(kind, "perforin_shrapnel", async () =>
        {
            var other = await Foe(15, off: Vector3.Up * 20);
            await Fire(await Foe(15, 1));
            Check(Near(1e5 - other.Hp, 40) && Near(_me.Hp, 96, 1.1), "a close kill blasts for 40 and costs 4");
        });
        Try(kind, "savage_momentum", async () =>
        {
            _me.Hp = 50;
            _match.Tell(Moved.Slide);
            await Fire(await Foe(15, 1));
            Check(_me.Hp is >= 62 and < 64 && Near(_me.SavageUntil - Now, 2.5, 0.05), "12 health and faster fire");
        });
        Try(kind, "razor_reel", async () =>
        {
            var foe = await Foe(60, off: Vector3.Up * 9);
            Use(_way);
            if (foe.OnHook)
                Check(false, "it was hooked");
            await Until(() => foe.Hp < 1e5, 2);
            Check(Near(1e5 - foe.Hp, 75) && foe.SlowUntil > Now, $"my flight cuts for {1e5 - foe.Hp:0}");
        });
        Try(kind, "chain_hook", async () =>
        {
            var other = await Foe(40, off: Vector3.Up * 15);
            await Fire(await Hooked());
            Check(other.OnHook, "the next one is hooked by itself");
        });
        Try(kind, "meat_grinder", async () =>
        {
            for (var i = 0; i < 2; i++)
                await Fire(await Foe(12, 1));
            await Steps(0.05);
            Check(_me.ExtraPellets == 4 && _me.Kit.Pellets(7, 0.1).Count == 11, "2 pellets for each quick kill");
        });
        Try(kind, "flesh_shield", async () =>
        {
            await Fire(await Hooked());
            _match.Hurt(_me, 30, Vector3.Zero);
            Check(_me.Hp == 100, "its skin takes the next hit");
            _match.Hurt(_me, 30, Vector3.Zero);
            Check(_me.Hp == 70, "but not the one after");
        });
        Try(kind, "wall_hunter", async () =>
        {
            _me.Ammo = 1;
            _player.Place(_me.At + Vector3.Up * 60, 0);
            await Steps(0.75);
            Check(_me.Ammo is 2 or 3, $"loads in the air: {_me.Ammo}");
        });
        Try(kind, "tight_choke", async () =>
        {
            var usual = _me.Kit.Pellets(7, 0.1).Spread;
            await Hooked(1e5);
            Check(Near(_me.Kit.Pellets(7, 0.1).Spread / usual, 0.35, 0.01) && _me.ChokeUntil > Now, "after a hook the spread is 35%");
        });
        Try(kind, "swing", async () =>
        {
            Input.ActionPress("ability");
            await Steps(0.1);
            var up = Enumerable.Range(0, 40).Select(i => (_way + Vector3.Up * (0.3f + i * 0.05f)).Normalized()).First(w => _match.Cast(_me.Face, w * 200, false) is { } hit && hit.At.DistanceTo(_me.Face) > 40);
            Use(up);
            await Steps(0.4);
            Check(_player.Body.Swinging, "holding the hook hangs me from it");
            var fast = 0f;
            await Until(() => (fast = Math.Max(fast, _player.Body.Speed.Length())) > 60, 2);
            Input.ActionRelease("ability");
            await Steps(0.1);
            Check(!_player.Body.Reeling && fast is > 25 and < 131, $"and swings me at {fast:0}");
        });
        Try(kind, "throw", async () =>
        {
            var other = await Foe(70);
            await Fire(await Hooked());
            await Steps(1.3);
            Check(Near(1e5 - other.Hp, 45), $"the body flies at the next one: {1e5 - other.Hp:0}");
        });
        Try(kind, "twin_hooks", async () =>
        {
            await Hooked(1e5, wait: 0.3f);
            Check(_me.AbilityReadyAt <= Now, "a second charge is ready");
            Use(Vector3.Up);
            Check(_me.AbilityReadyAt > Now, "but not a third");
        });
        Try(kind, "death_grip", async () =>
        {
            var foes = new List<Enemy>();
            for (var i = 0; i < 9; i++)
                foes.Add(await Foe(40, off: Vector3.Up * i * 2));
            Ultimate();
            await Steps(0.8);
            Check(foes.All(f => f.OnHook || f.At.DistanceTo(_me.At) < 30), $"all of them before me, {foes.Max(f => f.At.DistanceTo(_me.At)):0} away at most");
            _match.Hurt(_me, 50, Vector3.Zero);
            Check(_me.Hp == 100, "and nothing hurts me");
        });
        Try(kind, "rip_cord", async () =>
        {
            Ultimate();
            await Hooked(1e5, wait: 0.05f);
            Check(_me.AbilityReadyAt <= Now && Near(_me.UltUntil - Now, 8, 0.3), "no wait between hooks for 8 s");
        });
        Try(kind, "execution", async () =>
        {
            var foes = new List<Enemy>();
            for (var i = 0; i < 4; i++)
                foes.Add(await Foe(40, i == 0 ? 100 : 1e5, Vector3.Up * i * 12));
            Ultimate();
            _match.Hurt(_me, 50, Vector3.Zero);
            await Steps(4);
            Check(foes[0].Hp <= 0 && foes[1..].All(f => Near(1e5 - f.Hp, 160)) && _me.Hp == 100, $"leaps from one to the next, 160 each: {string.Join(' ', foes[1..].Select(f => $"{1e5 - f.Hp:0}"))}");
            Check(_me.UltUntil <= Now, "and ends after the last");
        });
    }

    // Choosing cards, and what only happens in a wave.
    private async Task Wave()
    {
        _match.Waves = 7;
        _match.Rebuild("Neutrophil", [], []);
        _match.Begin();
        string[] offered = [];
        _match.Offered += cards => offered = cards;
        await Until(() => _match.Board.Phase == Phase.Wave, 10);
        var hp = _me.Hp;
        await Steps(2);
        Check(Near(hp - _me.Hp, 6, 1.6), $"the Neutrophil loses 4 a second, less the 1 everybody heals: {hp - _me.Hp:0.0} in 2 s");
        async Task Finish()
        {
            for (var i = 0; i < 4000 && _match.Board.Phase != Phase.Adaptation && !_match.Over; i++) // only a wave with an objective brings cards
            {
                foreach (var foe in _match.Enemies.ToList())
                    _match.Harm(foe, 1e6, _me);
                await Steps(0.05);
            }
        }
        _me.Hp = 1e6;
        await Finish();
        await Steps(0.05);
        Check(_me.Kills > 0, $"{_me.Kills} kills count");
        Check(_match.Board.Phase == Phase.Adaptation && offered.Length == 3, $"after wave {_match.Board.Wave} 3 cards: {string.Join(", ", offered)}");
        Input.ActionPress("fire");
        Input.ActionPress("slide");
        Input.ActionPress("forward");
        await Steps(1);
        foreach (var key in new[] { "fire", "slide", "forward" })
            Input.ActionRelease(key);
        Check(!_player.Body.Sliding && _player.Body.Calm, "only walking while cards are chosen");
        var first = offered;
        _match.Reroll();
        Check(offered.Length == 3 && !offered.Intersect(first).Any() && _me.RerollsUsed == 1, "a reroll deals others");
        _match.Reroll();
        first = offered;
        _match.Reroll();
        Check(_me.RerollsUsed == 2 && offered == first, "two of them at level 10");
        _match.Pick("made_up");
        Check(_me.Owned.Count == 0, "only a card I was offered");
        _match.Pick(offered[1]);
        Check(_me.Owned.SetEquals([offered[1]]) && _match.Board.Phase != Phase.Wave, "I have it");
        await Steps(0.05);
        Check(_match.Board.Phase == Phase.Waiting && _match.Board.Timer >= 9, "10 s to try it");
        await Finish();
        var waited = await Until(() => _match.Board.Phase != Phase.Adaptation, 30);
        Check(_me.Owned.Count == 2 && Near(waited, 25, 1), $"without a choice the first one after {waited:0} s");
    }
}
