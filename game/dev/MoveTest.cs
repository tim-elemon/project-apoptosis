using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;

namespace Apoptosis;

/// <summary>
/// Plays the keys of the Roblox recordings (docs/reference/moves) in the still heart and says how far Godot ends up from
/// Roblox; then drops bots all over the moving heart and fails if one gets stuck. Run by tools/check.sh.
/// Recording: time, place, velocity, camera yaw, step, keys.
/// </summary>
public partial class MoveTest : Node3D
{
    // How long Godot must stay within a stud of Roblox. After that they are in different places: Roblox's
    // character code cut a jump short (pillar, dashslide, airdash), a landing missed its limit by a hair (walls, hop), or
    // Roblox turned one step earlier than the replay (turn).
    private static readonly (string Name, double Seconds)[] Recordings =
    [
        ("run", 2.3), ("turn", 1.5), ("hop", 1.9), ("dashslide", 2.7), ("airdash", 1.8), ("walls", 2.7), ("pillar", 3.3), ("ride", 5.4), ("ridewall", 5),
    ];

    private readonly Arena _arena = Arena.Create("heart");

    public override async void _Ready()
    {
        _arena.Still = true;
        AddChild(_arena);
        for (var i = 0; i < 3; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        var good = true;
        var one = Shoot.Arg("move", "");
        foreach (var (name, seconds) in Recordings)
            if (one is "" || one == name)
                good &= Replay(name, seconds, one != "");
        if (one == "")
            good &= LittleGarbage();
        if (one == "")
            good &= DropBots(int.Parse(Shoot.Arg("bots", "80")), 15);
        GD.Print(good ? "movement passed" : "movement FAILED");
        GetTree().Quit(good ? 0 : 1);
    }

    private bool Replay(string name, double seconds, bool talk)
    {
        var rows = System.IO.File.ReadAllLines(ProjectSettings.GlobalizePath($"res://docs/reference/moves/{name}.txt"))
            .Select(l => l.Split(' ')).ToArray();
        double N(int row, int column) => double.Parse(rows[row][column], CultureInfo.InvariantCulture);
        Vector3 V(int row, int column) => new((float)N(row, column), (float)N(row, column + 1), (float)N(row, column + 2));

        var start = N(0, 0);
        _arena.Still = !name.StartsWith("ride"); // those were made on the moving arena with floor layout 4, and carry its clock
        _arena.MoveTo(start - 100, 1);
        _arena.SetLayout(_arena.Still ? 1 : 4);
        _arena.MoveTo(start, 1);

        // The user's class level makes them this much faster than a beginner.
        var body = new Movement { SpeedMult = 1.05 };
        AddChild(body);
        body.Place(V(0, 1), -(float)N(0, 5));
        var before = "";
        double worst = 0, sum = 0, together = N(rows.Length - 1, 0) - start;
        for (var i = 1; i < rows.Length; i++)
        {
            // Roblox reads jump, slide and dash at once, but the direction one step late.
            var keys = rows[i].Length > 9 ? rows[i][9] : "";
            var held = rows[i - 1].Length > 9 ? rows[i - 1][9] : "";
            if (!_arena.Still)
                _arena.MoveTo(N(i, 0), N(i, 0) - N(i - 1, 0));
            var look = Basis.FromEuler(new Vector3(0, (float)N(i, 7), 0));
            var wish = new Vector3((held.Contains('D') ? 1 : 0) - (held.Contains('A') ? 1 : 0), 0, (held.Contains('S') ? 1 : 0) - (held.Contains('W') ? 1 : 0));
            var want = new Movement.Wish(look * wish.Normalized(), look * Vector3.Forward, keys.Contains('J'), keys.Contains('C'));
            if (keys.Contains('X') && !before.Contains('X'))
                body.Dash(want);
            before = keys;
            body.Step(N(i, 8), want);
            var off = body.GlobalPosition.DistanceTo(V(i, 1));
            worst = Math.Max(worst, off);
            if (off > 1 && N(i, 0) - start < together)
                together = N(i, 0) - start;
            sum += off;
            if (talk && i % 4 == 0)
                GD.Print($"{N(i, 0) - start:0.00} {keys,-3} roblox {V(i, 1):0.0} {V(i, 4):0}  godot {body.GlobalPosition:0.0} {body.Speed:0}  off {off:0.00}{(body.Grounded ? " ground" : "")}");
        }
        GD.Print($"{name,-10} off by {sum / rows.Length:0.00} studs on average, {worst:0.00} at most, over {N(rows.Length - 1, 0) - start:0.0} s; within 1 stud for {together:0.00} s");
        body.Free();
        return together >= seconds;
    }

    // Garbage is collected in one go, and the whole game stands still for it: 5 MB a second once froze it every ten seconds.
    private bool LittleGarbage()
    {
        const int steps = 600;
        var body = new Movement();
        AddChild(body);
        body.Place(_arena.SpawnPos + Vector3.Up * 4);
        double PerStep(Action step)
        {
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < steps; i++)
                step();
            return (GC.GetAllocatedBytesForCurrentThread() - before) / 1024.0 / steps;
        }
        _arena.Still = false;
        var arena = PerStep(() => _arena.MoveTo(_arena.Now + 1 / 120.0, 1 / 120.0));
        var player = PerStep(() => body.Step(1 / 120.0, new Movement.Wish(Vector3.Forward, Vector3.Forward, false, false)));
        body.Free();
        GD.Print($"garbage per step: arena {arena:0.0} KB, player {player:0.0} KB");
        return arena < 1 && player < 16;
    }

