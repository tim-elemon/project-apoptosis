using System;
using Apoptosis.Rules;
using Godot;

namespace Apoptosis;

/// <summary>The drawn cartridge belt: eleven bullets and no numbers. It refills from the bottom while reloading.</summary>
public partial class Belt : Control
{
    private const float Bottom = 0.7617f;
    private static readonly float[] Tops = [0.7076f, 0.6643f, 0.6264f, 0.583f, 0.5415f, 0.491f, 0.444f, 0.3935f, 0.3448f, 0.2798f, 0.2166f]; // where the n-th bullet ends

    public Match Match { get; init; } = null!;

    private readonly Texture2D _empty = GD.Load<Texture2D>("res://assets/ui/ammocounter_empty.png"), _bullets = GD.Load<Texture2D>("res://assets/ui/ammocounter_bullets.png");
    private int _shown;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        PivotOffset = new Vector2(0, 0);
    }

    public override void _Process(double delta)
    {
        if (Match.Me is not { } me)
            return;
        var share = me.ReloadUntil > 0
            ? Math.Clamp((Match.Now - me.ReloadStart) / Math.Max(0.1, me.ReloadUntil - me.ReloadStart), 0, 1)
            : me.Ammo / (double)me.Mode.MagSize;
        var shown = me.ReloadUntil > 0 ? (int)(share * Tops.Length) : (int)Math.Ceiling(share * Tops.Length - 1e-4);
        if (shown != _shown)
            QueueRedraw();
        _shown = shown;
        var now = Time.GetTicksMsec() / 1000f;
        var sway = (float)Tuning.Feel.Squirm;
        OffsetTransform(Mathf.Sin(now * 1.4f) * 0.015f * sway * Size.X);
        Scale = Vector2.One * (1 + Mathf.Sin(now * 2.2f) * 0.012f * sway);
    }

    private float? _home;

    private void OffsetTransform(float x)
    {
        _home ??= Position.X;
        Position = new Vector2(_home.Value - x, Position.Y);
    }

    public void Moved() => _home = null;

    public override void _Draw()
    {
        DrawTextureRect(_empty, new Rect2(Vector2.Zero, Size), false);
        if (_shown == 0)
            return;
        var (top, tall) = (Tops[_shown - 1], Bottom - Tops[_shown - 1]);
        var image = _bullets.GetSize();
        DrawTextureRectRegion(_bullets, new Rect2(0, top * Size.Y, Size.X, tall * Size.Y), new Rect2(0, top * image.Y, image.X, tall * image.Y));
    }
}
