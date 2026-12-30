using System;
using System.Linq;
using System.Collections.Generic;
using Apoptosis.Rules;
using Godot;
using F = Apoptosis.Rules.Tuning.Feel;
using M = Apoptosis.Rules.Tuning.Movement;

namespace Apoptosis;

/// <summary>The gun in the player's hands: where it hangs, how it kicks, trails behind and reloads, and its own tracers.</summary>
public partial class Gun : Node3D
{
    private static readonly Vector3 Hip = new(0.82f, -0.68f, -1.65f), Aimed = new(0, -0.84f, -1.75f);
    // By class, or by the gun of level 9: its model, and where the shots leave it, measured on the model.
    private static readonly Dictionary<string, (string Model, Vector3 Muzzle)> Guns = new()
    {
        ["Macrophage"] = ("MacrophageGunModel", new(0, 0.03f, -1.35f)),
        ["Neutrophil"] = ("NeutrophilSmgModel", new(0, -0.08f, -0.87f)),
        ["BCell"] = ("BCellSniperModel", new(0, 0.52f, -1.66f)),
        ["NKT"] = ("NktShotgunModel", new(0, 0.54f, -1.37f)),
        ["macrophage_mortar"] = ("MacrophageMortarModel", new(0, 0.09f, -1.26f)),
        ["neutrophil_spray"] = ("NeutrophilSprayModel", new(0, -0.01f, -0.86f)),
        ["bcell_repeater"] = ("BCellRepeaterModel", new(0, 0.61f, -1.29f)),
        ["nkt_double"] = ("NktDoubleModel", new(0, 0.55f, -1.18f)),
    };
    private static readonly Color FlashColor = Color.Color8(255, 236, 150);

    private readonly StandardMaterial3D _chamber = new() { Roughness = 0.5f, EmissionEnabled = true };
    private OmniLight3D _light = null!;
    private Node3D? _model;
    private string _shown = "";
    private Vector3 _muzzle;
    private double _flash;
    private Spring _kickBack = new(5, 0.55), _kickTurn = new(4.5, 0.4), _swayYaw = new(3.4, 0.55), _swayPitch = new(3.4, 0.55), _driftX = new(2.6, 0.6), _driftY = new(2.6, 0.5);

    public override void _Ready()
    {
        TopLevel = true;
        _light = SceneGrade.Lamp(FlashColor, 0.4f, 14, Vector3.Zero); // 3 in Roblox, which only warms what is close
        _light.Visible = false;
        AddChild(_light);
    }

    /// <summary>What the class shoots with, or the gun it chose at level 9.</summary>
    public void Take(string gun)
    {
        if (gun == _shown)
            return;
        _shown = gun;
        _model?.QueueFree();
        (var name, _muzzle) = Guns[gun];
        _light.Position = _muzzle;
        var model = _model = Models.Load(name);
        AddChild(model);
        (_chamber.NormalEnabled, _chamber.NormalTexture, _chamber.AlbedoTexture) = (false, null, null);
        foreach (var node in model.GetChildren())
        {
            var part = (MeshInstance3D)node;
            using var painted = (BaseMaterial3D)part.Mesh.SurfaceGetMaterial(0);
            if (part.Name == "chamber")
            {
                using var normal = painted.NormalTexture;
                (_chamber.NormalEnabled, _chamber.NormalTexture) = (true, normal);
                if (gun is not ("Neutrophil" or "BCell" or "NKT")) // these three have no paint there
                    _chamber.AlbedoTexture = Pale(painted.AlbedoTexture);
                part.MaterialOverride = _chamber;
                continue;
            }
            var look = (BaseMaterial3D)painted.Duplicate();
            look.AlbedoColor = Color.Color8(205, 188, 178); // less blue than in Roblox, for the lamps are pinker here; bone burns out to white this close to the camera
            look.EmissionEnergyMultiplier = 0.7f;
            part.MaterialOverride = look;
        }
    }

