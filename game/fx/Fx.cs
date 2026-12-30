using System;
using System.Collections.Generic;
using Apoptosis.Rules;
using Godot;

namespace Apoptosis;

/// <summary>
/// The pieces every effect is built from, in the game's inked-tissue look: splats, torn rings, streaks, flying flesh and
/// twisted strands. Only for the eye. Everything of one kind is drawn in one batch, so a full screen costs little.
/// </summary>
public partial class Fx : Node3D
{
    private const int MostGibs = 140;
    private const int MostSplats = 700;

    // One batch: filled anew every frame.
    private sealed class Cloud
    {
        private const int Stride = 20;
        private readonly MultiMesh _mesh;
        private readonly float[] _buffer;
        private int _count, _shown;

        public Cloud(Node parent, Mesh mesh, Material material, int most)
        {
            _mesh = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true,
                Mesh = mesh, InstanceCount = most, VisibleInstanceCount = 0,
            };
            _buffer = new float[most * Stride];
            parent.AddChild(new MultiMeshInstance3D
            {
                Multimesh = _mesh, MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                CustomAabb = new Aabb(new Vector3(-450, -150, -450), new Vector3(900, 450, 900)),
            });
        }

        public void Add(Basis basis, Vector3 at, Color color, float turn = 0)
        {
            var i = _count * Stride;
            if (i >= _buffer.Length)
                return;
            _count++;
            for (var row = 0; row < 3; row++)
            {
                for (var column = 0; column < 3; column++)
                    _buffer[i++] = basis[column][row];
                _buffer[i++] = at[row];
            }
            (_buffer[i], _buffer[i + 1], _buffer[i + 2], _buffer[i + 3], _buffer[i + 4]) = (color.R, color.G, color.B, color.A, turn);
        }

