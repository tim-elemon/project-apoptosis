using System;
using System.Linq;
using System.Text.Json;
using Godot;
using Apoptosis.Rules;

namespace Apoptosis;

/// <summary>What hangs in the air of an organ, as Roblox had it: shafts of light, motes and rising bubbles.</summary>
public static class Haze
{
    private const float MoteLight = 0.28f;
    private const float ShaftLight = 0.58f, LungLight = 0.8f; // as bright as in Roblox

    /// <summary>`beam` is an exported Beam; `top` and `bottom` are where it hangs and where it lands.</summary>
    public static MeshInstance3D Shaft(JsonElement beam, Vector3 top, Vector3 bottom, string stage)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/world/shaft.gdshader") };
        using var picture = GD.Load<Texture2D>("res://assets/textures/light_shaft.png");
        material.SetShaderParameter("picture", picture);
        material.SetShaderParameter("color", Shade(beam, 0));
        material.SetShaderParameter("top", top);
        material.SetShaderParameter("bottom", bottom);
        material.SetShaderParameter("wide_top", beam.GetProperty("Width0").GetSingle());
        material.SetShaderParameter("wide_bottom", beam.GetProperty("Width1").GetSingle());
        material.SetShaderParameter("strength", 1 - beam.GetProperty("Transparency")[1][1].GetSingle());
        material.SetShaderParameter("light", (stage == "lungs" ? LungLight : ShaftLight) * (float)Tuning.Visuals.LightShafts);
        return new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = Vector2.One, SubdivideDepth = 11, Orientation = PlaneMesh.OrientationEnum.Z }, MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(new Vector3(-450, -150, -450), new Vector3(900, 450, 900)),
        };
    }

    private static Color Shade(JsonElement p, int key) => new(p.GetProperty("Color")[key][1].GetString()!);

    /// <summary>`p` is an exported ParticleEmitter that fills a box of that size.</summary>
    public static GpuParticles3D Drift(JsonElement p, Vector3 at, Vector3 box)
    {
        float Two(string key, int i) => p.GetProperty(key)[i].GetSingle();
        var (shortest, longest) = (Two("Lifetime", 0), Two("Lifetime", 1));
        var rises = p.GetProperty("Acceleration")[1].GetSingle();
        var sizes = p.GetProperty("Size").EnumerateArray().ToArray();
        var clear = p.GetProperty("Transparency").EnumerateArray().ToArray();
        var most = sizes.Max(s => s[1].GetSingle());
        var size = new Curve();
        foreach (var s in sizes)
            size.AddPoint(new Vector2(s[0].GetSingle(), s[1].GetSingle() / most));
        var ramp = new Gradient { Offsets = [.. clear.Select(c => c[0].GetSingle())], Colors = [.. clear.Select(c => Shade(p, 0).Lerp(Shade(p, 1), c[0].GetSingle()).SrgbToLinear() with { A = (1 - c[1].GetSingle()) * MoteLight * (1 - p.GetProperty("LightInfluence").GetSingle()) })] };
        return new GpuParticles3D
        {
            Position = at,
            Amount = Math.Max(1, (int)(p.GetProperty("Rate").GetSingle() * longest)),
            Lifetime = longest,
            Preprocess = longest,
            FixedFps = 0,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            VisibilityAabb = new Aabb(-box / 2 - Vector3.One * 30, box + new Vector3(60, 60 + rises * 60, 60)),
            ProcessMaterial = new ParticleProcessMaterial
            {
                EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box, EmissionBoxExtents = box / 2, Direction = Vector3.Up, Spread = rises > 0 ? 16 : 180,
                InitialVelocityMin = Two("Speed", 0), InitialVelocityMax = Two("Speed", 1), Gravity = Vector3.Up * rises, LifetimeRandomness = 1 - shortest / longest,
                ScaleCurve = new CurveTexture { Curve = size }, ColorRamp = new GradientTexture1D { Gradient = ramp },
            },
            DrawPass1 = new QuadMesh
            {
                Size = Vector2.One * most * 2, // Roblox gives half the width
                Material = new StandardMaterial3D
                {
                    AlbedoTexture = Dot(), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, VertexColorUseAsAlbedo = true, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    BlendMode = BaseMaterial3D.BlendModeEnum.Add, BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles, BillboardKeepScale = true, DisableFog = true,
                },
            },
        };
    }

    // A small star: a bright middle and four fine rays.
    private static ImageTexture Dot()
    {
        if (_dot != null)
            return _dot;
        const int size = 64;
        var image = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        for (var x = 0; x < size; x++)
            for (var y = 0; y < size; y++)
            {
                var (a, b) = (Math.Abs(x + 0.5f - size / 2) / size * 2, Math.Abs(y + 0.5f - size / 2) / size * 2);
                var ray = Mathf.Exp(-Math.Min(a, b) * 30) * Mathf.Pow(Math.Max(0, 1 - Math.Max(a, b)), 2);
                var light = Mathf.Exp(-(a * a + b * b) * 30) + 0.6f * ray + 0.12f * Math.Max(0, 1 - Mathf.Sqrt(a * a + b * b));
                image.SetPixel(x, y, Colors.White with { A = Math.Min(1, light) });
            }
        image.GenerateMipmaps();
        return _dot = ImageTexture.CreateFromImage(image);
    }

    private static ImageTexture? _dot;
}
