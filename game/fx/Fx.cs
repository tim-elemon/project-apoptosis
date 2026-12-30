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
    private const int MostStrands = 1400;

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

        public void Add(Basis basis, Vector3 at, Color color, float turn = 0, float more = 0)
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
            (_buffer[i], _buffer[i + 1], _buffer[i + 2], _buffer[i + 3], _buffer[i + 4], _buffer[i + 5]) = (color.R, color.G, color.B, color.A, turn, more);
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
        public float Size, Turn, Spin, Age, Life, Drag, Fall;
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
        public bool Tail; // a flat ribbon instead of a bar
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
        public float Size, Age, Life, Drip, Fall;
        public bool Woven; // a small web, not flesh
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
    private Cloud _splatCloud = null!, _ringCloud = null!, _streakCloud = null!, _tailCloud = null!, _strandCloud = null!;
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
        _tailCloud = new Cloud(this, new QuadMesh(), new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, VertexColorUseAsAlbedo = true,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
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
        using var stab = Models.Load("antibody").GetChild<MeshInstance3D>(0);
        _flesh["antibody"] = new Cloud(this, stab.Mesh, new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = 0.6f }, 200);
        stab.GetParent().Free();
        using var strand = GD.Load<Texture2D>("res://assets/textures/fx_strand.png");
        _strandCloud = new Cloud(this, new QuadMesh { SubdivideWidth = 14 }, Pictured("strand", strand), MostStrands);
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

    // Flat, and turned to the camera: boxes would show their sides and ends.
    private void Ribbon(Vector3 from, Vector3 to, float width, Color color)
    {
        if (GetViewport().GetCamera3D() is not { } camera)
            return;
        var (way, middle) = (to - from, (from + to) / 2);
        var side = way.Cross(camera.GlobalPosition - middle).Normalized();
        if (side != Vector3.Zero)
            _tailCloud.Add(new Basis(side * width, way, side.Cross(way).Normalized()), middle, color);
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
                Turn = Rand(0, Mathf.Tau), Spin = Rand(-2.8f, 2.8f), Life = Rand(0.3f, 0.65f), Drag = 2.5f, Fall = 55,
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

    /// <summary>One more piece of the tail behind what flies, once it is long enough. Gives back where the tail ends now.</summary>
    public static Vector3 Trail(Vector3 from, Vector3 to, Color color, float width)
    {
        if (_here is not { } fx || from.DistanceTo(to) < 1)
            return from;
        fx._streaks.Add(new Streak { From = from, To = to, Color = fx._grade.Unfilmed(color), Width = width, Clear = 0.35f, Life = 0.28f, Tail = true });
        return to;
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
        _here?._lashes.Add(new Lash { From = from, To = to, Color = color, Width = width, Bend = Rand(-0.3f, 0.3f), BendBack = Rand(-0.3f, 0.3f), Life = life });

    /// <summary>For this frame only: a twisted fibre along a curve. Call it from _Process.</summary>
    public static void Strand(Vector3 from, Vector3 bend, Vector3 bendBack, Vector3 to, Color color, float width)
    {
        if (_here is not { } fx || width <= 0)
            return;
        // About as long as the curve is.
        var length = (from.DistanceTo(to) + from.DistanceTo(bend) + bend.DistanceTo(bendBack) + bendBack.DistanceTo(to)) / 2;
        fx._strandCloud.Add(new Basis(from, bend, bendBack), to, color.SrgbToLinear(), width, length / (width * 4.5f));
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

    public static void Fly(int no, Vector3 at, Vector3 speed, Color color, float size, float life, float fall, bool woven) =>
        _here?._globs.Add(new Glob { No = no, At = at, Speed = speed, Color = color, Size = size, Life = life, Fall = fall, Woven = woven });

    public static void Land(int no) => _here?._globs.RemoveAll(g => g.No == no);

    /// <summary>A burst that reaches that many studs. A large one shows how far with a thin bubble.</summary>
    public static void Blast(Vector3 at, float radius, Color color)
    {
        OpenRing(at, color, radius, 0.34f);
        Splats(at, color, Math.Clamp(radius, 4, 14), 0.8f + radius * 0.09f, radius * 4);
        if (radius <= 6)
            return;
        Flash(at, color, radius * 2, 0.3f);
        Bubble(at, radius, color, 0.4f);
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
                s.Speed = s.Speed * MathF.Pow(2, -s.Drag * dt) + Vector3.Down * s.Fall * dt;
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
            var clear = s.Color with { A = (1 - s.Clear) * left };
            if (s.Tail)
                Ribbon(s.From, s.To, width, clear);
            else
                _streakCloud.Add(Facing(way) * Basis.Identity.Scaled(new Vector3(width, width, way.Length())), (s.From + s.To) / 2, clear);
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
            g.Speed += Vector3.Down * g.Fall * dt;
            g.At += g.Speed * dt;
            g.Drip += dt * 22;
            if (g.Drip >= 1)
            {
                g.Drip--;
                _splats.Add(new Splat { At = g.At, Color = g.Color.SrgbToLinear(), Size = 0.8f, Turn = Rand(0, Mathf.Tau), Spin = Rand(-2.8f, 2.8f), Life = 0.4f, Fall = 20 });
            }
            _globs[i] = g;
            if (g.Woven)
                Knot(g.At, 1.9f, 6, g.Color, 0.4f, g.No);
            else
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
                Ribbon(g.At - length * n, g.At - length * (n + 1), width, _grade.Unfilmed(g.Color) with { A = 0.65f * left });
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
            Strand(l.From, l.From + way * l.Bend * left, l.To + way * l.BendBack * left, l.To, l.Color, l.Width * left);
        }
        for (var i = _running.Count - 1; i >= 0; i--)
        {
            var (age, life, each) = _running[i];
            each(age);
            if (age >= life)
                _running.RemoveAt(i);
            else
                _running[i] = (age + dt, life, each);
        }
        // After everybody else's _Process, so that all of this frame is in.
        CallDeferred(nameof(ShowAll));
    }

    private void ShowAll()
    {
        _splatCloud.Show();
        _ringCloud.Show();
        _streakCloud.Show();
        _tailCloud.Show();
        _strandCloud.Show();
        foreach (var cloud in _flesh.Values)
            cloud.Show();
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
}
