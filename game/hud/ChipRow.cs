using System;
using System.Collections.Generic;
using System.Linq;
using Apoptosis.Rules;
using Godot;

namespace Apoptosis;

/// <summary>
/// Small chips above the ability: which cards and perks work right now, how far along they are, and a flash when one
/// triggers. Dim: waiting. Filling ring: progress. Lit: working. Every pickup and buff is heard here too.
/// </summary>
public partial class ChipRow : Control
{
    private const float Disc = 34, Apart = 10;
    private const double Flash = 0.45;
    private const double AfterKill = 0.08; // so that the kill that caused a sound does not cover it

    public Match Match { get; init; } = null!;

    private readonly Dictionary<string, double> _flashed = [], _rest = [];
    private readonly Font _signs = new SystemFont { FontNames = ["Segoe UI Emoji"], AllowSystemFallback = true };
    private double _now;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Scale = Vector2.One * (float)Tuning.Chips.Size;
        Match.Flashed += OnFlash;
        Match.ChipsChanged += OnChange;
    }

    private void OnFlash(string id)
    {
        _flashed[id] = _now;
        foreach (var (name, cue) in Chips.Sounds)
            if (cue.On == Chips.When.Flash && (cue.Card ?? name) == id)
                Sound(name, 1);
    }

    private void OnChange(Dictionary<string, Chips.State> before)
    {
        foreach (var (id, state) in Match.ChipStates)
            if (Chips.Heard(id, before.TryGetValue(id, out var old) ? old : null, state, Match.Now) is (true, var speed))
                Sound(id, speed);
    }

    private void Sound(string id, double speed)
    {
        var cue = Chips.Sounds[id];
        if (_now < _rest.GetValueOrDefault(id))
            return;
        _rest[id] = _now + (cue.Rest ?? 0.1);
        GetTree().CreateTimer(AfterKill).Timeout += () => Sfx.Cue(id, cue.Volume, speed);
    }

    public override void _Process(double delta)
    {
        _now += delta;
        if (Visible)
            QueueRedraw();
    }

    private double Since(string id) => _now - _flashed.GetValueOrDefault(id, double.NegativeInfinity);

    public override void _Draw()
    {
        if (Match.Me is not { } me)
            return;
        Chips.State? State(string id) => Match.ChipStates.TryGetValue(id, out var s) ? s : null;
        // The busiest ones get a place. They keep their order, so nothing jumps around.
        var mine = me.Perks.Concat(me.Owned).Where(id => Chips.Look.ContainsKey(id)).Concat(Match.ChipStates.ContainsKey("swallow") ? ["swallow"] : []).Distinct().ToList();
        var shown = mine.OrderByDescending(id => Chips.Show(State(id), Match.Now) is var (on, share, _) && (on || Since(id) < 2) ? 2 : share > 0 ? 1 : 0).Take(Tuning.Chips.Most).ToHashSet();
        var x = Disc / 2;
        foreach (var id in mine.Where(shown.Contains))
        {
            Chip(id, new Vector2(x, Disc / 2), Chips.Show(State(id), Match.Now));
            x += Disc + Apart;
        }
    }

    private void Chip(string id, Vector2 at, (bool On, double Share, string Text) state)
    {
        var glow = (float)Math.Max(0, 1 - Since(id) / Flash);
        var bright = state.On || glow > 0;
        var size = 1 + glow * 0.35f;
        var radius = Disc / 2 * size;
        DrawCircle(at, radius, Ui.Ink with { A = 0.65f }, antialiased: true);
        // A lit chip that will end shows how it runs out only by its number; the ring stays whole.
        var turn = (state.On ? 1 : (float)state.Share) * Mathf.Tau;
        if (turn > 0)
            DrawArc(at, radius - 1.75f * size, -Mathf.Pi / 2, turn - Mathf.Pi / 2, 40, Ui.Gold, 3.5f * size, true);
        DrawCircle(at, radius - 3.5f * size, (state.On ? Ui.FleshBorder : Ui.Ink).Lerp(Ui.Gold, glow), antialiased: true);
        var look = Chips.Look[id];
        Write(_signs, look[0], at + Vector2.Down * 5 * size, (int)(14 * size), Colors.White with { A = bright ? 1 : state.Share > 0 ? 0.8f : 0.5f }, false);
        Write(Ui.Title, look[1], at + Vector2.Down * 27, 8, (bright ? Ui.Gold : Ui.Text) with { A = bright ? 1 : state.Share > 0 ? 0.9f : 0.7f });
        Write(Ui.Title, state.Text, at + new Vector2(15, -9), 12, Ui.Text);
    }

    // Centred on x, standing on y.
    private void Write(Font font, string text, Vector2 at, int size, Color color, bool ink = true)
    {
        var from = at - new Vector2(font.GetStringSize(text, fontSize: size).X / 2, 0);
        if (ink)
            DrawStringOutline(font, from, text, fontSize: size, size: 3, modulate: Ui.Ink with { A = 0.8f * color.A });
        DrawString(font, from, text, fontSize: size, modulate: color);
    }
}
