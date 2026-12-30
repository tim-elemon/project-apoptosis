using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;

namespace Apoptosis;

/// <summary>
/// The heart to run around in, until there is a match to play.
/// For pictures: still=1 stops the arena, eye=x,y,z and at=x,y,z put a camera somewhere, clean=1 hides the text, hold=forward,jump keeps keys down.
/// </summary>
public partial class Practice : Node3D
{
    private readonly Arena _arena = Arena.Create(Shoot.Arg("stage", "heart"));
    private readonly Player _player = new() { Name = "Player", Body = { SpeedMult = 1.05 } }; // what the user's class level gives them in Roblox
    private readonly Label _text = new() { Position = new Vector2(24, 20) };
    private readonly Label _aim = new() { Text = "+", HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };

    public override void _Ready()
    {
        Keys.Register();
        AddChild(_arena);
        AddChild(SceneGrade.Of(_arena.StageId).Light());
        AddChild(_player);
        Restart();
        var screen = new CanvasLayer { Visible = Shoot.Arg("clean", "") == "" };
        AddChild(screen);
        foreach (var label in new[] { _text, _aim })
        {
            label.AddThemeFontSizeOverride("font_size", 22);
            label.AddThemeConstantOverride("outline_size", 6);
            label.AddThemeColorOverride("font_outline_color", Colors.Black);
            screen.AddChild(label);
        }
        _aim.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _arena.Still = Shoot.Arg("still", "") != "";
        if (Shoot.Arg("shoot", "") == "" && DisplayServer.GetName() != "headless")
            Input.MouseMode = Input.MouseModeEnum.Captured;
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

    private static Vector3 Place(string text)
    {
        var p = text.Split(',').Select(n => float.Parse(n, CultureInfo.InvariantCulture)).ToArray();
        return new Vector3(p[0], p[1], p[2]);
    }

    private void Restart() => _player.Place(_arena.SpawnPos + Vector3.Up * 4, Mathf.Pi);

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventMouseButton { Pressed: true })
            Input.MouseMode = Input.MouseModeEnum.Captured;
        if (e is not InputEventKey { Pressed: true } key)
            return;
        switch (key.PhysicalKeycode)
        {
            case Key.Escape:
                Input.MouseMode = Input.MouseModeEnum.Visible;
                break;
            case Key.R:
                Restart();
                break;
            case Key.H:
                _arena.Still = !_arena.Still;
                break;
            case Key.L:
                _arena.SetLayout(GD.RandRange(1, 15));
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
        var body = _player.Body;
        if (body.GlobalPosition.Y < -80)
            Restart();
        _text.Text = $"""
            WASD run   Space jump (hold to hop)   Shift dash   C or Ctrl slide   Space at a wall: wall jump
            R back to the start   H hold the arena still   L change the floor
            - / + mouse speed ({Player.MouseSpeed:0.00})   Esc free the mouse
            speed {new Vector2(body.Speed.X, body.Speed.Z).Length():0}   dashes {new string('●', (int)body.Dashes)}{new string('○', (int)(Rules.Tuning.Movement.Dashes - Math.Floor(body.Dashes)))}   {Engine.GetFramesPerSecond()} fps   longest frame {_frames.Max():0} ms
            """;
    }
}
