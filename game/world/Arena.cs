using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Apoptosis.Rules;
using Godot;

namespace Apoptosis;

/// <summary>
/// One organ from assets/world, alive: flesh moves by OrganMotion on a shared clock, so nothing has to be sent.
/// Solid parts are bodies posed in the physics step, everything visible is drawn in a few batches.
/// </summary>
public partial class Arena : Node3D
{
    private const float FastestCarry = 40; // a hitch must not fling anyone
    private const float Near = 110;
    private const float OrganLight = 1.8f; // the lamp inside of it shines through
    private const float PedestalLight = 1.5f;
    private const float NeonLight = 3, LampLight = 2.3f; // more, and the halo turns red
    private const float VeinLight = 0.12f; // measured against Roblox, as the factors in SceneGrade

    // A resting place that moves. Decoration on it moves along.
    private sealed class Flesh
    {
        public required Transform3D Home;
        public required OrganMotion.Kind Kind;
        public required bool Hangs;
        public StaticBody3D? Body;
        public Vector3 Moved;
    }

    private readonly record struct Drawn(Transform3D Home, Color Color, Flesh? Host);

    private sealed record Batch(MultiMesh Mesh, Drawn[] Parts, float[] Buffer);

    private readonly List<Flesh> _flesh = [];
    private readonly List<Batch> _batches = [];
    private ShaderMaterial? _veins;
    private int _layoutFrom = 1, _layoutTo = 1;
    private double _layoutAt = -100;
    private int _turn;

    public string StageId { get; private set; } = "heart";
    public Vector3 SpawnPos { get; private set; }
    public Vector3 Organ { get; private set; }
    public float WallHeight { get; private set; }
    public Obstacle[] Obstacles { get; private set; } = [];
    public (string Kind, Vector3 At)[] Holes { get; private set; } = [];
    public double Now { get; set; }
    public bool Still { get; set; } // somebody turned the movement off
    public int SolidCount { get; private set; }

    public static Arena Create(string stageId)
    {
        var arena = new Arena { StageId = stageId, Name = "Arena", ProcessPhysicsPriority = -10 };
        arena.Load();
        return arena;
    }

    // .NET would hold the pictures until after Godot has shut down.
    public override void _ExitTree()
    {
        _veins?.Dispose();
        _veins = null;
        GC.Collect();
        GC.WaitForPendingFinalizers();
    }

    /// <summary>Starts the slow move to another floor layout.</summary>
    public int Layout => _layoutTo;
    public void SetLayout(int layout) => (_layoutFrom, _layoutTo, _layoutAt) = (_layoutTo, layout, Now);

    /// <summary>How far a point of living flesh is from its resting place.</summary>
    public Vector3 Shift(OrganMotion.Kind kind, Vector3 p, double now)
    {
        if (Still)
            return Vector3.Zero;
        var (x, y, z) = OrganMotion.Offset(StageId, kind, p.X, p.Y, p.Z, now * Tuning.Arena.Speed);
        var move = new Vector3((float)x, (float)y, (float)z) * (float)Tuning.Arena.Motion;
        if (kind == OrganMotion.Kind.Floor && (_layoutFrom != 1 || _layoutTo != 1))
        {
            var u = Math.Clamp((now - _layoutAt) / Tuning.Arena.LayoutTime, 0, 1);
            u = u * u * (3 - 2 * u);
            move.Y += (float)(OrganMotion.Relief(_layoutFrom, p.X, p.Z) * (1 - u) + OrganMotion.Relief(_layoutTo, p.X, p.Z) * u);
        }
        return move;
    }

    /// <summary>The height enemies keep away from: the living floor, without what stands on it.</summary>
    public float FloorAt(float x, float z) => (float)Ground.FloorY(StageId, x, z) + Shift(OrganMotion.Kind.Floor, new Vector3(x, 0, z), Now).Y;

    public override void _PhysicsProcess(double delta)
    {
        MoveTo(Now + delta, delta);
    }

    /// <summary>Poses everything solid for that moment. The speed of each surface comes from the last pose.</summary>
    public void MoveTo(double now, double delta)
    {
        Now = now;
        foreach (var f in _flesh)
        {
            if (f.Body == null)
                continue;
            var move = Shift(f.Kind, f.Home.Origin, Now);
            var velocity = (move - f.Moved) / (float)delta;
            f.Body.ConstantLinearVelocity = velocity.Length() < FastestCarry ? velocity : Vector3.Zero;
            f.Body.Position = f.Home.Origin + move;
            f.Body.ForceUpdateTransform(); // or the physics only hears of it at the end of the frame
            f.Moved = move;
        }
    }

    private double _sinceTidy;