    // Bots fall all over the moving heart and run, jump, dash and slide wherever they like. One that cannot get three
    // studs away in five seconds of trying is stuck; one below the floor or behind the wall has fallen out.
    private bool DropBots(int count, double seconds)
    {
        const double dt = 1 / 60.0;
        const int window = 300;
        _arena.Still = false;
        var luck = new Random(int.Parse(Shoot.Arg("seed", "1")));
        var space = GetWorld3D().DirectSpaceState;
        var room = new PhysicsShapeQueryParameters3D { Shape = new SphereShape3D { Radius = 2.5f }, CollisionMask = 1 };
        var bots = new List<(Movement Body, Vector3 Start)>();
        while (bots.Count < count)
        {
            var (turn, far) = (luck.NextSingle() * Mathf.Tau, 215 * Mathf.Sqrt(luck.NextSingle()));
            var at = new Vector3(far * Mathf.Cos(turn), 20 + luck.NextSingle() * 70, far * Mathf.Sin(turn));
            room.Transform = new Transform3D(Basis.Identity, at);
            if (space.IntersectShape(room, 1).Count > 0)
                continue;
            var body = new Movement();
            AddChild(body);
            body.Place(at);
            bots.Add((body, at));
        }
        var wish = new Movement.Wish[count];
        var from = bots.Select(b => b.Start).ToArray();
        var reach = new float[count];
        var bad = new Dictionary<int, string>();
        for (var step = 1; step <= seconds / dt; step++)
        {
            _arena.MoveTo(_arena.Now + dt, dt);
            for (var i = 0; i < count; i++)
            {
                if (bad.ContainsKey(i))
                    continue;
                var body = bots[i].Body;
                if (step % 40 == i % 40)
                {
                    var way = Vector3.Forward.Rotated(Vector3.Up, luck.NextSingle() * Mathf.Tau);
                    wish[i] = new Movement.Wish(way, way, false, luck.Next(4) == 0);
                }
                if (step % 12 == i % 12)
                    wish[i] = wish[i] with { Jump = !wish[i].Jump };
                if (luck.Next(60) == 0)
                    body.Dash(wish[i]);
                body.Step(dt, wish[i]);
                var at = body.GlobalPosition;
                reach[i] = Math.Max(reach[i], at.DistanceTo(from[i]));
                if (at.Y < -35 || new Vector2(at.X, at.Z).Length() > 300)
                    bad[i] = $"fell out at {at:0}, dropped at {bots[i].Start:0}";
                else if (step % window == 0 && reach[i] < 3)
                    bad[i] = $"stuck at {at:0.0}, dropped at {bots[i].Start:0}";
                if (step % window == 0)
                    (from[i], reach[i]) = (at, 0);
            }
        }
        foreach (var problem in bad.Values)
            GD.Print("bot ", problem);
        GD.Print($"{count} bots, {seconds} s each: {bad.Count} in trouble");
        return bad.Count == 0;
    }
}
