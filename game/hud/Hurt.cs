using System;
using Apoptosis.Rules;
using Godot;
using T = Apoptosis.Rules.Tuning.Hurt;

namespace Apoptosis;

/// <summary>
/// What being hurt looks like: a red flash, and the edge flares where the hit came from. Nearly dead, the flesh closes in
/// and beats with your heart.
/// </summary>
public partial class Hurt : Control
{
    private const double Fade = 0.55, FullFade = 0.2; // seconds until a flash is gone from the edge, and from the whole screen
    private const double BigHit = 22;

    public Match Match { get; init; } = null!;

    private readonly ShaderMaterial _from = new() { Shader = GD.Load<Shader>("res://game/hud/hurt_edge.gdshader") };
    private readonly ColorRect _whole = new() { Color = Color.Color8(224, 16, 30), MouseFilter = MouseFilterEnum.Ignore };
    private TextureRect _dying = null!, _flash = null!, _flare = null!;
    private double _hurt, _full, _fullAt = -1, _now, _close, _beat;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        TextureRect Edge(Color color)
        {
            var edge = Ui.Picture(this, new Rect2(), GD.Load<Texture2D>("res://assets/textures/hurt_vignette.png"));
            edge.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            edge.Modulate = color with { A = 0 };
            return edge;
        }
        (_dying, _flash, _flare) = (Edge(Color.Color8(150, 16, 34)), Edge(Color.Color8(255, 40, 52)), Edge(Color.Color8(255, 62, 40)));
        _flare.Material = _from;
        _whole.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_whole);
        Match.Bitten += OnBitten;
    }

    private void OnBitten(double amount, Vector3 from)
    {
        var strength = Math.Clamp(amount / BigHit, 0.45, 1);
        _hurt = Math.Max(_hurt, strength);
        if (_now - _fullAt >= T.Apart)
            (_full, _fullAt) = (strength, _now);
        // The top of the screen is ahead of you, the bottom behind.
        var eyes = GetViewport().GetCamera3D().GlobalTransform;
        var to = eyes.Basis.Inverse() * (from - eyes.Origin);
        var flat = new Vector2(to.X, to.Z);
        _from.SetShaderParameter("side", flat.Length() > 0.1f ? flat.Normalized() : Vector2.Zero);
    }

    public override void _Process(double delta)
    {
        _now += delta;
        _hurt = Math.Max(0, _hurt - delta / Fade);
        _full = Math.Max(0, _full - delta / FullFade);
        Show(_flash, 0.9 * _hurt * T.Flash);
        Show(_flare, Math.Min(1, 1.3 * _hurt) * T.Flash);
        Show(_whole, T.Full * _full * T.Flash);

        var share = (Match.Me?.Hp ?? Fighter.MaxHp) / Fighter.MaxHp;
        // 0 at the threshold, 1 at death's door. A dead player watches with a clear view.
        var target = share > 0 && share < T.Low ? 0.35 + 0.65 * (1 - share / T.Low) : 0;
        _close += (target - _close) * Math.Min(1, delta * 5);
        if (_close < 0.01)
        {
            Show(_dying, 0);
            _beat = 0;
            return;
        }
        _beat += delta * (62 + 58 * _close) / 60;
        if (_beat >= 1 && target > 0)
        {
            _beat %= 1;
            Sfx.Play("pulse", (0.45 + 0.35 * _close) * T.Heartbeat);
        }
        // Two soft pushes a beat, in time with the sound.
        var push = Math.Exp(-_beat * 9) + 0.6 * Math.Exp(-Math.Abs(_beat - 0.25) * 14);
        Show(_dying, Math.Min(1, 0.75 * _close + 0.22 * push) * T.Edge);
        _dying.PivotOffset = Size / 2;
        _dying.Scale = Vector2.One * (float)(1.16 - 0.1 * _close - 0.05 * push);
    }

    private static void Show(CanvasItem what, double alpha)
    {
        what.Modulate = what.Modulate with { A = (float)alpha };
        what.Visible = alpha > 0.001;
    }
}
