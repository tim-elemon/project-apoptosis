using System;
using Godot;

namespace Apoptosis;

/// <summary>What a trap, patch, turret or hunter cell looks like. Gone as soon as the zone is.</summary>
public partial class ZoneLook : Node3D
{
    private static readonly Color Gold = Color.Color8(246, 226, 150), Blue = Color.Color8(110, 190, 255), Green = Color.Color8(120, 226, 130), Cyan = Color.Color8(96, 220, 232), Acid = Color.Color8(196, 226, 62),
        Hunter = Color.Color8(255, 170, 70), Antigen = Color.Color8(150, 236, 120);
    private const int Spokes = 14, Circles = 4;

    private Match _match = null!;
    private Zone _zone = null!;
    private MeshInstance3D? _skin;
    private double _age, _drip;
    private Vector3 _last;
    private float _turn;

    public static ZoneLook Create(Match match, Zone zone) => new() { Name = zone.Kind, _match = match, _zone = zone, Position = zone.At, _last = zone.At, _turn = GD.Randf() * 6 };

    public override void _Ready()
    {
        if (_zone.Kind is not ("NETosisTrap" or "MucusTrap" or "TissueGraft" or "LigandBeacon"))
            return;
        AddChild(_skin = Fx.Skin(Tint() with { A = 0.65f }));
        _skin.Scale = Vector3.One * 0.01f;
    }

    private Color Tint() => _zone.Kind switch
    {
        "NETosisTrap" => _zone.Acid ? Acid : Gold,
        "MucusTrap" => Cyan,
        "TissueGraft" => Green,
        "AntibodySpike" or "PlasmaTurret" => Blue,
        "HunterCell" => Hunter,
        "Antigen" => Antigen,
        _ => Gold,
    };

    // That many drops a second, from anywhere in it.
    private void Drip(double dt, float rate, float size, float speed, float fall, float shortest, float longest, float within)
    {
        for (_drip += dt * rate; _drip >= 1; _drip--)
        {
            var way = new Vector3(GD.Randf() - 0.5f, GD.Randf() - 0.5f, GD.Randf() - 0.5f).Normalized();
            Fx.Drop(GlobalPosition + way * within * MathF.Cbrt(GD.Randf()), way * speed * GD.Randf(), Tint(), size, (float)GD.RandRange(shortest, longest), fall);
        }
    }

    // A tail behind what moves.
    private void Tail(float width)
    {
        if (GlobalPosition.DistanceTo(_last) < 0.05f)
            return;
        Fx.Tracer(_last, GlobalPosition, Tint(), width / 2.4f, 0.28f);
    }

    public override void _Process(double delta)
    {
        if (!_match.Zones.Contains(_zone))
        {
            QueueFree();
            return;
        }
        _age += delta;
        // The host tells twenty times a second where a hunter is.
        Position = Position.Lerp(_zone.At, 1 - MathF.Exp(-(float)delta * 18));
        var (at, radius, tint) = (GlobalPosition, (float)_zone.Radius, Tint());
        var open = Fx.Open(_age, _zone.Until - _match.Now);
        if (_skin != null)
        {
            _skin.Scale = _skin.Scale.Lerp(Vector3.One * Math.Max(0.01f, radius * 2), 1 - MathF.Exp(-(float)delta * 12));
            _skin.SetInstanceShaderParameter("color", Fx.Numbers(tint with { A = 0.65f }));
        }
        switch (_zone.Kind)
        {
            case "NETosisTrap":
                Fx.Knot(at, radius, 16, tint, 1, _zone.No, open, true);
                if (_zone.Acid)
                    Drip(delta, 26, 1.5f, 2, 16, 0.5f, 1, radius);
                break;
            case "MucusTrap":
                Fx.Knot(at, radius, 9, tint, 1.3f, _zone.No, open);
                Drip(delta, 16, 1.8f, 1, 4, 0.8f, 1.4f, radius);
                break;
            case "TissueGraft" or "LigandBeacon": // thin, so that it never blocks the view of those inside
                Fx.Knot(at, 2.2f, 7, tint, 0.5f, _zone.No, open);
                Drip(delta, radius * 2, 0.6f, 1, -7, 1, 1.6f, radius);
                break;
            case "AntibodySpike":
                Fx.Knot(at, 7, 9, tint, 1.1f, _zone.No, open);
                Fx.Piece("antibody", Basis.FromEuler(new Vector3(Mathf.Pi / 2, _turn, 0)), at, tint, 6 * Math.Max(0.05f, open));
                break;
            case "PlasmaTurret":
                Fx.Knot(at, 2, 9, tint, 0.5f, _zone.No, open);
                Drip(delta, 8, 0.8f, 5, 20, 0.25f, 0.45f, 0.5f);
                break;
            case "GreatNet":
                Net(at, radius, open);
                break;
            default: // a hunter cell, or an antigen to pick up
                var size = _zone.Kind == "Antigen" ? 2.4f : 1.8f;
                Fx.Piece("chunk", Basis.FromEuler(new Vector3(_turn, (float)_age * 2, 0)), at, tint, size);
                Fx.Knot(at, 1.8f, 5, tint, 0.35f, _zone.No, open);
                Drip(delta, 14, 0.8f, 5, 20, 0.25f, 0.45f, 0.4f);
                Tail(1.2f);
                break;
        }
        _last = at;
    }

    // A spider's web draped over the floor, which moves, so its knots are laid on it again: a few each frame, for a ray costs time.
    private readonly Vector3[] _knots = new Vector3[Spokes * Circles];
    private int _next;

    private void Net(Vector3 at, float radius, float open)
    {
        var many = _age == 0 || _next < _knots.Length ? _knots.Length : 8;
        for (var n = 0; n < many; n++, _next++)
        {
            var i = _next % _knots.Length;
            var angle = i % Spokes * Mathf.Tau / Spokes;
            var knot = at + new Vector3(MathF.Cos(angle), 0, MathF.Sin(angle)) * radius * (0.25f + 0.75f * (i / Spokes + 1) / Circles);
            _knots[i] = _match.Cast(knot + Vector3.Up * 14, Vector3.Down * 60, false) is { } floor ? floor.At + Vector3.Up * 0.3f : knot;
        }
        for (var i = 0; i < _knots.Length; i++)
        {
            var beside = _knots[i % Spokes == Spokes - 1 ? i - Spokes + 1 : i + 1];
            Line(_knots[i], beside, open);
            if (i + Spokes < _knots.Length)
                Line(_knots[i], _knots[i + Spokes], open);
        }
    }

    private static void Line(Vector3 from, Vector3 to, float open) => Fx.Strand(from, from.Lerp(to, 1 / 3f), from.Lerp(to, 2 / 3f), to, Gold, 0.7f * open);
}
