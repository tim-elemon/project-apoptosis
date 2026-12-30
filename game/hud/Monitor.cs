using System;
using Apoptosis.Rules;
using Godot;

namespace Apoptosis;

/// <summary>
/// The patient's heart trace, which is also the organ's health: it only reaches as far as there is health left and lies
/// flat beyond. A failing organ beats faster.
/// </summary>
public partial class Monitor : Control
{
    private const float Peak = 0.4f; // where in the drawn beat the spike is
    private const float Line = 0.7f; // height of the flat line in the drawing
    private const float Tile = 64, Tall = 40, Readout = 74;
    private static readonly Color Lost = Color.Color8(255, 78, 88);

    public Match Match { get; init; } = null!;
    public Patients.Condition Condition { get; private set; }
    public double Beat { get; private set; } // counts heartbeats
    public Color Shade { get; private set; }
    public string Said { get; private set; } = ""; // by the doctors

    private readonly Texture2D _beatImage = GD.Load<Texture2D>("res://assets/ui/trace_beat.png");
    private readonly StyleBoxFlat _screen = Ui.Box(Color.Color8(30, 12, 18, 230), 8, Ui.Ink with { A = 0.7f }, 1), _alive = Ui.Box(Colors.White, 8);
    private Label _left = null!, _bpm = null!, _unit = null!;
    private double _share = 1, _shown = 1, _pulse = 72, _flash, _jolt, _silent;
    private Doctors _doctors = new();

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        _left = Ui.Label(this, new Rect2(9, 2, 80, 16), 13, Ui.Text, align: HorizontalAlignment.Left);
        _bpm = Ui.Label(this, new Rect2(Size.X - Readout, 0, Readout, 28), 26, Ui.Text, "72");
        _unit = Ui.Label(this, new Rect2(Size.X - Readout, 25, Readout, 14), 11, Ui.Text, "BPM");
    }

    public override void _Process(double delta)
    {
        var board = Match.Board;
        if (board.Phase == Phase.Testing || Match.Over)
        {
            (_doctors, _jolt, Said) = (new Doctors(), 0, "");
            return;
        }
        var before = _share;
        _share = Math.Clamp(board.Organ / Math.Max(1, board.OrganMax), 0, 1);
        (_pulse, var wanted) = Patients.Vitals(_share);
        // Regeneration around a threshold must not ring the alarm again and again: getting better takes a little more.
        if (_share > before && Patients.Vitals(_share - 0.05).Condition == Condition)
            wanted = Condition;
        if (_share < before)
        {
            _flash = 1;
            if (wanted != Condition && wanted == Patients.Condition.Critical && board.Phase == Phase.Wave)
                Sfx.Play("alarm", 0.85 * Tuning.Patient.Alarm);
        }
        Condition = wanted;
        Shade = Condition switch
        {
            Patients.Condition.Stable => Color.Color8(150, 236, 178),
            Patients.Condition.Unstable => Color.Color8(255, 206, 120),
            Patients.Condition.Critical => Color.Color8(255, 116, 116),
            _ => Lost,
        };
        _shown += (_share - _shown) * Math.Min(1, delta * 14);
        _flash = Math.Max(0, _flash - delta / 0.35);

        var fighting = board.Phase == Phase.Wave;
        if (_doctors.Step(delta, fighting && Condition == Patients.Condition.Arrest, fighting) is { } cue)
        {
            if (cue == Doctors.Cue.Charge)
                Sfx.Play("charge", 0.8 * Tuning.Patient.Doctors);
            if (cue == Doctors.Cue.Shock)
            {
                Sfx.Play("shock", 1.3 * Tuning.Patient.Doctors);
                _jolt = 1;
            }
            if (_doctors.Line(cue) is { } line && Tuning.Patient.Captions)
                (Said, _silent) = ($"“{line}”", 1.9);
        }
        _silent -= delta;
        if (_silent <= 0)
            Said = "";
        _jolt = Math.Max(0, _jolt - delta / 0.9);

        var was = Beat;
        Beat += delta * _pulse / 60;
        if (Math.Floor(Beat - Peak) > Math.Floor(was - Peak))
        {
            _bpm.Text = $"{Math.Round(_pulse + Math.Sin(Beat * 0.9) * 2)}";
            if (_jolt == 0) // a shock stops the heart for a moment
                Sfx.Play("beep", (0.1 + 0.4 * (1 - _share)) * Tuning.Patient.Monitor);
        }
        _left.Text = $"{Math.Ceiling(_share * 100)}%";
        _bpm.AddThemeColorOverride("font_color", Shade);
        _unit.AddThemeColorOverride("font_color", Shade);
        QueueRedraw();
    }

    public override void _Draw()
    {
        var wide = Size.X - Readout;
        DrawStyleBox(_screen, new Rect2(0, 0, wide, Tall));
        DrawRect(new Rect2(0, Tall * Line - 1, wide, 2), Lost with { A = 0.55f });
        var edge = (float)(wide * _shown);
        if (edge < 1)
            return;
        _alive.BgColor = Shade.Lerp(Colors.White, (float)_flash) with { A = Mathf.Lerp(0.22f, 0.9f, (float)_flash) };
        DrawStyleBox(_alive, new Rect2(0, 0, edge, Tall));
        // A shock makes the trace jump, from its flat line and cut off at the frame.
        var tall = Tall * (1 + 1.6f * (float)_jolt);
        var above = (tall - Tall) * Line / tall * _beatImage.GetHeight();
        // The newest beat comes in at the end of what is left.
        var per = _beatImage.GetSize() / new Vector2(Tile, Tall);
        for (var x = -(float)Mathf.PosMod(Beat - edge / Tile, 1) * Tile; x < edge; x += Tile)
        {
            var (from, to) = (Math.Max(x, 0), Math.Min(x + Tile, edge));
            if (to > from)
                DrawTextureRectRegion(_beatImage, new Rect2(from, 0, to - from, Tall), new Rect2((from - x) * per.X, above, (to - from) * per.X, _beatImage.GetHeight() * Tall / tall), Shade);
        }
    }
}
