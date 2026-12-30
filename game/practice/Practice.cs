using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;

namespace Apoptosis;

/// <summary>
/// An organ to fight in, until there is a title screen and a lobby.
/// For pictures: start=waves, practice or join skips the menu, still=1 stops the arena, eye=x,y,z and at=x,y,z put a camera somewhere, clean=1 hides the text,
/// stage=lungs, bed=hard and enemies=EColi,Candida choose the fight, organ=0.2 leaves that share of the organ's health,
/// class=BCell, level=9, perks=bank_shot,perfect_match and cards=clonal_echo choose what I am,
/// marks=EColi,Candida marks them for Clonal Strike, deal=1 opens the choice of cards,
/// hold=forward,jump keeps keys down, press=ability presses one once, harm=60 hurts me, end=1 loses the match.
/// </summary>
public partial class Practice : Node3D
{
    // What I play, until the loadout of phase 7: the best of everything, so that all of it can be tried.
    private static string _class = Shoot.Arg("class", "NKT");
    private static int _level = Shoot.Arg("level", "10").ToInt();
    private static HashSet<string> _perks = [.. Shoot.Arg("perks", "").Split(',', StringSplitOptions.RemoveEmptyEntries)];
    private static HashSet<string> _have = [.. Shoot.Arg("cards", "").Split(',', StringSplitOptions.RemoveEmptyEntries)];
    private const int Waves = 15;

    private static string _news = ""; // why the last match ended

    private static string _stage = Shoot.Arg("stage", "heart"), _bed = Shoot.Arg("bed", "easy");
    private static bool _again; // the host plays in another organ: go there and join

    private readonly Arena _arena = Arena.Create(_stage);
    private Player _player = null!; // from the start of a match, as the text
    private Label _text = null!;
    private Match? _match;
    private bool _joining;
    private CanvasLayer _menu = null!;

    public override void _Ready()
    {
        Keys.Register();
        AddChild(_arena);
        _arena.Still = Shoot.Arg("still", "") != "";
        AddChild(SceneGrade.Of(_arena.StageId).Light());
        AddChild(Fx.Create(_arena.StageId));
        AddChild(_menu = new CanvasLayer());
        var pictures = Shoot.Arg("shoot", "") != "";
        if (Shoot.Arg("start", _again ? "join" : pictures ? "practice" : "") is { Length: > 0 } start && start != "menu")
            Start(start);
        else
            ShowMenu();
        _again = false;
        if (Shoot.Arg("sheet", "") != "")
            AddChild(new Sheet());
        if (Shoot.Arg("press", "") is { Length: > 0 } press) // half a second before the picture, or as long as ago= says
            GetTree().CreateTimer(Shoot.Arg("wait", "2").ToFloat() - Shoot.Arg("ago", "0.5").ToFloat()).Timeout += () => Input.ParseInputEvent(new InputEventAction { Action = press, Pressed = true });
        if (Shoot.Arg("harm", "") is { Length: > 0 } harm) // health I lose half a second before the picture
            GetTree().CreateTimer(Shoot.Arg("wait", "2").ToFloat() - 0.5).Timeout += () => _match!.Hurt(_match.Me!, harm.ToFloat(), _arena.Organ);
        if (Shoot.Arg("kill", "") is { Length: > 0 } kill) // seconds before the picture at which every enemy dies
            GetTree().CreateTimer(Shoot.Arg("wait", "2").ToFloat() - kill.ToFloat()).Timeout += () => _match!.Enemies.ToList().ForEach(e => _match.Harm(e, 1e6, _match.Me!));
        if (Shoot.Arg("marks", "") is { Length: > 0 } marks) // species marked for Clonal Strike
            GetTree().CreateTimer(1).Timeout += () => _match!.Me!.Marks = marks.Split(',');
        if (Shoot.Arg("deal", "") != "") // the card choice opens a second before it
            GetTree().CreateTimer(Shoot.Arg("wait", "2").ToFloat() - 1).Timeout += () => _match!.Deal();
        if (Shoot.Arg("end", "") != "") // the organ falls a second before it
            GetTree().CreateTimer(Shoot.Arg("wait", "2").ToFloat() - 1).Timeout += () => _match!.ReachOrgan(_match.Spawn("Salmonella"), 1e6);
        foreach (var key in Shoot.Arg("hold", "").Split(',', StringSplitOptions.RemoveEmptyEntries))
            Input.ActionPress(key);
        if (Shoot.Arg("eye", "") is { Length: > 0 } eye)
        {
            var camera = new Camera3D { Fov = (float)Rules.Tuning.Feel.FieldOfView, Far = 1200 };
            AddChild(camera);
            camera.LookAtFromPosition(Place(eye), Place(Shoot.Arg("at", "0,12,0")));
            camera.MakeCurrent();
        }
    }

