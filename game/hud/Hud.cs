using System;
using System.Collections.Generic;
using System.Linq;
using Apoptosis.Rules;
using Godot;

namespace Apoptosis;

/// <summary>Everything on the screen during a match. Its measures are Roblox's pixels; it shrinks in a small window and never grows.</summary>
public partial class Hud : CanvasLayer
{
    private static readonly Color Kill = Color.Color8(255, 72, 64);

    public Match Match { get; init; } = null!;
    public Player Player { get; init; } = null!;

    private readonly Control _all = new() { MouseFilter = Control.MouseFilterEnum.Ignore };
    private readonly Texture2D _ready = GD.Load<Texture2D>("res://assets/ui/abilityready.png"), _down = GD.Load<Texture2D>("res://assets/ui/abilitydown.png");
    private readonly List<TextureRect> _slots = [];
    private readonly List<Panel> _dashes = [];
    private ColorRect _blur = null!, _shade = null!;
    private Panel _pill = null!, _badge = null!, _alert = null!, _dot = null!, _death = null!, _end = null!;
    private Label _title = null!, _count = null!, _alertText = null!, _caption = null!, _marker = null!, _cooldown = null!, _deathTimer = null!, _watching = null!, _endTitle = null!, _endText = null!;
    private Control _ability = null!, _hotbar = null!, _marks = null!, _scope = null!, _hold = null!, _held = null!;
    private Panel _rally = null!;
    private Label _rallyText = null!, _cue = null!, _abilityName = null!;
    private Cards _cards = null!;
    private ChipRow _chips = null!;
    private double _cueUntil;
    private string _built = "", _marked = "";
    private TextureRect _opening = null!;
    private Monitor _monitor = null!;
    private Belt _belt = null!;
    private Button _switch = null!;
    private double _markerUntil, _now;
    private bool _free, _over;
    private Phase _phase;

