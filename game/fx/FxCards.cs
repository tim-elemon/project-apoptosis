using System;
using System.Collections.Generic;
using Apoptosis.Rules;
using Godot;

namespace Apoptosis;

// What abilities, cards and ultimates look like.
public partial class Fx
{
    private static readonly Color AntibodyBlue = Color.Color8(110, 190, 255);

    private readonly List<(float Age, float Life, Action<float> Each)> _running = [];

    /// <summary>Calls it every frame with the seconds gone by, for that long and once more at the end.</summary>
    public static void Run(float life, Action<float> each) => _here?._running.Add((0, life, each));

    /// <summary>For this frame only: one of the small models, painted.</summary>
    public static void Piece(string kind, Basis turn, Vector3 at, Color color, float size) =>
        _here?._flesh[kind].Add(turn.Scaled(Vector3.One * size), at, color.SrgbToLinear() * GibLight);

    /// <summary>One drop that drifts by itself.</summary>
    public static void Drop(Vector3 at, Vector3 speed, Color color, float size, float life, float fall)
    {
        if (_here is { } fx && fx._splats.Count < MostSplats)
            fx._splats.Add(new Splat { At = at, Speed = speed, Color = color.SrgbToLinear(), Size = size, Turn = Rand(0, Mathf.Tau), Spin = Rand(-2.8f, 2.8f), Life = life, Fall = fall });
    }

    /// <summary>A thin glowing bubble that shows how far something reaches.</summary>
    public static void Bubble(Vector3 at, float radius, Color color, float life)
    {
        if (_here is not { } fx)
            return;
        var ball = Skin(color);
        ball.Position = at;
        ball.Scale = Vector3.One * radius * 0.5f;
        fx.AddChild(ball);
        var grow = ball.CreateTween().SetParallel();
        grow.TweenProperty(ball, "scale", Vector3.One * radius * 2, life).SetTrans(Tween.TransitionType.Quint).SetEase(Tween.EaseType.Out);
        grow.TweenMethod(Callable.From((float clear) => ball.SetInstanceShaderParameter("color", Numbers(color with { A = 1 - clear }))), 0f, 1f, life)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        grow.Chain().TweenCallback(Callable.From(ball.QueueFree));
    }

    public static void Chain(Vector3 from, Vector3 to, Color color) => Whip(from, to, color, 0.9f, 0.38f);

    /// <summary>A jet of droplets that gets that far.</summary>
    public static void Spray(Vector3 from, Vector3 way, float reach, float cone, Color color)
    {
        var turn = Facing(way);
        for (var i = 0; i < Math.Ceiling(7 * Tuning.Visuals.Gore); i++)
            Drop(from, turn * Basis.FromEuler(new Vector3(Rand(-cone, cone), Rand(-cone, cone), 0)) * Vector3.Forward * reach * Rand(3, 3.6f), color, 1.5f, Rand(0.22f, 0.32f), 30);
    }

    /// <summary>An antibody of the Clonal Strike gets there.</summary>
    public static void Strike(Vector3 at)
    {
        Sfx.Play("strike_hit", 0.7);
        OpenRing(at, Colors.White, 5, 0.16f);
        Blast(at, 7.5f, AntibodyBlue);
        Gibs("antibody", at, AntibodyBlue, 5, 0.4f, 30);
    }

    /// <summary>Antibodies fan out from there like the ribs of a hand, swing wide and stab one enemy each.</summary>
    public static void Volley(Vector3 from, Basis look, IReadOnlyList<Enemy> targets, float gap)
    {
        OpenRing(from, AntibodyBlue, 7, 0.3f);
        Flash(from, AntibodyBlue, 26, 0.3f);
        for (var i = 0; i < targets.Count; i++)
        {
            var (target, turn, flight) = (targets[i], (i + 0.5f) / targets.Count * Mathf.Tau, (float)Tuning.Perks.StrikeFly + i * gap);
            var bend = from - look.Z * 12 + look * new Vector3(Mathf.Cos(turn), Mathf.Sin(turn), 0) * 14;
            var (goal, last) = (target.Middle, from);
            Run(flight + 0.12f, age =>
            {
                if (IsInstanceValid(target))
                    goal = target.Middle;
                var along = Mathf.Pow(Math.Min(1, age / flight), 1.6f);
                var (a, b) = (from.Lerp(bend, along), bend.Lerp(goal, along));
                var at = a.Lerp(b, along);
                if (a.DistanceTo(b) > 0.1f)
                    Piece("antibody", Facing(b - a) * new Basis(Vector3.Back, turn + age * 14), at, AntibodyBlue, 1.7f);
                if (at.DistanceTo(last) > 0.05f)
                    Tracer(last, at, AntibodyBlue, 0.3f, 0.28f);
                last = at;
            });
        }
    }

    /// <summary>What is left of an enemy goes down in one gulp.</summary>
    public static void Engulf(Vector3 from, Func<Vector3> mouth, Color color)
    {
        OpenRing(from, Gold, 5, 0.25f);
        for (var i = 1; i <= 5; i++)
        {
            var (start, late, turn) = (from + new Vector3(Rand(-2, 2), Rand(-2, 2), Rand(-2, 2)), i * 0.02f, Basis.FromEuler(AnyWay() * 3));
            Run(0.22f + late, age =>
            {
                var along = Math.Clamp((age - late) / 0.22f, 0, 1);
                if (along < 1)
                    Piece("chunk", turn, start.Lerp(mouth(), along * along), color, 1.6f * (1 - along * 0.6f));
            });
        }
    }