    public override void _Process(double delta)
    {
        // Little and often: .NET would let the garbage pile up for a minute and then stop the game for up to 190 ms.
        _sinceTidy += delta;
        if (_sinceTidy > 1)
        {
            _sinceTidy = 0;
            GC.Collect(1);
        }
        // Between the last two physics steps, like the player's eyes.
        var now = Now - (1 - Engine.GetPhysicsInterpolationFraction()) / Engine.PhysicsTicksPerSecond;
        _veins?.SetShaderParameter("glow", VeinLight * Tuning.Visuals.VeinGlow * (1 + (Still ? 0 : 0.65 * OrganMotion.Pulse(StageId, now * Tuning.Arena.Speed)) * Tuning.Visuals.VeinPulse));
        Draw(now, GetViewport().GetCamera3D()?.GlobalPosition);
    }

    // Distant flesh moves every second frame.
    private void Draw(double now, Vector3? viewer)
    {
        _turn = 1 - _turn;
        foreach (var batch in _batches)
        {
            Flesh? last = null;
            var hostNow = Transform3D.Identity;
            for (var i = 0; i < batch.Parts.Length; i++)
            {
                var part = batch.Parts[i];
                if (part.Host is not { } host)
                    continue;
                if (viewer is { } eye && i % 2 == _turn && part.Home.Origin.DistanceSquaredTo(eye) > Near * Near)
                    continue;
                if (host != last)
                {
                    last = host;
                    hostNow = Pose(host, now);
                }
                Write(batch.Buffer, i, hostNow * part.Home);
            }
            batch.Mesh.Buffer = batch.Buffer;
        }
    }

    // From resting place to now.
    private Transform3D Pose(Flesh f, double now)
    {
        var p = f.Home.Origin;
        var move = Shift(f.Kind, p, now);
        if (!f.Hangs || Still)
            return new Transform3D(Basis.Identity, move);
        var sway = 0.07 * Tuning.Arena.Motion;
        var swing = Basis.FromEuler(new Vector3((float)(sway * Math.Sin(now * 0.72 + p.X)), 0, (float)(sway * Math.Cos(now * 0.58 + p.Z))), EulerOrder.Xyz);
        return new Transform3D(f.Home.Basis * swing, p + move) * f.Home.AffineInverse();
    }

