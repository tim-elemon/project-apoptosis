using System;
using Apoptosis.Rules;
using Godot;
using B = Apoptosis.Rules.Tuning.Border;

namespace Apoptosis;

/// <summary>
/// The flesh around the screen, the user's drawing. It leans towards the colour of the class, darkens as the organ dies,
/// breathes, and flushes red with every hit. Its eye looks around; tongue and tentacles sway. The cell floats in its round window.
/// </summary>
public partial class Border : Control
{
    private static readonly Vector2 Canvas = new(1920, 1080);
    private static readonly Color Dying = Color.Color8(96, 70, 104), Hit = Color.Color8(255, 40, 48);
    private static readonly Vector2 Drawn = Vector2.One * 84 / Canvas; // how far the flesh reaches in, on average
    private static readonly Vector2 Eye = new(17, 808);
    private static readonly (double Above, string Name)[] Cells = [(0.999, "healthy"), (0.75, "slightlydamaged"), (0.5, "damaged"), (0.25, "hurt"), (0, "critical"), (-1, "dead")];

    private readonly Control _flesh = new() { Size = Canvas, PivotOffset = Canvas / 2, MouseFilter = MouseFilterEnum.Ignore };
    private readonly AtlasTexture _sway = new() { Region = new Rect2(0, 0, 128, 100) };
    private readonly Texture2D[] _cells = Array.ConvertAll(Cells, c => GD.Load<Texture2D>($"res://assets/ui/cell{c.Name}.png"));
    private TextureRect _iris = null!, _cell = null!;
    private Control _drawing = null!, _disc = null!;
    private Color _color = Colors.White;
    private double _hurt, _beat, _nextGaze, _now;
    private Vector2 _gaze;

    public Match Match { get; init; } = null!;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        AddChild(_flesh);
        _flesh.AddChild(_drawing = new Control { MouseFilter = MouseFilterEnum.Ignore });
        var parts = GD.Load<Texture2D>("res://assets/ui/border_parts.png");
        _sway.Atlas = parts;
        Ui.Picture(_drawing, new Rect2(0, 0, 960, 1080), GD.Load<Texture2D>("res://assets/ui/border_still.png"));
        Ui.Picture(_drawing, new Rect2(960, 0, 960, 1080), GD.Load<Texture2D>("res://assets/ui/borderright.png"));
        Ui.Picture(_drawing, new Rect2(140, 902, 128, 100), _sway);
        _iris = Ui.Picture(_drawing, new Rect2(Eye, 34, 34), new AtlasTexture { Atlas = parts, Region = new Rect2(0, 416, 34, 34) });
        var size = 0.165f * Canvas.Y;
        _cell = Ui.Picture(_flesh, new Rect2(1706 - size / 2, 133 - size / 2, size, size), _cells[0]);
        var disc = 0.082f * Canvas.Y;
        _flesh.AddChild(_disc = new UltimateDisc { Match = Match, Position = new Vector2(121, 916) - Vector2.One * disc / 2, Size = Vector2.One * disc, PivotOffset = Vector2.One * disc / 2 });
        Match.Bitten += (_, _) => _hurt = 1;
    }

    public override void _Process(double delta)
    {
        var dt = (float)delta;
        _now += delta;
        var me = Match.Me;
        var target = Colors.White;
        if (me != null)
            target = target.Lerp(Match.ColorOf(me.Mode), (float)B.ClassTint);
        var sick = Match.Board.Phase == Phase.Testing ? 0 : 1 - Match.Board.Organ / Math.Max(1, Match.Board.OrganMax);
        target = target.Lerp(Dying, (float)sick * 0.75f);
        _color = _color.Lerp(target, Math.Min(1, dt * 3));
        _hurt = Math.Max(0, _hurt - delta / 0.6);
        _drawing.Modulate = _color.Lerp(Hit, (float)_hurt * 0.85f);
        _drawing.Visible = B.Show > 0;

        // It fills the screen or grows past it, never smaller. Faster breaths in a dying organ; it tightens when you are hit.
        _beat += delta * (1.1 + 2.2 * sick);
        var much = Tuning.Feel.Squirm;
        var rest = (Vector2.One / 2 - Drawn * (float)B.Show) / (Vector2.One / 2 - Drawn);
        var scale = rest + new Vector2((float)((0.004 + Math.Sin(_beat) * 0.004 + (1 - _hurt) * 0.012) * much), (float)((0.007 + Math.Sin(_beat * 0.8 + 1) * 0.007 + (1 - _hurt) * 0.018) * much));
        _flesh.Scale = Size / Canvas * scale;
        _flesh.Position = Size / 2 - Canvas / 2;

        var frame = (int)(_now * B.SwaySpeed) % 16;
        _sway.Region = new Rect2(frame % 4 * 132, frame / 4 * 104, 128, 100);
        // The eye darts to something, rests on it, and darts on.
        if (_now > _nextGaze)
        {
            _gaze = new Vector2(6, 0).Rotated(GD.Randf() * Mathf.Tau) * new Vector2(1, 5 / 6f) * GD.Randf();
            _nextGaze = _now + B.GazeRest * (0.4 + GD.Randf() * 1.2);
        }
        _iris.Position = _iris.Position.Lerp(Eye + _gaze, Math.Min(1, dt * 16));

        // The windows keep both round however wide the screen is.
        var round = Size.Y / Canvas.Y / (Size.X / Canvas.X) * scale.Y / scale.X;
        _disc.Scale = new Vector2(round, 1);
        _cell.Visible = me is { Hp: > 0 } && !Match.Over;
        if (me == null)
            return;
        var health = (float)(me.Share);
        _cell.Texture = _cells[Array.FindIndex(Cells, c => health >= c.Above && (c.Above != 0 || health > 0) && (c.Above is 0.999 or 0 or -1 || health > c.Above))];
        var pulse = health <= 0.25f ? 1 + Mathf.Sin((float)_now * 10) * 0.08f : 1;
        // The worse it feels, the more it writhes.
        Ui.Squirm(_cell, 0.96f * pulse * round, pulse, 1, 1 + (1 - health) * 1.2f);
    }
}
