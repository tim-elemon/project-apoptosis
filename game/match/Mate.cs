using System;
using Apoptosis.Rules;
using Godot;

namespace Apoptosis;

/// <summary>Another player, as their class's cell: a faceted ball around a dark nucleus that stretches the way it flies.</summary>
public partial class Mate : Node3D
{
    private const float Radius = 1.7f;

    private Vector3 _goal, _speed, _last;
    private float _yaw, _pitch;
    private Color _color;
    private ClassDef _def = null!;
    private MeshInstance3D _nucleus = null!;
    private MeshInstance3D _cell = null!;
    private double _wobble = GD.Randf() * 10;

    public static Mate Create(ClassDef def) => new() { Name = "Mate", _def = def };

    public override void _Ready()
    {
        AddChild(_cell = new MeshInstance3D
        {
            Mesh = Cell(Radius),
            MaterialOverride = new StandardMaterial3D
            {
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.35f, RimEnabled = true, Rim = 1, RimTint = 0.3f,
                EmissionEnabled = true,
            },
        });
        Paint(_def);
        // Dark, and no golden DNA: that means "shoot here" on enemies.
        AddChild(_nucleus = new MeshInstance3D { Mesh = Cell(0.8f), MaterialOverride = new StandardMaterial3D { AlbedoColor = Color.Color8(74, 24, 66), Roughness = 0.5f } });
        _cell.AddChild(new Label3D
        {
            Name = "Label", Font = GD.Load<Font>("res://assets/fonts/FredokaOne-Regular.ttf"), Text = "PLAYER", FontSize = 48, OutlineSize = 10, PixelSize = 0.014f, Position = new Vector3(0, 2.6f, 0),
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, OutlineModulate = Color.Color8(18, 11, 14),
        });
    }

    // Flat faces, a little uneven, as every living thing here.
    private static ArrayMesh Cell(float radius)
    {
        var ball = new SphereMesh { Radius = radius, Height = radius * 2, RadialSegments = 9, Rings = 5 }.GetMeshArrays();
        var (points, order) = (ball[(int)Mesh.ArrayType.Vertex].AsVector3Array(), ball[(int)Mesh.ArrayType.Index].AsInt32Array());
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        tool.SetSmoothGroup(uint.MaxValue);
        foreach (var i in order)
        {
            var p = points[i];
            tool.AddVertex(p * (1 + 0.07f * Mathf.Sin(p.X / radius * 5) * Mathf.Cos(p.Z / radius * 4 + p.Y / radius * 3)));
        }
        tool.GenerateNormals();
        return tool.Commit();
    }

    /// <summary>What the other screen says, thirty times a second.</summary>
    public void MoveTo(Vector3 at, float yaw, float pitch)
    {
        if (at.DistanceTo(_goal) > 25)
            GlobalPosition = _last = at; // came back to life
        (_goal, _yaw, _pitch) = (at, yaw, pitch);
    }

    /// <summary>In the colours of another class.</summary>
    public void Paint(ClassDef def)
    {
        _color = Match.ColorOf(def.Modes[def.ModeOrder[0]]);
        var (skin, pale) = ((StandardMaterial3D)_cell.MaterialOverride, _color.Lerp(Colors.White, 0.35f));
        (skin.AlbedoColor, skin.Emission) = (pale with { A = 0.36f }, pale * 0.25f);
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
        _nucleus.Transform = new Transform3D(look, look * Vector3.Forward * 0.6f);
    }
}