    private static void Write(float[] buffer, int slot, Transform3D t)
    {
        var at = slot * 16;
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
                buffer[at++] = t.Basis[column][row];
            buffer[at++] = t.Origin[row];
        }
    }

    // --- Loading ---------------------------------------------------------------------------------------------------

    private void Load()
    {
        var places = JsonDocument.Parse(FileAccess.GetFileAsString("res://assets/world/places.json")).RootElement.GetProperty(StageId);
        SpawnPos = Vec(places.GetProperty("spawnPos"));
        Organ = Vec(places.GetProperty("organ"));
        WallHeight = places.GetProperty("wallHeight").GetSingle();
        Holes = [.. places.GetProperty("spawnPoints").EnumerateArray().Select(h => (Text(h, "kind"), Vec(h.GetProperty("pos"))))];
        Obstacles = [.. places.GetProperty("obstacles").EnumerateArray().Select(o => new Obstacle(o.GetProperty("pos")[0].GetDouble(), o.GetProperty("pos")[2].GetDouble(),
            o.GetProperty("radius").GetDouble(), o.TryGetProperty("topY", out var top) ? top.GetDouble() : 14))];

        var parts = FileAccess.GetFileAsString($"res://assets/world/{StageId}.jsonl").Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => JsonDocument.Parse(line).RootElement).ToDictionary(p => p.GetProperty("i").GetInt32());
        // A SpecialMesh child draws its block as an ellipsoid.
        var round = parts.Values.Where(p => Text(p, "c") == "SpecialMesh").Select(p => p.GetProperty("p").GetInt32()).ToHashSet();

        var flesh = new Dictionary<int, Flesh>();
        foreach (var (id, p) in parts)
            if (p.TryGetProperty("at", out var at) && at.TryGetProperty("FleshKind", out var kind))
                _flesh.Add(flesh[id] = new Flesh
                {
                    Home = Frame(p),
                    Kind = Enum.Parse<OrganMotion.Kind>(kind.GetString()!, true),
                    Hangs = at.GetProperty("Hangs").GetBoolean(),
                });
        Flesh? HostOf(int id) => flesh.TryGetValue(id, out var f) ? f : parts[id].TryGetProperty("on", out var on) ? HostOf(on.GetInt32()) : null;

        var villus = Villus().GetAabb();
        var batches = new Dictionary<(string Shape, string Look), List<Drawn>>();
        foreach (var (id, p) in parts)
        {
            if (Text(p, "c") == "PointLight")
            {
                var holder = parts[p.GetProperty("p").GetInt32()];
                var lamp = SceneGrade.Lamp(new Color(Text(p, "Color")), p.GetProperty("Brightness").GetSingle(), p.GetProperty("Range").GetSingle(), Frame(holder).Origin);
                if (Text(holder, "n") == "OrganCore")
                    lamp.LightSpecular = 0; // so close to the floor it would gleam white
                AddChild(lamp);
            }
            else if (Text(p, "c") == "Beam")
            {
                var hangs = Frame(parts[p.GetProperty("p").GetInt32()]).Origin;
                AddChild(Haze.Shaft(p, hangs + Frame(parts[p.GetProperty("a0").GetInt32()]).Origin, hangs + Frame(parts[p.GetProperty("a1").GetInt32()]).Origin, StageId));
            }
            else if (Text(p, "c") == "ParticleEmitter")
            {
                var box = parts[p.GetProperty("p").GetInt32()];
                AddChild(Haze.Drift(p, Frame(box).Origin, Vec(box.GetProperty("s"))));
            }
            if (!p.TryGetProperty("s", out var s))
                continue;
            var (frame, size) = (Frame(p), Vec(s));
            var shape = Text(p, "c") == "MeshPart" ? "Villus" : round.Contains(id) ? "Ellipsoid" : Text(p, "shape");
            if (shape == "Ball")
                size = Vector3.One * Math.Min(size.X, Math.Min(size.Y, size.Z));
            if (!p.TryGetProperty("CanCollide", out _))
                AddBody(flesh.GetValueOrDefault(id), frame, size, shape);

            var clear = p.TryGetProperty("Transparency", out var t) ? t.GetSingle() : 0;
            if (clear >= 1)
                continue;
            var color = new Color(Text(p, "Color"));
            if (Text(p, "n") == "OrganCore")
                color = (color.SrgbToLinear() * OrganLight).LinearToSrgb();
            else if (Text(p, "n") == "OrganPedestal")
                color = (color.SrgbToLinear() * PedestalLight).LinearToSrgb();
            // The tissue shader takes alpha as a seed, so that neighbours do not show the same piece of the picture.
            var look = Text(p, "MaterialVariant") is { Length: > 0 } tissue ? tissue : Text(p, "Material") == "Neon" ? "Neon" : "Plain";
            color.A = look is "Neon" or "Plain" ? 1 - clear : id * 0.618f % 1;
            if (shape == "Villus" && Pictures.ContainsKey(look))
                (look, color.A) = (look + Flat, 0);
            if (look == "Neon")
            {
                color = (color.SrgbToLinear() * 1.6f).LinearToSrgb().Clamp(); // measured in Roblox, all three organs
                color = Shine(color, SceneGrade.Of(StageId).Unfilmed(color), Text(p, "n").StartsWith("BioLamp") ? LampLight : NeonLight);
            }
            if (clear > 0)
                look = look == "Neon" ? "NeonVeil" : "Veil";
            if (shape is "Ball" or "Ellipsoid")
                shape = size[(int)size.MaxAxisIndex()] > 12 ? "Ball" : "Bead";
            if (!batches.TryGetValue((shape, look), out var list))
                batches[(shape, look)] = list = [];
            var fit = shape == "Villus" ? Transform3D.Identity.Translated(-villus.GetCenter()).Scaled(size / villus.Size) : Transform3D.Identity.Scaled(size); // Roblox places a mesh by its middle
            list.Add(new Drawn(frame * fit, color, HostOf(id)));
        }
        var looks = batches.Keys.Select(k => k.Look).Distinct().ToDictionary(look => look, LookOf);
        foreach (var ((shape, look), list) in batches)
            AddBatch(MeshOf(shape), looks[look], [.. list.OrderBy(d => d.Host?.GetHashCode() ?? 0)]);
    }

    // A channel at its end cannot get brighter on the screen, but the screen blooms around it: neon glows without losing its colour.
    private static Color Shine(Color shown, Color light, float most)
    {
        var top = Math.Max(shown.R, Math.Max(shown.G, shown.B));
        for (var i = 0; i < 3; i++)
            light[i] *= 1 + (most - 1) * Mathf.Pow(Mathf.Clamp(shown[i] / top, 0, 1), 2.5f); // the more a channel has, or orange would glow red
        return light;
    }

    private void AddBody(Flesh? flesh, Transform3D frame, Vector3 size, string shape)
    {
        var body = new StaticBody3D { Transform = frame };
        var collision = new CollisionShape3D();
        switch (shape)
        {
            case "Ball":
                collision.Shape = new SphereShape3D { Radius = size.X / 2 };
                break;
            case "Cylinder": // along x in Roblox, along y here
                collision.Shape = new CylinderShape3D { Radius = size.Y / 2, Height = size.X };
                collision.Rotation = new Vector3(0, 0, Mathf.Pi / 2);
                break;
            default:
                collision.Shape = new BoxShape3D { Size = size };
                break;
        }
        body.AddChild(collision);
        AddChild(body);
        SolidCount++;
        if (flesh != null)
            flesh.Body = body;
    }

    private void AddBatch(Mesh mesh, Material material, Drawn[] parts)
    {
        var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = mesh, InstanceCount = parts.Length };
        var buffer = new float[parts.Length * 16];
        for (var i = 0; i < parts.Length; i++)
        {
            Write(buffer, i, parts[i].Home);
            var color = parts[i].Color;
            (buffer[i * 16 + 12], buffer[i * 16 + 13], buffer[i * 16 + 14], buffer[i * 16 + 15]) = (color.R, color.G, color.B, color.A);
        }
        many.Buffer = buffer;
        AddChild(new MultiMeshInstance3D
        {
            Multimesh = many,
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            CustomAabb = new Aabb(new Vector3(-450, -150, -450), new Vector3(900, 450, 900)), // or Godot measures it every frame
        });
        if (parts.Any(p => p.Host != null))
            _batches.Add(new Batch(many, parts, buffer));
    }

    private static Mesh Villus()
    {
        var scene = GD.Load<PackedScene>("res://assets/models/villus.glb").Instantiate();
        var mesh = scene.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>().First().Mesh;
        scene.Free();
        return mesh;
    }

    // One stud wide, tall and long.
    private static Mesh MeshOf(string shape) => shape switch
    {
        "Villus" => Villus(),
        "Ball" => new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 64, Rings = 32 },
        "Bead" => new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 12, Rings = 6 },
        "Cylinder" => Lying(),
        _ => new BoxMesh(),
    };

    private static ArrayMesh Lying()
    {
        var tool = new SurfaceTool();
        tool.AppendFrom(new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 1, RadialSegments = 24, Rings = 0 }, 0,
            new Transform3D(new Basis(Vector3.Back, Mathf.Pi / 2), Vector3.Zero));
        return tool.Commit();
    }

    private static readonly Dictionary<string, string> Pictures = new()
    {
        ["CardiacTissue"] = "cardiac", ["CardiacRib"] = "rib", ["AlveolarMembrane"] = "alveolar", ["HepaticTissue"] = "hepatic",
    };

    // A villus has no place on the picture (no UVs), so Roblox shows its plain colour.
    private const string Flat = " flat";

    private Material LookOf(string look)
    {
        var flat = look.EndsWith(Flat);
        if (!Pictures.TryGetValue(flat ? look[..^Flat.Length] : look, out var picture))
            return new StandardMaterial3D
            {
                VertexColorUseAsAlbedo = true,
                VertexColorIsSrgb = !look.StartsWith("Neon"),
                Roughness = 0.6f,
                ShadingMode = look == "Plain" ? BaseMaterial3D.ShadingModeEnum.PerPixel : BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = look.EndsWith("Veil") ? BaseMaterial3D.TransparencyEnum.Alpha : BaseMaterial3D.TransparencyEnum.Disabled,
            };
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/world/tissue.gdshader") };
        foreach (var map in new[] { "", "_normal", "_rough", "_glow" })
        {
            var path = $"res://assets/textures/{picture}{map}.{(map == "" ? "jpg" : "png")}";
            if (flat || !ResourceLoader.Exists(path))
                continue;
            using var image = GD.Load<Texture2D>(path); // or .NET still holds it when Godot is already gone
            material.SetShaderParameter("picture" + map, image);
        }
        if (picture == "hepatic" && !flat)
            material.SetShaderParameter("studs", 19); // Roblox's "organic" pattern comes out finer here
        if (!flat && picture != "rib")
        {
            _veins = material;
            material.SetShaderParameter("glow_color", SceneGrade.Of(StageId).Glow);
        }
        return material;
    }

    private static string Text(JsonElement p, string key) => p.TryGetProperty(key, out var v) ? v.GetString() ?? "" : "";

    private static Vector3 Vec(JsonElement v) => new(v[0].GetSingle(), v[1].GetSingle(), v[2].GetSingle());

    // Place and rotation vector (axis times angle).
    private static Transform3D Frame(JsonElement p)
    {
        var f = p.GetProperty("cf");
        var turn = new Vector3(f[3].GetSingle(), f[4].GetSingle(), f[5].GetSingle());
        return new Transform3D(turn.IsZeroApprox() ? Basis.Identity : new Basis(turn.Normalized(), turn.Length()), Vec(f));
    }
}
