using System;
using System.Linq;
using Apoptosis.Rules;
using Godot;

namespace Apoptosis;

/// <summary>The ultimate, between the teeth of the border: a disc that fills from below while it recovers.</summary>
public partial class UltimateDisc : Control
{
    public Match Match { get; init; } = null!;

    private Label _count = null!;
    private Panel _key = null!;
    private double _started, _readyAt;
    private bool _wasReady = true, _ready, _golden;
    private float _share;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        _count = Ui.Label(this, new Rect2(0, 0, Size.X, Size.Y), 32, Ui.Text);
        Ui.Outline(_count, 5);
        var key = _key = Ui.Panel(this, new Rect2(Size.X / 2 - 13, -19, 26, 22), Ui.Box(Ui.Gold, 7));
        Ui.Label(key, new Rect2(0, 0, 26, 22), 13, Ui.Ink, "Q");
    }

    public override void _Process(double delta)
    {
        var me = Match.Me;
        Visible = me is { Hp: > 0, Ultimate: not "" } && !Match.Over && Match.Board.Phase != Phase.Adaptation;
        if (!Visible)
            return;
        // The border shrinks with the window, the letter must not.
        (_key.PivotOffset, _key.Scale) = (new Vector2(13, 22), Vector2.One * Math.Max(1, 1080f / GetWindow().Size.Y));
        var now = Match.Now;
        if (me!.UltReadyAt != _readyAt)
            (_started, _readyAt) = (now, me.UltReadyAt);
        var full = Match.ChipStates.ContainsKey("swallow");
        var lasts = me.UltUntil - now;
        _ready = full || now >= _readyAt;
        _golden = lasts > 0 || full;
        _share = _ready ? 1 : (float)Math.Clamp((now - _started) / (_readyAt - _started), 0, 1);
        _count.Text = lasts > 0 ? $"{Math.Ceiling(lasts)}" : full ? "SPIT" : _ready ? "" : $"{Math.Ceiling(_readyAt - now)}";
        if (_ready && !_wasReady)
            Sfx.Play("chime", 0.25);
        _wasReady = _ready;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (Match.Me is not { } me)
            return;
        var (middle, radius) = (Size / 2, Size.X / 2);
        var tint = Match.ColorOf(me.Class.Modes[me.Class.ModeOrder[0]]);
        var color = _golden ? Ui.Gold : tint.Lerp(Ui.Ink, _ready ? 0.25f : 0.55f);
        DrawCircle(middle, radius, _share < 1 ? Ui.Glass : color, antialiased: true);
        if (_share is > 0.01f and < 1)
        {
            // The part of the circle below the line.
            var half = MathF.Acos(1 - 2 * _share);
            DrawColoredPolygon([.. Enumerable.Range(0, 33).Select(i => middle + Vector2.Down.Rotated(-half + i / 32f * 2 * half) * radius)], color);
        }
        DrawArc(middle, radius + 1.5f, 0, Mathf.Tau, 64, _ready || _golden ? Ui.Gold : Ui.FleshBorder, 3, true);
    }
}