    // The paint without its colour, as bright as can be: the ammo gives the colour.
    private static ImageTexture Pale(Texture2D paint)
    {
        using var image = paint.GetImage();
        image.Decompress();
        image.ClearMipmaps();
        image.Convert(Image.Format.L8);
        var data = image.GetData();
        var full = Math.Max(1.0, data.Select(b => (double)b).Average() * 1.35);
        using var bright = Image.CreateFromData(image.GetWidth(), image.GetHeight(), false, Image.Format.L8, [.. data.Select(b => (byte)Math.Min(255, b * 255 / full))]);
        bright.GenerateMipmaps();
        return ImageTexture.CreateFromImage(bright);
    }

    /// <summary>Looking through its scope, only the scope is seen.</summary>
    public bool Hidden { set => _model!.Visible = !value; }

    /// <summary>Between shots the ammo's colour; it drains and refills with light during a reload.</summary>
    public void Glow(Color ammo, float strength)
    {
        var c = new Color(Math.Min(1, ammo.R * strength), Math.Min(1, ammo.G * strength), Math.Min(1, ammo.B * strength));
        _chamber.AlbedoColor = c;
        _chamber.Emission = c * 0.45f; // more, and the screen would bloom around it, which it does not in Roblox
    }

    public void Kick(double strength, double ads)
    {
        _kickBack.Punch(strength * F.GunKick);
        _kickTurn.Punch(strength * 0.45 * F.GunKick * (1 - ads * 0.5));
    }

    public void Flash(AmmoMode mode)
    {
        _flash = 0.045;
        Fx.Spark(this, _muzzle, Match.ColorOf(mode).Lerp(Colors.White, 0.35f), 1.1f, 0.06f);
    }

    public void Jolt(double strength) => _kickBack.Punch(0.3 * strength);

    public void OnMove(Movement.Event what)
    {
        if (what is Movement.Event.Jump or Movement.Event.WallJump)
            _kickTurn.Punch(-0.08 * F.GunSway);
        else if (what is Movement.Event.Slide or Movement.Event.Dash)
            _kickBack.Punch(0.12 * F.GunSway);
    }

    /// <summary>`turn` is how fast the view turns, up and left; `speed` the player's, seen from the eyes; `reload` runs from 0 to 1.</summary>
    public void Hold(double dt, Transform3D eyes, Vector2 turn, Vector3 speed, double ads, double slide, Vector2 bob, double dip, double? reload)
    {
        var sway = F.GunSway * (1 - ads * 0.8);
        var strafe = Math.Clamp(speed.X / M.RunSpeed, -1.6, 1.6);
        var yaw = (float)_swayYaw.Advance(Math.Clamp(-turn.X * 0.022, -0.16, 0.16) * sway, dt);
        var pitch = (float)_swayPitch.Advance(Math.Clamp(-turn.Y * 0.022, -0.13, 0.13) * sway, dt);
        var x = (float)_driftX.Advance(-strafe * 0.07 * sway, dt);
        var y = (float)_driftY.Advance(Math.Clamp(-speed.Y * 0.0022, -0.13, 0.16) * sway, dt);
        var back = (float)_kickBack.Advance(0, dt);
        var up = (float)_kickTurn.Advance(0, dt);

        var (rx, ry, rz, at) = Reloading(reload);
        var s = (float)slide;
        GlobalTransform = eyes
            * new Transform3D(Basis.Identity, Hip.Lerp(Aimed, (float)ads) + new Vector3(-s * 0.1f + bob.X * 0.4f, -s * 0.14f + bob.Y * 0.4f, 0) + at)
            * new Transform3D(Turned(up + pitch, yaw, (float)(-strafe * 0.05 * sway)), new Vector3(x + yaw * 0.6f, y + pitch * 0.4f + (float)dip * 0.25f, back))
            * new Transform3D(Turned(s * 0.28f * 0.15f, 0, -s * 0.28f * 0.65f) * Turned(rx, ry, rz), Vector3.Zero);

        _light.Visible = _flash > 0;
        _flash -= dt;
    }