    public override void _Ready()
    {
        Layer = 1;
        // Behind the end card the arena blurs; the drawn border stays sharp and only gets darker.
        AddChild(_blur = new ColorRect { Material = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/hud/blur.gdshader") }, Visible = false });
        _blur.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(new Border { Match = Match });
        AddChild(new Hurt { Match = Match });
        AddChild(_shade = new ColorRect { Color = Color.Color8(16, 8, 12, 128), MouseFilter = Control.MouseFilterEnum.Ignore });
        _shade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_all);

        _pill = Ui.Plate(_all, new Rect2(0, 0, 440, 84), 16);
        _title = Ui.Label(_pill, new Rect2(18, 7, 292, 22), 15, Ui.Text, align: HorizontalAlignment.Left);
        _badge = Ui.Panel(_pill, new Rect2(316, 8, 108, 20), Ui.Box(Ui.Danger, 10));
        _count = Ui.Label(_badge, new Rect2(0, 0, 108, 20), 11, Ui.Text);
        _pill.AddChild(_monitor = new Monitor { Match = Match, Position = new Vector2(18, 34), Size = new Vector2(404, 40) });
        _alert = Ui.Plate(_all, new Rect2(0, 0, 330, 36), 14, Ui.Danger, drops: false);
        _alertText = Ui.Label(_alert, new Rect2(0, 0, 330, 36), 21, Ui.Text);
        _caption = Ui.Label(_all, new Rect2(0, 0, 520, 22), 15, Color.Color8(214, 240, 246));
        Ui.Outline(_caption);

        _all.AddChild(_ability = new Control { Size = new Vector2(156, 156), MouseFilter = Control.MouseFilterEnum.Ignore });
        _opening = Ui.Picture(_ability, new Rect2(0, 0, 156, 156), _ready);
        var key = Ui.Panel(_ability, new Rect2(57, 11, 26, 22), Ui.Box(Ui.Gold, 7));
        Ui.Label(key, new Rect2(0, 0, 26, 22), 13, Ui.Ink, "F");
        _abilityName = Ui.Label(_ability, new Rect2(-14, 138, 168, 16), 11, Ui.Text);
        Ui.Outline(_abilityName);
        _all.AddChild(_marks = new Control { MouseFilter = Control.MouseFilterEnum.Ignore });
        _all.AddChild(_chips = new ChipRow { Match = Match });
        _cooldown = Ui.Label(_ability, new Rect2(36, 62, 68, 26), 20, Ui.Text);
        Ui.Outline(_cooldown, 4);

        _all.AddChild(_hotbar = new Control { MouseFilter = Control.MouseFilterEnum.Ignore });
        _all.AddChild(_belt = new Belt { Match = Match, Size = new Vector2(148, 270) });

        _all.AddChild(_scope = new Scope { Size = Vector2.One * 300, MouseFilter = Control.MouseFilterEnum.Ignore });
        _hold = Ui.Panel(_all, new Rect2(0, 0, 64, 6), Ui.Box(Ui.Ink with { A = 0.7f }, 3));
        _held = Ui.Panel(_hold, new Rect2(0, 0, 64, 6), Ui.Box(Ui.Accent, 3));
        _cue = Ui.Label(_all, new Rect2(0, 0, 360, 20), 15, Ui.Text);
        Ui.Outline(_cue);
        _rally = Ui.Plate(_all, new Rect2(0, 0, 220, 24), 12, Ui.Gold, drops: false);
        _rallyText = Ui.Label(_rally, new Rect2(0, 0, 220, 24), 11, Ui.Gold);
        _dot = Ui.Panel(_all, new Rect2(0, 0, 4, 4), Ui.Box(Ui.Text, 2, Ui.Ink with { A = 0.65f }, 1));
        var dashes = (int)Tuning.Movement.Dashes;
        for (var i = 0; i < dashes; i++)
            _dashes.Add(Ui.Panel(_dot, new Rect2(2 + (i - (dashes - 1) / 2f) * 12 - 3, 19, 6, 6), Ui.Box(Ui.Gold, 3)));
        _marker = Ui.Label(_all, new Rect2(0, 0, 44, 44), 26, Ui.Text, "×");
        _marker.Visible = false;

        _death = Ui.Plate(_all, new Rect2(0, 0, 420, 146), 18, Ui.Danger);
        Ui.Label(_death, new Rect2(12, 12, 396, 34), 26, Ui.Danger, "LEUKOCYTE LYSED");
        _deathTimer = Ui.Label(_death, new Rect2(12, 46, 396, 28), 20, Ui.Gold);
        _watching = Ui.Label(_death, new Rect2(12, 80, 396, 22), 13, Ui.Text);
        _switch = Ui.Button(_death, new Rect2(100, 108, 220, 26), "[A / D] SWITCH SPECTATE", 11, () => Player.Switch(1));
        _switch.AddThemeColorOverride("font_color", Ui.Muted);
        _switch.AddThemeStyleboxOverride("normal", Ui.Box(Ui.FleshShadow, 13));
        _switch.FocusMode = Control.FocusModeEnum.None;

        _end = Ui.Plate(_all, new Rect2(0, 0, 490, 214), 18, Ui.Gold);
        _endTitle = Ui.Label(_end, new Rect2(18, 22, 454, 60), 25, Ui.Text);
        _endText = Ui.Label(_end, new Rect2(20, 86, 450, 46), 15, Ui.Muted);
        _endText.AddThemeFontOverride("font", Ui.Body);
        Ui.Button(_end, new Rect2(135, 146, 220, 44), "PLAY AGAIN", 16, Match.Again); // shortcut: RETURN TO LOBBY once there is one

        _all.AddChild(_cards = new Cards { Match = Match, Size = new Vector2(740, 400) });
        Match.Cued += text => (_cue.Text, _cueUntil) = (text, _now + 1.15);
        Match.Landed += OnLanded;
        Match.OrganHurt += () => Sfx.Play("organ_" + Match.Arena.StageId, 0.7);
        GetViewport().SizeChanged += Arrange;
        Arrange();
    }

    public override void _ExitTree() => GetViewport().SizeChanged -= Arrange;

    // A tile for each kind of ammo, the chosen one larger.
    private void BuildSlots()
    {
        var me = Match.Me!;
        foreach (var old in _hotbar.GetChildren())
            old.QueueFree();
        _slots.Clear();
        _abilityName.Text = me.Class.Ability.Name.ToUpperInvariant();
        for (var i = 0; i < me.Class.ModeOrder.Length; i++)
        {
            var mode = Classes.GetMode(me.Class.Id, me.Class.ModeOrder[i], me.Gun)!;
            var active = i == me.Slot;
            var (accent, size) = (Match.ColorOf(mode), active ? 104f : 90f);
            var slot = new Control { Position = new Vector2(i * 114 + (active ? 0 : 7), active ? 0 : 10), Size = Vector2.One * size, MouseFilter = Control.MouseFilterEnum.Ignore };
            _hotbar.AddChild(slot);
            Ui.Panel(slot, new Rect2(size * 0.12f, size * 0.12f, size * 0.76f, size * 0.76f),
                active ? Ui.Box(Color.Color8(36, 20, 28, 230), 10, accent with { A = 0.82f }, 2) : Ui.Box(Ui.Glass with { A = 0.76f }, 10));
            _slots.Add(Ui.Picture(slot, new Rect2(0, 0, size, size), GD.Load<Texture2D>(active ? "res://assets/ui/hud_slot_selected.png" : "res://assets/ui/hud_slot.png")));
            var key = Ui.Panel(slot, new Rect2(size / 2 - 10, size * 0.2f, 20, 17), Ui.Box(active ? accent : Color.Color8(48, 28, 36), 6));
            Ui.Label(key, new Rect2(0, 0, 20, 17), 10, active ? Ui.Ink : Ui.Text, $"{i + 1}");
            Ui.Label(slot, new Rect2(size * 0.14f, size * 0.58f - 12, size * 0.72f, 24), active ? 11 : 10, active ? Ui.Text : Ui.Muted, mode.Label.ToUpperInvariant());
        }
        _hotbar.Size = new Vector2(me.Class.ModeOrder.Length * 114 - 10, 108);
        Arrange();
    }

    // Three places for the species Clonal Strike will hit, or four.
    private void BuildMarks()
    {
        var me = Match.Me!;
        foreach (var old in _marks.GetChildren())
            old.QueueFree();
        var x = 0f;
        for (var i = 0; me.Class.Id == "BCell" && i < Tuning.Perks.Marks + (me.Owned.Contains("isotype_switch") ? 1 : 0); i++)
        {
            var name = i < me.Marks.Length ? Enemies.All[me.Marks[i]].Label : "";
            var wide = Math.Max(44, Ui.Title.GetStringSize(name, fontSize: 9).X + 10);
            var slot = Ui.Panel(_marks, new Rect2(x, 0, wide, 18), Ui.Box((name != "" ? Ui.Accent : Ui.Ink) with { A = name != "" ? 0.9f : 0.45f }, 9, Ui.Accent with { A = name != "" ? 0.9f : 0.4f }, 1));
            Ui.Label(slot, new Rect2(0, 0, wide, 18), 10, Ui.Ink, name);
            x += wide + 4;
        }
    }

    private void Arrange()
    {
        var window = GetViewport().GetVisibleRect().Size;
        var scale = Math.Clamp(Math.Min(window.X / 1000, window.Y / 530), 0.4f, 1);
        _all.Scale = Vector2.One * scale;
        var size = window / scale;
        _all.Size = size;
        var edge = MathF.Round(Math.Max(window.Y, 530) * 0.055f * (float)Tuning.Border.Show); // out of the drawn flesh
        var middle = size.X / 2;
        _pill.Position = new Vector2(middle - 220, 18 + edge);
        _alert.Position = new Vector2(middle - 165, 108 + edge);
        _caption.Position = new Vector2(middle - 260, 146 + edge);
        // Past the face in the border, or as close to it as the tiles in the middle allow.
        _ability.Position = new Vector2(Math.Max(22 + edge, Math.Min(size.X * 0.137f, middle - 336)), size.Y - 174 - edge);
        _marks.Position = _ability.Position + new Vector2(158, -18);
        _chips.Position = _ability.Position + new Vector2(4, -74);
        _scope.Position = size / 2 - Vector2.One * 150;
        _hold.Position = size / 2 + new Vector2(-32, 34);
        _cue.Position = size / 2 + new Vector2(-180, 66);
        _rally.Position = new Vector2(middle - 110, 172 + edge);
        _cards.Position = size / 2 - _cards.Size / 2;
        _hotbar.Position = new Vector2(middle - _hotbar.Size.X / 2, size.Y * 0.88f - 108);
        _belt.Position = new Vector2(size.X - 100 - edge, size.Y - 248 - edge);
        _belt.Moved();
        _dot.Position = size / 2 - Vector2.One * 2;
        _marker.Position = size / 2 - Vector2.One * 22;
        _death.Position = new Vector2(middle - 210, size.Y - 184);
        _end.Position = size / 2 - new Vector2(245, 107);
    }

    private void OnLanded(string how)
    {
        _markerUntil = _now + 0.14;
        var (color, size) = how switch { "weakpoint_kill" => (Kill, 36), "kill" => (Kill, 32), "weakpoint" => (Ui.Gold, 34), "heal" => (Ui.Health, 28), _ => (Ui.Text, 26) };
        _marker.AddThemeColorOverride("font_color", color);
        Ui.Resize(_marker, size);
        if (how.StartsWith("weakpoint"))
            Sfx.Play("weak", how == "weakpoint" ? 0.5 : 0.45);
        if (how.EndsWith("kill"))
            Sfx.Play("kill", how == "kill" ? 0.65 : 0.75);
        if (how == "hit")
            Sfx.Play("hit", 0.45);
        else if (how == "heal")
            Sfx.Play("hit", 0.35, 0.8);
    }

    public override void _Process(double delta)
    {
        _now += delta;
        if (Match.Me is not { } me)
            return;
        var board = Match.Board;
        var (dead, over) = (me.Hp <= 0, Match.Over);
        var build = $"{me.Class.Id} {me.Gun} {me.Slot}";
        if (build != _built)
        {
            _built = build;
            BuildSlots();
        }
        var marks = $"{me.Class.Id} {string.Join(',', me.Marks)} {me.Owned.Contains("isotype_switch")}";
        if (marks != _marked)
        {
            _marked = marks;
            BuildMarks();
        }
        if (board.Phase != _phase)
            PhaseChanged(board);
        _phase = board.Phase;
        var choosing = _cards.Open;
        if ((over || choosing) != _over)
            Player.Busy = _over = over || choosing;
        if ((dead || over || choosing) != _free) // the mouse belongs to the cards then
        {
            _free = dead || over || choosing;
            if (_free)
                Input.MouseMode = Input.MouseModeEnum.Visible;
            else
                Player.Take();
        }
        var fade = (float)Mathf.MoveToward(_shade.Modulate.A, over || choosing ? 1 : 0, delta / 0.16);
        _blur.Modulate = _shade.Modulate = Colors.White with { A = fade };

        _pill.Visible = !over && board.Phase != Phase.Testing;
        _ability.Visible = _hotbar.Visible = _belt.Visible = _dot.Visible = _marks.Visible = !dead && !over && !choosing;
        _chips.Visible = _ability.Visible && Tuning.Chips.Size > 0;
        _scope.Visible = _dot.Visible && Player.Scoped;
        _hold.Visible = _dot.Visible && Player.Holding > 0.1; // a tap never shows it
        _held.Size = new Vector2(64 * (float)Math.Min(1, (Player.Holding ?? 0) / Tuning.Perks.HoldTime), 6);
        _cue.Modulate = Colors.White with { A = 1 - (float)Math.Pow(Math.Clamp((_now - _cueUntil + 0.35) / 0.35, 0, 1), 2) };
        _cue.Visible = _now < _cueUntil;
        _rally.Visible = _dot.Visible && me.RallyUntil - Match.Now > 0.05;
        _rallyText.Text = $"RALLYING LIGANDS · {Math.Max(0, me.RallyUntil - Match.Now):0.0}s";
        _marker.Visible = _now < _markerUntil && !over;
        _death.Visible = dead && !over;
        _end.Visible = over;
        _blur.Visible = _shade.Visible = fade > 0;

        _title.Text = board.Phase == Phase.Waiting
            ? board.Wave == 0 ? "WAITING FOR THE SQUAD" : "SHIFTING ARENA"
            : board.Phase == Phase.Adaptation ? $"ADAPTATION · {board.Wave}/{board.Total}"
            : $"{Stages.GetById(Match.Arena.StageId).OrganName} · {Match.Level.Label} · {board.Wave}/{board.Total}".ToUpperInvariant();
        _count.Text = board.Phase is Phase.Waiting or Phase.Adaptation ? $"{board.Timer}s" : $"{board.Left}";
        var grave = _monitor.Condition is Patients.Condition.Critical or Patients.Condition.Arrest;
        _alert.Visible = grave && _pill.Visible;
        _caption.Text = _monitor.Said;
        _caption.Visible = _pill.Visible;
        _alertText.Text = _monitor.Condition == Patients.Condition.Arrest ? "CARDIAC ARREST" : "PATIENT CRITICAL";
        ((StyleBoxFlat)_pill.GetThemeStylebox("panel")).BorderColor = grave ? Ui.Danger : Ui.FleshBorder with { A = 0.82f };
        ((StyleBoxFlat)_alert.GetThemeStylebox("panel")).BgColor = Ui.Glass.Lerp(Ui.Danger, 0.35f + 0.5f * (float)Math.Exp(-Mathf.PosMod(_monitor.Beat - 0.4, 1) * 5)) with { A = 0.84f };

        var wait = Math.Max(0, me.AbilityReadyAt - Match.Now);
        // The Neutrophil's costs health instead of time.
        var cost = me.Class.Ability.HpCost + (me.Perks.Contains("recycle") ? Tuning.Perks.RecycleCost : 0);
        var pays = me.Class.Ability.HpCost > 0;
        var ready = pays ? CombatMath.CanPayAbilityHp(me.Hp, cost) : wait <= 0.05;
        _opening.Texture = ready ? _ready : _down;
        var pulse = ready ? 1 + Mathf.Sin((float)_now * 4.5f) * (pays ? 0.04f : 0.05f) : 1;
        Ui.Squirm(_opening, pulse, pulse * 0.8f, 2);
        var share = ready && me.Class.Id == "BCell";
        _cooldown.Text = pays ? $"-{cost}" : share ? $"{Math.Round(CombatMath.GetBCellAbilityFrac((int)me.Kills) * 100)}%" : ready ? "" : $"{Math.Ceiling(wait):0}";
        _cooldown.AddThemeColorOverride("font_color", pays ? ready ? Ui.Danger : Ui.Muted : share ? Ui.Accent : Ui.Text);
        for (var i = 0; i < _slots.Count; i++)
            Ui.Squirm(_slots[i], 0.96f, 1, 3 + i, 0.8f);
        for (var i = 0; i < _dashes.Count; i++)
            _dashes[i].Modulate = Colors.White with { A = Player.Body.Dashes >= i + 1 ? 0.9f : 0.25f };

        if (!dead)
            return;
        _deathTimer.Text = $"RECOVERY IN {Math.Ceiling(Math.Max(0, me.RespawnAt - Match.Now))}s";
        _watching.Text = Player.Watched == null ? "SPECTATING: ORGAN VIEW" : "SPECTATING: TEAMMATE";
        _switch.Visible = Match.Fighters.Values.Count(f => f.Hp > 0) > 1;
    }

    private void PhaseChanged(Board board)
    {
        var waiting = board.Phase is Phase.Waiting or Phase.Adaptation;
        _badge.AddThemeStyleboxOverride("panel", Ui.Box((board.Phase == Phase.Adaptation ? Ui.Gold : waiting ? Ui.Accent : Ui.Danger) with { A = 0.86f }, 10, Ui.Ink with { A = 0.75f }, 1));
        _count.AddThemeColorOverride("font_color", waiting ? Ui.Ink : Ui.Text);
        if (!Match.Over)
            return;
        var won = board.Phase == Phase.Victory;
        var organ = Stages.GetById(Match.Arena.StageId).OrganName;
        var (headline, detail) = won ? ("Infection Cleared", $"Patient stabilized — {organ} preserved.") : Report(board);
        if (!won)
            Sfx.Play("flatline", 1);
        _endTitle.Text = headline;
        _endText.Text = detail;
        _endTitle.AddThemeColorOverride("font_color", won ? Ui.Health : Ui.Danger);
        ((StyleBoxFlat)_end.GetThemeStylebox("panel")).BorderColor = won ? Ui.Health : Ui.Danger;
    }

    private static (string, string) Report(Board board)
    {
        var report = Enemies.FatalityReport(board.Killer);
        return (report.Headline, report.Detail);
    }
}
