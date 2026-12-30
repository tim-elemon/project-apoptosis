using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;

namespace Apoptosis;

/// <summary>
/// The heart to fight in, until there is a title screen and a lobby.
/// For pictures: start=waves, practice or join skips the menu, still=1 stops the arena, eye=x,y,z and at=x,y,z put a camera somewhere, clean=1 hides the text,
/// hold=forward,jump keeps keys down, press=ability presses one once, harm=60 hurts me, end=1 loses the match.
/// </summary>
public partial class Practice : Node3D
{
    private const int Level = 4; // what the user's class level gives them in Roblox: 5% faster
    private const int Waves = 5;

    private static string _news = ""; // why the last match ended

    private readonly Arena _arena = Arena.Create(Shoot.Arg("stage", "heart"));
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
        if (Shoot.Arg("start", pictures ? "practice" : "") is { Length: > 0 } start)
            Start(start);
        else
            ShowMenu();
        if (Shoot.Arg("sheet", "") != "")
            AddChild(new Sheet());
        if (Shoot.Arg("press", "") is { Length: > 0 } press) // half a second before the picture, or as long as ago= says
            GetTree().CreateTimer(Shoot.Arg("wait", "2").ToFloat() - Shoot.Arg("ago", "0.5").ToFloat()).Timeout += () => Input.ParseInputEvent(new InputEventAction { Action = press, Pressed = true });
        if (Shoot.Arg("harm", "") is { Length: > 0 } harm) // health I lose half a second before the picture
            GetTree().CreateTimer(Shoot.Arg("wait", "2").ToFloat() - 0.5).Timeout += () => _match!.Hurt(_match.Me!, harm.ToFloat(), _arena.Organ);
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
        camera.LookAtFromPosition(_arena.Organ + new Vector3(50, 30, 60), _arena.Organ);
        var middle = new Control();
        _menu.AddChild(middle);
        middle.SetAnchorsPreset(Control.LayoutPreset.Center);
        var plate = Ui.Plate(middle, new Rect2(-210, -190, 420, 380), 18);
        Ui.Label(plate, new Rect2(20, 18, 380, 50), 34, Ui.Text, "PROJECT: APOPTOSIS");
        Ui.Label(plate, new Rect2(20, 66, 380, 24), 15, Ui.Gold, _news == "" ? "First playable version" : _news);
        var at = 104;
        foreach (var (text, start) in new[] { ("DEFEND THE HEART", "waves"), ("JOIN A MATCH ON THIS PC", "join"), ("PRACTISE", "practice"), ("QUIT", "") })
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

    private void Start(string how)
    {
        foreach (var child in _menu.GetChildren())
            child.QueueFree();
        _player = new Player { Name = "Player" };
        _text = new Label { Position = new Vector2(130, 190), Visible = Shoot.Arg("clean", "") == "" };
        var match = _match = Match.Create(_arena, how == "practice" ? 0 : Waves);
        AddChild(match);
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
            match.JoinAt(Shoot.Arg("address", "127.0.0.1"), "NKT", Level);
        }
        else if (Shoot.Arg("shoot", "") == "" || Shoot.Arg("open", "") != "")
            match.Open(); // if another game here has it open already, this one is played alone
        _player.Body.SpeedMult = match.Join(Multiplayer.GetUniqueId(), _player.Body, "NKT", Level).Bonus.Move;
        _player.Match = match;
        AddChild(_player);
        _player.Place(_arena.SpawnPos + Vector3.Up * 4, Mathf.Pi);
        AddChild(Hooks.Create(match, _player));
        if (Shoot.Arg("hud", Shoot.Arg("clean", "") == "" ? "1" : "") != "")
            AddChild(new Hud { Match = match, Player = _player });
        match.Begin();
        if (Shoot.Arg("shoot", "") == "" && DisplayServer.GetName() != "headless")
            Input.MouseMode = Input.MouseModeEnum.Captured;
        for (var i = Shoot.Arg("enemies", "0").ToInt(); i > 0; i--)
            Pour();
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

    // One of each of the first three, close by.
    private void Pour()
    {
        var side = _player.Body.GlobalPosition + new Vector3(0, 8, 0);
        foreach (var (id, i) in new[] { "Staphylococcus", "Streptococcus", "Salmonella" }.Select((id, i) => (id, i)))
            _match!.Spawn(id, side + new Vector3((i - 1) * 12, 0, 45));
    }

    private void Restart() => _player.Place(_arena.SpawnPos + Vector3.Up * 4, Mathf.Pi);

    public override void _UnhandledInput(InputEvent e)
    {
        if (_match is { Over: false, Me.Hp: > 0 } && !_joining && e is InputEventMouseButton { Pressed: true } && _player.Busy)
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
            case Key.H when _match.Waves == 0:
                _arena.Still = !_arena.Still;
                break;
            case Key.L when _match.Waves == 0:
                _arena.SetLayout(GD.RandRange(1, 15));
                break;
            case Key.K:
                Sfx.Wetness = (Sfx.Wetness + 1) % 3;
                Sfx.Land();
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
            {(_match.Waves > 0 ? "" : "N enemies   Backspace back to the start   H hold the arena still   L change the floor\n")}WASD run   Space jump   Shift dash   C or Ctrl slide   mouse: fire, aim   R reload   F hook
            - / + mouse speed ({Player.MouseSpeed:0.00})   K steps and landings ({new[] { "dry, as in Roblox", "damp", "damp, without letting go" }[Sfx.Wetness]})   Esc free the mouse   F3 hide this
            speed {new Vector2(body.Speed.X, body.Speed.Z).Length():0}   {Engine.GetFramesPerSecond()} fps   longest frame {_frames.Max():0} ms   players {_match.Fighters.Count}
            """;
    }
}