    /// <summary>Rallying Ligands: a wave of signal molecules, with a strand to everybody it reaches.</summary>
    public static void Rally(Vector3 at, float radius, IEnumerable<Vector3> reached)
    {
        Bubble(at, radius, Gold, 0.7f);
        OpenRing(at + Vector3.Down * 2, Gold, radius * 0.7f, 0.55f);
        Splats(at, Gold, 18, 0.9f, 60);
        foreach (var ally in reached)
            Whip(at + Vector3.Down * 1.5f, ally + Vector3.Down, Gold, 0.8f, 0.6f);
    }

    /// <summary>Sticky Webbing: strands shoot out of the corpse and wrap whoever they reach for as long as they are stuck.</summary>
    public static void Web(Vector3 at, IEnumerable<Enemy> caught, float seconds)
    {
        Blast(at, 9, Gold);
        foreach (var enemy in caught)
        {
            var seed = enemy.No;
            Run(seconds, age =>
            {
                if (!IsInstanceValid(enemy))
                    return;
                Knot(enemy.Middle, enemy.Size * 2.2f, 12, Gold, 0.8f, seed, Open(age, seconds - age));
                var tip = at.Lerp(enemy.Middle, MathF.Sqrt(Math.Min(1, age / 0.16f)));
                var side = (tip - at).Cross(Vector3.Up).Normalized();
                for (var i = -1; i <= 1; i++) // three strands, bent apart
                    Strand(at, at + side * i * 5, tip + side * i * 5, tip, Gold, 1.1f - Math.Abs(i) * 0.4f);
            });
        }
    }

    /// <summary>Cytokine Echo: a thick round beam, with rings running down it. `clear` studs of its glow are left out, so that it starts past the crosshair.</summary>
    public static void Beam(Vector3 from, Vector3 to, float radius, Color color, float clear)
    {
        if (_here is not { } fx)
            return;
        var way = to - from;
        if (way.Length() < 8)
            way = (way.Length() > 0.1f ? way.Normalized() : Vector3.Forward) * 8;
        foreach (var (wide, see, pale, skip) in new[] { (0.3f, 0f, 0.75f, 0f), (1f, 0.6f, 0.15f, clear) })
        {
            var start = from + way.Normalized() * skip;
            var length = way.Length() - skip;
            var paint = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, AlbedoColor = Shown(color.Lerp(Colors.White, pale)) with { A = 1 - see } };
            var rod = new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 1, RadialSegments = 20, Rings = 1 }, MaterialOverride = paint, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Transform = new Transform3D(Facing(way) * new Basis(Vector3.Right, Mathf.Pi / 2) * Basis.FromScale(new Vector3(radius * 0.8f * wide, length, radius * 0.8f * wide)), start + way.Normalized() * length / 2),
            };
            fx.AddChild(rod);
            var fade = rod.CreateTween().SetParallel().SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            fade.TweenProperty(rod, "scale", new Vector3(0.05f, length, 0.05f), 0.42);
            fade.TweenProperty(paint, "albedo_color:a", 0, 0.42);
            fade.Chain().TweenCallback(Callable.From(rod.QueueFree));
        }
        for (var along = 14f; along < Math.Min(way.Length(), 130); along += 14)
        {
            var at = from + way.Normalized() * along;
            fx.GetTree().CreateTimer(along / 900).Timeout += () => OpenRing(at, color, radius, 0.3f);
        }
        Blast(from + way, radius * 1.6f, color);
    }

    // --- Webs -----------------------------------------------------------------------------------------------------------

    /// <summary>How far a web has sprung open after that long; it shrivels in its last second.</summary>
    public static float Open(double age, double left) => (float)((1 - Math.Exp(-14 * age)) * Math.Clamp(left, 0, 1));

    /// <summary>For this frame only: a tangle of strands around a point that trembles. The same `seed` always gives the same one.</summary>
    public static void Knot(Vector3 at, float radius, int count, Color color, float width, int seed, float open = 1, bool beads = false)
    {
        var state = (uint)seed * 2654435761 + 12345;
        float Next() // -0.5 to 0.5; as good as random, and the same every frame
        {
            state = state * 1664525 + 1013904223;
            return (state >> 8) / (float)(1 << 24) - 0.5f;
        }
        Vector3 Any(float far) => new Vector3(Next(), Next(), Next()) * far * open;
        var now = Time.GetTicksMsec() / 1000f;
        Span<Vector3> tips = stackalloc Vector3[count];
        for (var i = 0; i < count; i++)
        {
            var y = 1 - 2 * (i + 0.5f) / count;
            var around = i * 2.39996f + Next() * 0.5f;
            var flat = MathF.Sqrt(1 - y * y);
            var phase = (Next() + 0.5f) * 6;
            var goal = new Vector3(MathF.Cos(around) * flat, y, MathF.Sin(around) * flat) * radius * (0.9f + Next() * 0.2f);
            var shake = new Vector3(MathF.Sin(now * 3 + phase), MathF.Cos(now * 2.6f + phase), MathF.Sin(now * 2.2f - phase)) * 0.25f;
            var tip = tips[i] = at + (goal + shake) * open;
            Strand(at, at + Any(radius * 0.8f), tip + Any(radius * 0.8f), tip, color, width);
            foreach (var back in stackalloc[] { 1, 3 })
                if (i >= back)
                    Strand(tip, tip + Any(radius * 0.5f), tips[i - back] + Any(radius * 0.5f), tips[i - back], color, width * 0.8f);
            var size = 1.15f + Next() * 0.5f;
            if (beads)
                Piece("chunk", Basis.FromEuler(new Vector3(phase, phase * 2, 0)), tip, color, size);
        }
    }
}
