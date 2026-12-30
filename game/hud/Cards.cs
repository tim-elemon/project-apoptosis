using System;
using System.Collections.Generic;
using Apoptosis.Rules;
using Godot;

namespace Apoptosis;

/// <summary>The choice of an adaptation after a wave: three cards, a button to confirm, and rerolls.</summary>
public partial class Cards : Control
{
    private static readonly Color Chosen = Color.Color8(48, 22, 32);

    public Match Match { get; init; } = null!;

    /// <summary>I still have to choose.</summary>
    public bool Open => _hand.Length > 0 && Match.Board.Phase == Phase.Adaptation;

    private string[] _hand = [];
    private string _picked = "";
    private readonly List<(Button Card, Color Accent)> _cards = [];
    private Control _row = null!;
    private Label _left = null!;
    private Button _confirm = null!, _reroll = null!;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        PivotOffset = Size / 2;
        Visible = false;
        Ui.Label(this, new Rect2(0, 0, 740, 32), 24, Ui.Text, "SELECT AN ADAPTATION");
        _left = Ui.Label(this, new Rect2(0, 30, 740, 20), 13, Ui.Gold);
        AddChild(_row = new Control { Position = new Vector2(0, 62), Size = new Vector2(740, 260), MouseFilter = MouseFilterEnum.Ignore });
        _confirm = Ui.Button(this, new Rect2(252, 346, 236, 48), "", 16, Confirm);
        _reroll = Ui.Button(this, new Rect2(573, 346, 150, 48), "", 14, Match.Reroll);
        _reroll.AddThemeColorOverride("font_color", Ui.Gold);
        _reroll.AddThemeStyleboxOverride("normal", Ui.Box(Ui.FleshShadow, 24, Ui.FleshBorder with { A = 0.75f }, 2));
        Match.Offered += Deal;
    }

    private void Deal(string[] hand)
    {
        (_hand, _picked) = (hand, "");
        foreach (var (card, _) in _cards)
            card.QueueFree();
        _cards.Clear();
        for (var i = 0; i < hand.Length; i++)
            _cards.Add(Card(Adaptations.GetById(hand[i])!, 370 + (i - (hand.Length - 1) / 2f) * 236));
        Highlight();
        if (_cards.Count > 0 && Input.GetConnectedJoypads().Count > 0)
            _cards[0].Card.GrabFocus();
        // Pops up.
        Modulate = Colors.White with { A = 0 };
        CreateTween().TweenProperty(this, "modulate:a", 1, 0.22);
    }

    private (Button, Color) Card(Adaptation def, float middle)
    {
        var accent = Ui.ColorOf(def.Strength);
        var card = Ui.Button(_row, new Rect2(middle - 107, 10, 214, 240), "", 17, () =>
        {
            _picked = def.Id;
            Highlight();
        });
        card.PivotOffset = card.Size / 2;
        Ui.Finish(card, 16);
        var badge = Ui.Panel(card, new Rect2(55, 18, 104, 22), Ui.Box(accent, 11));
        Ui.Label(badge, new Rect2(0, 0, 104, 22), 10, Ui.Ink, def.Strength.ToString().ToUpperInvariant());
        Ui.Label(card, new Rect2(14, 54, 186, 48), 17, Ui.Text, def.Name);
        var words = Ui.Label(card, new Rect2(15, 108, 184, 96), 13, Ui.Muted, def.Description);
        words.AddThemeFontOverride("font", Ui.Body);
        words.VerticalAlignment = VerticalAlignment.Top;
        Ui.Label(card, new Rect2(10, 212, 194, 18), 10, Ui.Sheen, "CLICK TO SELECT");
        return (card, accent);
    }

    private void Highlight()
    {
        for (var i = 0; i < _cards.Count; i++)
        {
            var (card, accent) = _cards[i];
            var chosen = _hand[i] == _picked;
            var rim = chosen ? accent : Ui.FleshBorder with { A = 0.82f };
            foreach (var state in new[] { "normal", "hover", "pressed" })
                card.AddThemeStyleboxOverride(state, Ui.Box((chosen ? Chosen : state == "normal" ? Ui.Glass : Ui.Raised) with { A = 0.9f }, 16, rim, chosen ? 3 : 2));
            card.AddThemeStyleboxOverride("focus", Ui.Box(Colors.Transparent, 16, Ui.Gold with { A = 0.5f }, 1));
            card.CreateTween().TweenProperty(card, "scale", chosen ? new Vector2(226 / 214f, 256 / 240f) : Vector2.One, 0.16).SetTrans(Tween.TransitionType.Quart).SetEase(Tween.EaseType.Out);
        }
        var ready = _picked != "";
        _confirm.Disabled = !ready;
        _confirm.Text = ready ? "CONFIRM ADAPTATION" : "CHOOSE A CARD";
        foreach (var state in new[] { "normal", "hover", "pressed", "disabled" })
            _confirm.AddThemeStyleboxOverride(state, Ui.Box(ready ? state == "hover" ? Ui.Gold.Lightened(0.2f) : Ui.Gold : Ui.FleshShadow, 24, ready ? Ui.Gold : Ui.FleshBorder with { A = 0.75f }, 2));
        foreach (var state in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color" })
            _confirm.AddThemeColorOverride(state, Ui.Ink);
        _confirm.AddThemeColorOverride("font_disabled_color", Ui.Muted);
    }

    private void Confirm()
    {
        if (_picked == "")
            return;
        Match.Pick(_picked);
        _hand = [];
    }

    public override void _Process(double delta)
    {
        Visible = Open;
        if (!Visible || Match.Me is not { } me)
            return;
        _left.Text = $"{Match.Board.Timer}s · Select 1";
        var rerolls = Progression.Rerolls(me.Level) - me.RerollsUsed;
        _reroll.Visible = rerolls > 0;
        _reroll.Text = $"REROLL · {rerolls}";
    }
}