    private static Basis Turned(float x, float y, float z) => Basis.FromEuler(new Vector3(x, y, z), EulerOrder.Xyz);

    // Dips, is squeezed full in pulses, and snaps back.
    private static (float, float, float, Vector3) Reloading(double? reload)
    {
        if (reload is not { } now)
            return (0, 0, 0, Vector3.Zero);
        var t = (float)now;
        if (t < 0.28f)
        {
            var u = t / 0.28f;
            var s = u * u * (3 - 2 * u);
            return (-0.52f * s, 0.22f * s, 0.56f * s, new Vector3(-0.24f, -0.34f, 0.16f) * s);
        }
        if (t < 0.72f)
        {
            var u = (t - 0.28f) / 0.44f;
            var pulse = Mathf.Sin(u * Mathf.Pi * 4);
            var throb = Mathf.Sin(u * Mathf.Pi);
            return (-0.52f + pulse * 0.14f, 0.22f - pulse * 0.1f, 0.56f + pulse * 0.16f,
                new Vector3(-0.24f + pulse * 0.05f, -0.34f - throb * 0.08f + pulse * 0.04f, 0.16f + pulse * 0.11f));
        }
        var end = (t - 0.72f) / 0.28f;
        var left = 1 - end;
        var thrust = Mathf.Sin(end * Mathf.Pi);
        return (-0.52f * left + thrust * 0.18f, 0.22f * left, 0.56f * left - thrust * 0.14f, new Vector3(-0.24f * left, -0.34f * left + thrust * 0.14f, 0.16f * left - thrust * 0.18f));
    }

    /// <summary>How brightly the chamber glows at that point of a reload.</summary>
    public static float GlowAt(double t) => (float)(t < 0.28 ? 0.25 + (1 - t / 0.28) * 0.45 : t < 0.72 ? 0.25 + (t - 0.28) / 0.44 * 0.95 : 1 + Math.Sin((t - 0.72) / 0.28 * Math.PI) * 0.45);

    /// <summary>My own shot, drawn at once. Where the pellets really land is up to the host.</summary>
    public void Trace(Match match, Fighter me, Transform3D eyes)
    {
        var (mode, color) = (me.Mode, Match.ColorOf(me.Mode));
        var pellets = mode.Pellets ?? 1;
        var from = GlobalTransform * _muzzle;
        if (mode.Cone is { } cone)
            Fx.Spray(from, -eyes.Basis.Z, (float)mode.Range, (float)cone, color);
        // The glob and Cytokine Echo's beam come from the host.
        if (mode.Cone != null || mode.Lob != null || mode.Id == "Cytokine" && match.ChipStates.TryGetValue("cytokine_echo", out var echo) && echo.Have == echo.Need - 1)
            return;
        var spreads = pellets > 1 ? (mode.SpreadRad ?? 0.09) * (me.Perks.Contains("tight_choke") && match.Now < me.ChokeUntil ? Tuning.Perks.ChokeSpread : 1) : 0;
        if (pellets > 1)
            pellets += me.ExtraPellets;
        var banks = me.Perks.Contains("bank_shot");
        for (var i = 0; i < pellets; i++)
        {
            var spread = (float)spreads;
            var way = eyes.Basis * Turned((GD.Randf() * 2 - 1) * spread, (GD.Randf() * 2 - 1) * spread, 0) * Vector3.Forward * (float)mode.Range;
            var hit = match.Cast(eyes.Origin, way, true, me);
            var to = hit?.At ?? eyes.Origin + way;
            Fx.Tracer(from, to, color, pellets > 1 ? 0.05f : banks ? (float)Tuning.Perks.BankWidth : 0.07f, banks ? (float)Tuning.Perks.BankLinger : 0.11f);
            if (hit != null)
                Fx.Splats(to, color, pellets > 1 ? 1 : 3, 0.7f, 14);
        }
    }
}
