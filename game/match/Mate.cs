using System;
using Apoptosis.Rules;
using Godot;

namespace Apoptosis;

/// <summary>Another player, as their class's cell: a soft ball around a dark nucleus that stretches the way it flies.</summary>
public partial class Mate : Node3D
{
    private const float Radius = 1.7f;

    private Vector3 _goal, _speed, _last;
    private float _yaw, _pitch;
    private Color _color;
    private MeshInstance3D _nucleus = null!;
    private MeshInstance3D _cell = null!;
    private double _wobble = GD.Randf() * 10;

    public static Mate Create(ClassDef def) => new() { Name = "Mate", _color = Match.ColorOf(def.Modes[def.ModeOrder[0]]) };

    public override void _Ready()
    {
        AddChild(_cell = new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = Radius, Height = Radius * 2, RadialSegments = 20, Rings = 10 },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = _color with { A = 0.62f }, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.35f, RimEnabled = true, Rim = 1, RimTint = 0.3f,
                EmissionEnabled = true, Emission = _color * 0.35f,
            },
        });
        _nucleus = Models.Prop("nucleoid");
        AddChild(_nucleus);
        _cell.AddChild(new Label3D
        {
            Name = "Label", Font = GD.Load<Font>("res://assets/fonts/FredokaOne-Regular.ttf"), Text = "PLAYER", FontSize = 48, OutlineSize = 10, PixelSize = 0.014f, Position = new Vector3(0, 2.6f, 0),
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, OutlineModulate = Color.Color8(18, 11, 14),
        });
    }

    /// <summary>What the other screen says, thirty times a second.</summary>
    public void MoveTo(Vector3 at, float yaw, float pitch)
    {
        if (at.DistanceTo(_goal) > 25)
            GlobalPosition = _last = at; // came back to life
        (_goal, _yaw, _pitch) = (at, yaw, pitch);
    }

    public void Alive(bool yes) => Visible = yes;

    public override void _Process(double delta)
    {
        var dt = (float)delta;
        GlobalPosition = GlobalPosition.Lerp(_goal, 1 - MathF.Exp(-dt * 18));
        _speed = _speed.Lerp((GlobalPosition - _last) / Math.Max(dt, 0.001f), 1 - MathF.Exp(-dt * 10));
        _last = GlobalPosition;
        _wobble += delta;
        // As long as it is fast, and thinner for it, so it keeps its volume.
        var fast = _speed.Length();
        var wide = 1 + (float)Math.Sin(_wobble * 2.1) * 0.03f;
        var stretch = 1 + Math.Min(fast / 95, 1) * 0.45f;
        var way = fast > 1 ? _speed / fast : Vector3.Forward;
        var turn = Basis.LookingAt(way, Math.Abs(way.Y) > 0.99f ? Vector3.Right : Vector3.Up);
        var thin = 1 / MathF.Sqrt(stretch);
        _cell.Basis = turn * Basis.FromScale(new Vector3(thin * wide, thin / wide, stretch));
        // The nucleus leans the way they look.
        var look = Basis.FromEuler(new Vector3(_pitch, _yaw, 0));
        _nucleus.Transform = new Transform3D(look.Scaled(Vector3.One * 1.5f), look * Vector3.Forward * 0.5f);
    }
}