        public void Show()
        {
            if (_count > 0)
                _mesh.Buffer = _buffer;
            if (_count != _shown)
                _mesh.VisibleInstanceCount = _shown = _count;
            _count = 0;
        }
    }

    private struct Splat
    {
        public Node3D? On; // moves along with it, and `At` is seen from there
        public Vector3 At, Speed;
        public Color Color;
        public float Size, Turn, Spin, Age, Life;
    }

    private struct Ring
    {
        public Vector3 At;
        public Color Color;
        public float Radius, Turn, Spin, Age, Life;
    }

    private struct Streak
    {
        public Vector3 From, To;
        public Color Color;
        public float Width, Clear, Age, Life;
    }

    private struct Gib
    {
        public string Kind;
        public Vector3 At, Speed, Spin;
        public Basis Turn;
        public Color Color;
        public float Size, Age, Life;
    }

    private struct Lash
    {
        public Vector3 From, To;
        public Color Color;
        public float Width, Bend, BendBack, Age, Life;
    }

    // Something that flies straight on until it lands or its time is up.
    private struct Glob
    {
        public int No;
        public Vector3 At, Speed;
        public Color Color;
        public float Size, Age, Life, Drip;
    }

    private const float GibLight = 1.6f; // as bright as Roblox shows them

    private const float GlobLight = 2.2f;

    private static Fx? _here;

    private readonly List<Splat> _splats = [];
    private readonly List<Ring> _rings = [];
    private readonly List<Streak> _streaks = [];
    private readonly List<Gib> _gibs = [];
    private readonly List<Lash> _lashes = [];
    private readonly List<Glob> _globs = [];
    private readonly Dictionary<string, Cloud> _flesh = [];
    private readonly ImmediateMesh _strands = new();
    private Cloud _splatCloud = null!, _ringCloud = null!, _streakCloud = null!;
    private SceneGrade _grade = null!;

    public static Fx Create(string stageId) => new() { Name = "Fx", _grade = SceneGrade.Of(stageId) };

    public override void _EnterTree()
    {
        _here = this;
        _splatCloud = new Cloud(this, new QuadMesh(), Billboard("fx_splat"), MostSplats);
        _ringCloud = new Cloud(this, new QuadMesh(), Billboard("fx_ring"), 60);
        _streakCloud = new Cloud(this, new BoxMesh(), new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, VertexColorUseAsAlbedo = true,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        }, 400);
        foreach (var kind in new[] { "chunk", "shred", "nucleoid" })
        {
            var prop = Models.Prop(kind);
            using var painted = (BaseMaterial3D)prop.Mesh.SurfaceGetMaterial(0);
            var material = (BaseMaterial3D)painted.Duplicate();
            material.VertexColorUseAsAlbedo = true;
            _flesh[kind] = new Cloud(this, prop.Mesh, material, MostGibs + 60);
            prop.Free();
        }
        using var strand = GD.Load<Texture2D>("res://assets/textures/fx_strand.png");
        AddChild(new MeshInstance3D
        {
            Mesh = _strands, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            CustomAabb = new Aabb(new Vector3(-450, -150, -450), new Vector3(900, 450, 900)),
            MaterialOverride = Pictured("strand", strand),
        });
    }

    public override void _ExitTree() => _here = null;

    private ShaderMaterial Billboard(string picture)
    {
        using var image = GD.Load<Texture2D>($"res://assets/textures/{picture}.png");
        return Pictured("billboard", image);
    }

    private ShaderMaterial Pictured(string shader, Texture2D picture)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>($"res://game/fx/{shader}.gdshader") };
        material.SetShaderParameter("picture", picture);
        material.SetShaderParameter("exposure", Mathf.Pow(2, (float)_grade.Exposure));
        return material;
    }

    private static float Rand(float from, float to) => (float)GD.RandRange((double)from, to);

    private static Vector3 AnyWay() => new Vector3(Rand(-1, 1), Rand(-1, 1), Rand(-1, 1)).Normalized();

    // --- What the game calls -----------------------------------------------------------------------------------------

    public static void Splats(Vector3 at, Color color, double count, float size, float speed)
    {
        if (_here is not { } fx)
            return;
        var shown = color.SrgbToLinear();
        for (var i = 0; i < (int)(count * Tuning.Visuals.Gore + 0.5) && fx._splats.Count < MostSplats; i++)
            fx._splats.Add(new Splat
            {
                At = at, Speed = AnyWay() * Rand(speed * 0.35f, speed), Color = shown, Size = size,
                Turn = Rand(0, Mathf.Tau), Spin = Rand(-2.8f, 2.8f), Life = Rand(0.3f, 0.65f),
            });
    }

    /// <summary>One splat that stays where it is: a muzzle flash.</summary>
    public static void Spark(Node3D on, Vector3 at, Color color, float size, float life) =>
        _here?._splats.Add(new Splat { On = on, At = at, Color = color.SrgbToLinear(), Size = size, Turn = Rand(0, Mathf.Tau), Life = life });

    /// <summary>A torn ring that opens to that many studs.</summary>
    public static void OpenRing(Vector3 at, Color color, float radius, float life) =>
        _here?._rings.Add(new Ring { At = at, Color = color.SrgbToLinear(), Radius = radius, Turn = Rand(0, Mathf.Tau), Spin = Rand(-0.7f, 0.7f), Life = life });

    /// <summary>The streak of a shot: a pale core in a coloured glow.</summary>
    public static void Tracer(Vector3 from, Vector3 to, Color color, float width, float life = 0.11f)
    {
        if (_here is not { } fx || from.DistanceTo(to) < 2)
            return;
        fx._streaks.Add(new Streak { From = from, To = to, Color = fx._grade.Unfilmed(color.Lerp(Colors.White, 0.6f)), Width = width, Clear = 0.05f, Life = life });
        fx._streaks.Add(new Streak { From = from, To = to, Color = fx._grade.Unfilmed(color), Width = width * 2.4f, Clear = 0.6f, Life = life });
    }

    /// <summary>Torn-off flesh, thrown outward. Falls, spins and shrinks away.</summary>
    public static void Gibs(string kind, Vector3 at, Color color, double count, float size, float speed)
    {
        if (_here is not { } fx)
            return;
        for (var i = 0; i < (int)(count * Tuning.Visuals.Gore + 0.5) && fx._gibs.Count < MostGibs; i++)
        {
            var way = new Vector3(Rand(-0.5f, 0.5f), Rand(-0.25f, 0.65f), Rand(-0.5f, 0.5f)).Normalized();
            fx._gibs.Add(new Gib
            {
                Kind = kind, At = at + way * size, Speed = way * speed * Rand(0.5f, 1.1f), Spin = new Vector3(Rand(-11, 11), Rand(-11, 11), Rand(-11, 11)),
                Turn = Basis.FromEuler(new Vector3(Rand(0, 6), Rand(0, 6), Rand(0, 6))), Color = color.SrgbToLinear() * GibLight, Size = size * Rand(0.6f, 1.4f), Life = Rand(0.7f, 1.2f),
            });
        }
    }

    public static void Flash(Vector3 at, Color color, float range, float life)
    {
        if (_here is not { } fx)
            return;
        var light = SceneGrade.Lamp(color, 3.5f * (float)Tuning.Visuals.Bloom, range, at);
        fx.AddChild(light);
        var fade = light.CreateTween();
        fade.TweenProperty(light, "light_energy", 0, life).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        fade.TweenCallback(Callable.From(light.QueueFree));
    }

    /// <summary>A strand that whips from one place to another and withers.</summary>
    public static void Whip(Vector3 from, Vector3 to, Color color, float width, float life) =>
        _here?._lashes.Add(new Lash { From = from, To = to, Color = color.SrgbToLinear(), Width = width, Bend = Rand(-0.3f, 0.3f), BendBack = Rand(-0.3f, 0.3f), Life = life });

    /// <summary>For this frame only: a twisted fibre along a curve. Call it from _Process.</summary>
    public static void Strand(Vector3 from, Vector3 bend, Vector3 bendBack, Vector3 to, Color color, float width)
    {
        if (_here is { } fx)
            fx._drawn.Add((from, bend, bendBack, to, color.SrgbToLinear(), width));
    }

    /// <summary>Light that the screen shows as this colour.</summary>
    public static Color Shown(Color color)
    {
        var light = _here?._grade.Unfilmed(color) ?? color;
        light.A = color.A;
        return light;
    }

    /// <summary>The same for one object's shader. As a Color, Godot would take the light for paint and darken it once more.</summary>
    public static Vector4 Numbers(Color color)
    {
        var light = Shown(color);
        return new Vector4(light.R, light.G, light.B, light.A);
    }

    /// <summary>A thin glowing ball, one stud wide.</summary>
    public static MeshInstance3D Skin(Color color)
    {
        var ball = new MeshInstance3D { Mesh = Ball, MaterialOverride = _skin ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://game/fx/membrane.gdshader") }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        ball.SetInstanceShaderParameter("color", Fx.Numbers(color));
        return ball;
    }

    private static readonly SphereMesh Ball = new() { Radius = 0.5f, Height = 1, RadialSegments = 24, Rings = 12 };
    private static ShaderMaterial? _skin;

    // --- What the server announces --------------------------------------------------------------------------------------

    private static readonly Color Gold = Color.Color8(246, 226, 150);

    public static void Impact(Vector3 at, Color color, bool weak)
    {
        Splats(at, weak ? Gold : color, weak ? 7 : 3, 1.1f, 26);
        if (weak)
            OpenRing(at, Gold, 3.2f, 0.22f);
    }

    public static void Fly(int no, Vector3 at, Vector3 speed, Color color, float size, float life) =>
        _here?._globs.Add(new Glob { No = no, At = at, Speed = speed, Color = color, Size = size, Life = life });

    public static void Land(int no) => _here?._globs.RemoveAll(g => g.No == no);

    /// <summary>A burst that reaches that many studs. A large one shows how far with a thin bubble.</summary>
    public static void Blast(Vector3 at, float radius, Color color)
    {
        OpenRing(at, color, radius, 0.34f);
        Splats(at, color, Math.Clamp(radius, 4, 14), 0.8f + radius * 0.09f, radius * 4);
        if (radius <= 6 || _here is not { } fx)
            return;
        Flash(at, color, radius * 2, 0.3f);
        var ball = Skin(color);
        ball.Position = at;
        ball.Scale = Vector3.One * radius * 0.5f;
        fx.AddChild(ball);
        var grow = ball.CreateTween().SetParallel();
        grow.TweenProperty(ball, "scale", Vector3.One * radius * 2, 0.4).SetTrans(Tween.TransitionType.Quint).SetEase(Tween.EaseType.Out);
        grow.TweenMethod(Callable.From((float clear) => ball.SetInstanceShaderParameter("color", Numbers(color with { A = 1 - clear }))), 0f, 1f, 0.4)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        grow.Chain().TweenCallback(Callable.From(ball.QueueFree));
    }

    public static void Death(Vector3 at, Color color, float scale)
    {
        OpenRing(at, color.Lerp(Colors.White, 0.35f), 4.6f * scale, 0.36f);
        Splats(at, color, 14, 1.15f * scale, 24 * scale);
        Gibs("chunk", at, color, 6, 0.75f * scale, 24 * scale);
        Gibs("shred", at, color.Lerp(Colors.White, 0.2f), 6, 1.1f * scale, 18 * scale);
        Gibs("nucleoid", at, Colors.White, 1, 0.8f * scale, 9 * scale);
        Flash(at, color, 14 * scale, 0.28f);
    }

    // --- Every frame ----------------------------------------------------------------------------------------------------

    private readonly List<(Vector3 From, Vector3 Bend, Vector3 BendBack, Vector3 To, Color Color, float Width)> _drawn = [];

    public override void _Process(double delta)
    {
        var dt = (float)Math.Min(delta, 0.1);
        for (var i = _splats.Count - 1; i >= 0; i--)
        {
            var s = _splats[i];
            s.Age += dt / s.Life;
            if (Gone(_splats, i, s.Age))
                continue;
            if (s.On == null)
                s.Speed = s.Speed * MathF.Pow(2, -2.5f * dt) + Vector3.Down * 55 * dt;
            s.At += s.Speed * dt;
            s.Turn += s.Spin * dt;
            _splats[i] = s;
            var size = s.Size * (s.Age < 0.15f ? 0.5f + s.Age / 0.3f : s.Age < 0.6f ? 1 - (s.Age - 0.15f) / 0.45f * 0.2f : 0.8f * (1 - s.Age) / 0.4f);
            _splatCloud.Add(Basis.Identity.Scaled(Vector3.One * size), s.On is { } on && IsInstanceValid(on) ? on.ToGlobal(s.At) : s.At, s.Color with { A = Math.Min(1, (1 - s.Age) * 5) }, s.Turn);
        }
        for (var i = _rings.Count - 1; i >= 0; i--)
        {
            var r = _rings[i];
            r.Age += dt / r.Life;
            if (Gone(_rings, i, r.Age))
                continue;
            r.Turn += r.Spin * dt;
            _rings[i] = r;
            var size = r.Radius * (r.Age < 0.35f ? Mathf.Lerp(0.25f, 0.8f, r.Age / 0.35f) : Mathf.Lerp(0.8f, 1.05f, (r.Age - 0.35f) / 0.65f));
            var alpha = r.Age < 0.45f ? 1 - r.Age / 3 : 0.85f * (1 - r.Age) / 0.55f;
            _ringCloud.Add(Basis.Identity.Scaled(Vector3.One * size), r.At, r.Color with { A = alpha }, r.Turn);
        }
        for (var i = _streaks.Count - 1; i >= 0; i--)
        {
            var s = _streaks[i];
            // Drawn before it ages: a shot must be seen, however slow the screen is.
            var left = (1 - s.Age) * (1 - s.Age);
            var width = Mathf.Lerp(0.01f, s.Width, left);
            var way = s.To - s.From;
            _streakCloud.Add(Facing(way) * Basis.Identity.Scaled(new Vector3(width, width, way.Length())), (s.From + s.To) / 2, s.Color with { A = (1 - s.Clear) * left });
            s.Age += dt / s.Life;
            if (!Gone(_streaks, i, s.Age))
                _streaks[i] = s;
        }
        for (var i = _gibs.Count - 1; i >= 0; i--)
        {
            var g = _gibs[i];
            g.Age += dt / g.Life;
            if (Gone(_gibs, i, g.Age))
                continue;
            g.Speed = g.Speed * (1 - Math.Min(1, dt * 1.6f)) + Vector3.Down * 85 * dt;
            g.At += g.Speed * dt;
            g.Turn = (g.Turn * Basis.FromEuler(g.Spin * dt)).Orthonormalized();
            _gibs[i] = g;
            var size = g.Size * (g.Age > 0.55f ? Math.Max(0.05f, 1 - (g.Age - 0.55f) / 0.45f) : 1);
            _flesh[g.Kind].Add(g.Turn.Scaled(Vector3.One * size), g.At, g.Color);
        }
        for (var i = _globs.Count - 1; i >= 0; i--)
        {
            var g = _globs[i];
            g.Age += dt / g.Life;
            if (Gone(_globs, i, g.Age))
                continue;
            g.At += g.Speed * dt;
            g.Drip += dt * 22;
            if (g.Drip >= 1)
            {
                g.Drip--;
                _splats.Add(new Splat { At = g.At, Color = g.Color.SrgbToLinear(), Size = 0.8f, Turn = Rand(0, Mathf.Tau), Spin = Rand(-2.8f, 2.8f), Life = 0.4f });
            }
            _globs[i] = g;
            _flesh["chunk"].Add(Basis.Identity.Scaled(Vector3.One * g.Size), g.At, g.Color.SrgbToLinear() * GlobLight);
            // The tail of the last 0.28 s: thinner and clearer towards its end.
            const int pieces = 6;
            var length = g.Speed * Math.Min(g.Age * g.Life, 0.28f) / pieces;
            if (length.IsZeroApprox())
                continue;
            for (var n = 0; n < pieces; n++)
            {
                var left = 1 - (n + 0.5f) / pieces;
                var width = g.Size * 0.78f * left;
                _streakCloud.Add(Facing(length) * Basis.Identity.Scaled(new Vector3(width, width, length.Length())), g.At - length * (n + 0.5f), _grade.Unfilmed(g.Color) with { A = 0.65f * left });
            }
        }
        for (var i = _lashes.Count - 1; i >= 0; i--)
        {
            var l = _lashes[i];
            l.Age += dt / l.Life;
            if (Gone(_lashes, i, l.Age))
                continue;
            _lashes[i] = l;
            var left = 1 - l.Age * l.Age;
            var way = l.To - l.From;
            _drawn.Add((l.From, l.From + way * l.Bend * left, l.To + way * l.BendBack * left, l.To, l.Color, l.Width * left));
        }
        _splatCloud.Show();
        _ringCloud.Show();
        _streakCloud.Show();
        foreach (var cloud in _flesh.Values)
            cloud.Show();
        // After everybody else's _Process, so that this frame's strands are all in.
        CallDeferred(nameof(DrawStrands));
    }

    // The last one takes the place of one that is over.
    private static bool Gone<T>(List<T> list, int i, float age)
    {
        if (age < 1)
            return false;
        list[i] = list[^1];
        list.RemoveAt(list.Count - 1);
        return true;
    }

    private static Basis Facing(Vector3 way) => Basis.LookingAt(way, Math.Abs(way.Normalized().Y) > 0.99f ? Vector3.Right : Vector3.Up);

    private bool _strandsShown;

    private void DrawStrands()
    {
        if (_drawn.Count == 0 && !_strandsShown)
            return;
        _strandsShown = _drawn.Count > 0;
        _strands.ClearSurfaces();
        var eye = GetViewport().GetCamera3D()?.GlobalPosition ?? Vector3.Zero;
        foreach (var s in _drawn)
        {
            const int pieces = 16;
            _strands.SurfaceBegin(Mesh.PrimitiveType.TriangleStrip);
            _strands.SurfaceSetColor(s.Color);
            var along = 0f;
            var last = s.From;
            for (var i = 0; i <= pieces; i++)
            {
                var t = i / (float)pieces;
                var at = s.From.BezierInterpolate(s.Bend, s.BendBack, s.To, t);
                var way = s.From.BezierDerivative(s.Bend, s.BendBack, s.To, t);
                var side = way.Cross(eye - at).Normalized() * s.Width / 2;
                along += at.DistanceTo(last) / (s.Width * 4.5f + 0.001f);
                last = at;
                _strands.SurfaceSetUV(new Vector2(along, 0));
                _strands.SurfaceAddVertex(at + side);
                _strands.SurfaceSetUV(new Vector2(along, 1));
                _strands.SurfaceAddVertex(at - side);
            }
            _strands.SurfaceEnd();
        }
        _drawn.Clear();
    }
}