    // shortcut: plain buttons until the title screen of phase 8.
    private void ShowMenu()
    {
        var camera = new Camera3D { Fov = 84, Far = 1200 };
        _menu.AddChild(camera);
        camera.LookAtFromPosition(_arena.Organ + new Vector3(-50, 23, 60), _arena.Organ);
        var middle = new Control();
        _menu.AddChild(middle);
        middle.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center);
        var plate = Ui.Plate(middle, new Rect2(-210, -254, 420, 508), 18);
        Ui.Label(plate, new Rect2(20, 18, 380, 50), 34, Ui.Text, "PROJECT: APOPTOSIS");
        Ui.Label(plate, new Rect2(20, 66, 380, 24), 15, Ui.Gold, _news == "" ? "First playable version" : _news);
        var at = 104;
        // One button each that goes through the organs and the beds.
        var beds = Rules.Difficulty.List;
        Ui.Button(plate, new Rect2(60, at, 145, 52), Rules.Stages.GetById(_stage).ShortLabel, 18, () => Choose(Next(Rules.Stages.List, s => s.Id == _stage).Id, _bed));
        Ui.Button(plate, new Rect2(215, at, 145, 52), beds.First(b => b.Id == _bed).Label, 18, () => Choose(_stage, Next(beds, b => b.Id == _bed).Id));
        at += 64;
        Ui.Button(plate, new Rect2(60, at, 300, 52), $"CELL: {Rules.Classes.GetClass(_class)!.DisplayName}", 18, () => ShowBuild(ShowMenu));
        at += 64;
        foreach (var (text, start) in new[] { ("DEFEND THE ORGAN", "waves"), ("JOIN A MATCH ON THIS PC", "join"), ("PRACTISE", "practice"), ("QUIT", "") })
        {
            Ui.Button(plate, new Rect2(60, at, 300, 52), text, 20, () =>
            {
                if (start == "")
                    GetTree().Quit();
                else
                    Start(start);
            });
            at += 64;
        }
        _news = "";
        Input.MouseMode = Input.MouseModeEnum.Visible;
    }

    private Control? _build;

    // The class with one perk for each choice, and cards to begin with when practising.
    private void ShowBuild(Action back)
    {
        foreach (var child in _menu.GetChildren().OfType<Control>())
            child.QueueFree();
        var middle = _build = new Control();
        _menu.AddChild(middle);
        middle.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center);
        var plate = Ui.Plate(middle, new Rect2(-480, -330, 960, 660), 18);
        var classes = Rules.Classes.Roster;
        for (var i = 0; i < classes.Length; i++)
        {
            var def = classes[i];
            Toggle(plate, new Rect2(24 + i * 230, 18, 220, 40), def.DisplayName, def.Summary, _class == def.Id, () => _class = def.Id, back);
        }
        var y = 72;
        foreach (var (level, choices) in Rules.Progression.Tracks[_class].Choices.OrderBy(c => c.Key))
        {
            Ui.Label(plate, new Rect2(24, y, 90, 34), 13, Ui.Gold, $"LEVEL {level}", HorizontalAlignment.Left);
            for (var i = 0; i < choices.Length; i++)
            {
                var id = choices[i].Id;
                Toggle(plate, new Rect2(114 + i * 206, y, 200, 34), choices[i].Name, choices[i].Description, _perks.Contains(id), () =>
                {
                    var had = _perks.Contains(id);
                    _perks.ExceptWith(choices.Select(c => c.Id));
                    if (!had)
                        _perks.Add(id);
                }, back);
            }
            y += 42;
        }
        Ui.Label(plate, new Rect2(24, y + 4, 900, 24), 13, Ui.Gold, "CARDS WHILE PRACTISING (in a match you choose one after each wave)", HorizontalAlignment.Left);
        y += 34;
        var cards = Rules.Adaptations.GetForClass(_class).ToArray();
        for (var i = 0; i < cards.Length; i++)
        {
            var card = cards[i];
            Toggle(plate, new Rect2(24 + i % 4 * 230, y + i / 4 * 42, 220, 34), card.Name, $"{card.Strength}: {card.Description}", _have.Contains(card.Id), () =>
            {
                if (!_have.Remove(card.Id))
                    _have.Add(card.Id);
            }, back);
        }
        Ui.Button(plate, new Rect2(380, 598, 200, 46), "DONE", 18, () =>
        {
            middle.QueueFree();
            _build = null;
            back();
        });
    }

    private void Toggle(Control parent, Rect2 at, string text, string hint, bool on, Action change, Action back)
    {
        var button = Ui.Button(parent, at, text, 13, () =>
        {
            change();
            ShowBuild(back);
        });
        button.TooltipText = hint;
        if (!on)
            return;
        button.AddThemeStyleboxOverride("normal", Ui.Box(Ui.Gold, at.Size.Y / 2));
        button.AddThemeStyleboxOverride("hover", Ui.Box(Ui.Gold.Lightened(0.2f), at.Size.Y / 2));
        button.AddThemeColorOverride("font_color", Ui.Ink);
        button.AddThemeColorOverride("font_hover_color", Ui.Ink);
    }

    private static T Next<T>(T[] all, Predicate<T> now) => all[(Array.FindIndex(all, now) + 1) % all.Length];

    private void Choose(string stage, string bed)
    {
        (_stage, _bed) = (stage, bed);
        Callable.From(() => GetTree().ReloadCurrentScene()).CallDeferred();
    }

    private void Start(string how)
    {
        foreach (var child in _menu.GetChildren())
            child.QueueFree();
        _player = new Player { Name = "Player" };
        _text = new Label { Position = new Vector2(130, 190), Visible = Shoot.Arg("clean", "") == "" };
        var match = _match = Match.Create(_arena, how == "practice" ? 0 : Waves);
        match.Level = Rules.Difficulty.Of(_stage, _bed);
        AddChild(match);
        match.Elsewhere += (stage, bed) =>
        {
            _again = true;
            Choose(stage, bed);
        };
        match.Lost += why =>
        {
            _news = why;
            Callable.From(() => GetTree().ReloadCurrentScene()).CallDeferred();
        };
        if (how == "join")
        {
            // Nothing to do until the host has answered.
            _player.Busy = _joining = true;
            var wait = new CenterContainer();
            _menu.AddChild(wait);
            wait.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            Ui.Outline(Ui.Label(wait, new Rect2(0, 0, 400, 50), 30, Ui.Text, "JOINING ..."));
            match.Placed += _ =>
            {
                if (_joining && !match.Over) // else the end card has the mouse
                    _player.Take();
                _joining = false;
                if (IsInstanceValid(wait))
                    wait.QueueFree();
            };
            match.JoinAt(Shoot.Arg("address", "127.0.0.1"), _class, _level, [.. _perks]);
        }
        else if (Shoot.Arg("shoot", "") == "" || Shoot.Arg("open", "") != "")
            match.Open(); // if another game here has it open already, this one is played alone
        match.StartCards = how == "practice" ? [.. _have] : [];
        match.Join(Multiplayer.GetUniqueId(), _player.Body, _class, _level, [.. _perks]);
        _player.Match = match;
        AddChild(_player);
        _player.Place(_arena.SpawnPos + Vector3.Up * 4, Mathf.Pi);
        var hooks = Hooks.Create(match, _player);
        AddChild(hooks);
        AddChild(Acts.Create(match, _player, hooks));
        if (Shoot.Arg("hud", Shoot.Arg("clean", "") == "" ? "1" : "") != "")
            AddChild(new Hud { Match = match, Player = _player });
        match.Begin();
        if (Shoot.Arg("shoot", "") == "" && DisplayServer.GetName() != "headless")
            Input.MouseMode = Input.MouseModeEnum.Captured;
        var wanted = Shoot.Arg("enemies", "0");
        if (!wanted.IsValidInt())
            Line(wanted.Split(','));
        else
            for (var i = wanted.ToInt(); i > 0; i--)
                Pour();
        if (Shoot.Arg("organ", "") is { Length: > 0 } left) // once the first wave runs
            GetTree().CreateTimer(4).Timeout += () => match.Wound(left.ToFloat());
        var screen = new CanvasLayer { Layer = 2 };
        AddChild(screen);
        _text.AddThemeFontSizeOverride("font_size", 16);
        _text.AddThemeConstantOverride("outline_size", 6);
        _text.AddThemeColorOverride("font_outline_color", Colors.Black);
        screen.AddChild(_text);
    }

    private static Vector3 Place(string text)
    {
        var p = text.Split(',').Select(n => float.Parse(n, CultureInfo.InvariantCulture)).ToArray();
        return new Vector3(p[0], p[1], p[2]);
    }

    // Three kinds, close by: the next three of this organ each time.
    private int _poured;
    private void Pour()
    {
        var all = Rules.Stages.GetById(_stage).Enemies.Append("TumorCell").ToArray();
        Line([.. Enumerable.Range(_poured, 3).Select(i => all[i % all.Length])]);
        _poured += 3;
    }

    private void Line(string[] ids)
    {
        for (var i = 0; i < ids.Length; i++)
            _match!.Spawn(ids[i], _player.Body.GlobalPosition + new Vector3((i - (ids.Length - 1) / 2f) * 12, 8, 45));
    }

    private void Restart() => _player.Place(_arena.SpawnPos + Vector3.Up * 4, Mathf.Pi);

    public override void _UnhandledInput(InputEvent e)
    {
        if (_build == null && _match is { Over: false, Me.Hp: > 0 } && !_joining && e is InputEventMouseButton { Pressed: true } && _player.Busy)
        {
            Input.MouseMode = Input.MouseModeEnum.Captured;
            _player.Busy = false;
        }
        if (e is not InputEventKey { Pressed: true } key || _match == null)
            return;
        switch (key.PhysicalKeycode)
        {
            case Key.Escape:
                Input.MouseMode = Input.MouseModeEnum.Visible;
                _player.Busy = true;
                break;
            case Key.F3:
                _text.Visible = !_text.Visible;
                break;
            case Key.N when _match.Waves == 0:
                Pour();
                break;
            case Key.Backspace when _match.Waves == 0:
                Restart();
                break;
            case Key.B when _match is { Waves: 0, Me.Hp: > 0 } && _build == null:
                Input.MouseMode = Input.MouseModeEnum.Visible;
                _player.Busy = true;
                ShowBuild(() =>
                {
                    _match.Rebuild(_class, [.. _perks], [.. _have]);
                    _player.Take();
                });
                break;
            case Key.H when _match.Waves == 0:
                _arena.Still = !_arena.Still;
                break;
            case Key.L when _match.Waves == 0:
                _arena.SetLayout(GD.RandRange(1, 15));
                break;
            case Key.K:
                Sfx.NextStep();
                break;
            case Key.Minus or Key.KpSubtract:
                Player.MouseSpeed = Math.Max(0.02f, Player.MouseSpeed - 0.02f);
                break;
            case Key.Equal or Key.KpAdd:
                Player.MouseSpeed += 0.02f;
                break;
        }
    }

    private readonly Queue<double> _frames = new();
    private ulong _lastFrame = Time.GetTicksUsec();

    public override void _Process(double delta)
    {
        var now = Time.GetTicksUsec(); // not delta: Godot smooths it, which hides a freeze
        _frames.Enqueue((now - _lastFrame) / 1000.0);
        _lastFrame = now;
        if (_frames.Count > 2000)
            _frames.Dequeue();
        if (_match?.Me is not { } me)
            return;
        var body = _player.Body;
        if (body.GlobalPosition.Y < -80)
            Restart();
        _text.Text = $"""
            {(_match.Waves > 0 ? "" : "N enemies   B class, perks and cards   Backspace back to the start   H hold the arena still   L change the floor\n")}WASD run   Space jump   Shift dash   C or Ctrl slide   mouse: fire, aim   R reload   F ability   Q ultimate   1-3 or wheel ammo
            - / + mouse speed ({Player.MouseSpeed:0.00})   K steps and landings ({Sfx.StepName})   Esc free the mouse   F3 hide this
            speed {new Vector2(body.Speed.X, body.Speed.Z).Length():0}   {Engine.GetFramesPerSecond()} fps   longest frame {_frames.Max():0} ms   players {_match.Fighters.Count}
            """;
    }
}
