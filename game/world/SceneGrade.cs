using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Apoptosis.Rules;
using Godot;
using Environment = Godot.Environment;

namespace Apoptosis;

/// <summary>
/// Light, fog, bloom and colour grade of each place, in Roblox's own numbers. The factors that turn them into Godot's
/// were measured: three still views of the heart, rendered per kind of light and fitted to Roblox's pictures.
/// </summary>
public sealed record SceneGrade(
    double Exposure, string Ambient, string Fog, float FogEnd, double Saturation, double Contrast, string Tint, string GlowColor)
{
    private const float AmbientFactor = 1;
    private const float LampFactor = 6.8f;
    private const float LampFade = 0.5f;
    private const float FogFactor = 1.25f;
    private const float Brightest = 4; // the colour table covers light up to this

    private static readonly Dictionary<string, SceneGrade> All = new()
    {
        ["heart"] = new(-0.15, "#a48c92", "#602832", 590, -0.12, 0.06, "#fff0ea", "#ff3c46"),
        ["lungs"] = new(-0.1, "#aa96a4", "#8a5674", 640, 0.1, 0.06, "#ffeef0", "#ff6eb4"),
        ["liver"] = new(-0.05, "#ac9280", "#703c22", 610, -0.3, 0.06, "#fff2e2", "#ff8228"),
    };

    public static SceneGrade Of(string place) => All[place];

    public Color Glow => new(GlowColor);

    /// <summary>The light that the film curve turns back into this colour: glowing parts show their own.</summary>
    public Color Unfilmed(Color shown)
    {
        var light = shown.SrgbToLinear();
        for (var i = 0; i < 3; i++)
        {
            // y = x(2.51x + 0.03) / (x(2.43x + 0.59) + 0.14), solved for x
            var y = Math.Min(light[i], 0.95f);
            var (a, b, c) = (2.51f - 2.43f * y, 0.03f - 0.59f * y, -0.14f * y);
            light[i] = (-b + MathF.Sqrt(b * b - 4 * a * c)) / (2 * a) / Mathf.Pow(2, (float)Exposure);
        }
        return light;
    }

    public static OmniLight3D Lamp(Color color, float brightness, float range, Vector3 at) => new()
    {
        LightColor = color,
        LightEnergy = brightness * LampFactor,
        OmniRange = range,
        OmniAttenuation = LampFade,
        LightSpecular = 0.05f,
        Position = at,
    };

    public WorldEnvironment Light()
    {
        var world = new WorldEnvironment
    {
        Environment = new Environment
        {
            BackgroundMode = Environment.BGMode.Color,
            BackgroundColor = new Color(Fog),
            BackgroundEnergyMultiplier = FogFactor,
            AmbientLightSource = Environment.AmbientSource.Color,
            AmbientLightColor = new Color(Ambient),
            AmbientLightEnergy = AmbientFactor,
            ReflectedLightSource = Environment.ReflectionSource.Disabled,
            TonemapMode = Environment.ToneMapper.Linear,
            TonemapExposure = Mathf.Pow(2, (float)Exposure) / Brightest,
            FogEnabled = true,
            FogMode = Environment.FogModeEnum.Depth,
            FogDepthBegin = 40,
            FogDepthEnd = FogEnd,
            FogDepthCurve = 1,
            FogDensity = 1,
            FogLightColor = new Color(Fog),
            FogLightEnergy = FogFactor,
            FogSkyAffect = 0,
            GlowEnabled = Tuning.Visuals.Bloom > 0,
            GlowIntensity = 1.1f * (float)Tuning.Visuals.Bloom,
            GlowHdrThreshold = 0.8f, // after exposure: neon only, or enemies close by would white out the screen
            GlowNormalized = false,
            GlowHdrScale = 1 / Brightest,
            GlowBlendMode = Environment.GlowBlendModeEnum.Additive,
            AdjustmentEnabled = true,
            AdjustmentColorCorrection = Table((float)Tuning.Visuals.Grade),
        },
    };
        // Halos as narrow as in Roblox, measured at its best graphics level.
        var wide = new[] { 1, 0.7f, 0.15f, 0, 0, 0, 0 };
        for (var i = 0; i < wide.Length; i++)
            world.Environment.SetGlowLevel(i, wide[i]);
        return world;
    }

    // From light to what the screen shows: Roblox's film curve, then its saturation, contrast and tint.
    private ImageTexture3D Table(float look)
    {
        const int size = 48;
        var tint = Colors.White.Lerp(new Color(Tint), look);
        var saturation = 1 + (float)Saturation * look;
        var contrast = 1 + (float)Contrast * look;
        var curve = new float[size];
        for (var i = 0; i < size; i++)
        {
            var x = new Color((i + 0.5f) / size, 0, 0).SrgbToLinear().R * Brightest;
            curve[i] = new Color(x * (2.51f * x + 0.03f) / (x * (2.43f * x + 0.59f) + 0.14f), 0, 0).LinearToSrgb().R;
        }
        var layers = new Godot.Collections.Array<Image>();
        var row = new Half[size * size * 4];
        for (var b = 0; b < size; b++)
        {
            for (var at = 0; at < size * size; at++)
            {
                var c = new Vector3(curve[at % size], curve[at / size], curve[b]);
                c = Vector3.One * c.Dot(new Vector3(0.299f, 0.587f, 0.114f)) * (1 - saturation) + c * saturation;
                c = ((c - Vector3.One / 2) * contrast + Vector3.One / 2) * new Vector3(tint.R, tint.G, tint.B);
                for (var channel = 0; channel < 3; channel++)
                    row[at * 4 + channel] = (Half)Math.Clamp(c[channel], 0, 1);
                row[at * 4 + 3] = Half.One;
            }
            layers.Add(Image.CreateFromData(size, size, false, Image.Format.Rgbah, MemoryMarshal.AsBytes(row.AsSpan()).ToArray()));
        }
        var table = new ImageTexture3D();
        table.Create(Image.Format.Rgbah, size, size, size, false, layers);
        return table;
    }
}
