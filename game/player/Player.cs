using System;
using Apoptosis.Rules;
using Godot;
using F = Apoptosis.Rules.Tuning.Feel;
using M = Apoptosis.Rules.Tuning.Movement;

namespace Apoptosis;

/// <summary>The player at this screen: keys in, first-person eyes and movement sounds out.</summary>
public partial class Player : Node3D
{
    private const float MaxPitch = 1.39f;
    private const float EyeHeight = 1.5f;
    private const float EyeBack = 0.5f; // Roblox's first person sits half a stud behind the head
    private const float StickTurn = 3.5f; // radians per second at full tilt

    private struct Spring(double freq, double damping)
    {
        public double X, V;

        public double Advance(double target, double dt)
        {
            (X, V) = MoveMath.Spring(X, V, target, freq, damping, dt);
            return X;
        }

        // Makes the spring peak near `size`.
        public void Punch(double size) => V += size * freq * 2 * Math.PI * 1.6;
    }

    public static float MouseSpeed { get; set; } = 0.26f; // degrees per count, as in the user's Roblox

    public Movement Body { get; } = new() { Name = "Body" };
    public Camera3D Eyes { get; } = new() { Near = 0.1f, Far = 1200 };

    private float _yaw, _pitch;
    private Vector3 _from;
    private Spring _dip = new(2.8, 0.5), _roll = new(3, 0.8);
    private double _slide, _bob, _speedFov;

    public override void _Ready()
    {
        AddChild(Body);
        AddChild(Eyes);
        Eyes.MakeCurrent();
        Body.Happened += OnMove;
    }

    public void Place(Vector3 at, float yaw)
    {
        Body.Place(at);
        _from = at;
        (_yaw, _pitch) = (yaw, 0);
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventMouseMotion mouse && Input.MouseMode == Input.MouseModeEnum.Captured)
            Turn(mouse.ScreenRelative * Mathf.DegToRad(MouseSpeed) * new Vector2(1, 0.77f)); // looking up is slower in Roblox
        else if (e.IsActionPressed("dash"))
            Body.Dash(Want());
    }

    private void Turn(Vector2 by)
    {
        _yaw = Mathf.Wrap(_yaw - by.X, -Mathf.Pi, Mathf.Pi);
        _pitch = Mathf.Clamp(_pitch - by.Y, -MaxPitch, MaxPitch);
    }

    private Movement.Wish Want()
    {
        var keys = Input.GetVector("left", "right", "forward", "back");
        var look = Basis.FromEuler(new Vector3(0, _yaw, 0));
        return new Movement.Wish(look * new Vector3(keys.X, 0, keys.Y).Normalized(), look * Vector3.Forward,
            Input.IsActionPressed("jump"), Input.IsActionPressed("slide"));
    }

    public override void _PhysicsProcess(double delta)
    {
        _from = Body.GlobalPosition;
        Body.Step(delta, Want());
    }

    public override void _Process(double delta)
    {
        var stick = Input.GetVector("look_left", "look_right", "look_up", "look_down");
        Turn(stick * stick.Length() * StickTurn * (float)delta);
        Look(Math.Min(delta, 0.1));
    }

    private void Look(double dt)
    {
        var look = Basis.FromEuler(new Vector3(0, _yaw, 0));
        var strafe = Math.Clamp((Body.Speed * look).X / M.RunSpeed, -1.6, 1.6);
        var lean = -strafe * 0.028 + (Body.Sliding ? 0.07 : 0) + Body.WallSide * 0.09;
        _roll.Advance(lean * F.Tilt, dt);
        _dip.Advance(0, dt);
        _slide += ((Body.Sliding ? 1 : 0) - _slide) * Math.Min(1, dt * 16);

        var stepping = Body.Grounded && Body.Speed.Length() > 4 && !Body.Sliding;
        var step = Math.Floor(_bob / Math.PI);
        _bob += dt * (stepping ? 13 : 1.5);
        if (stepping && Math.Floor(_bob / Math.PI) > step)
            Sfx.Play("step", 0.13, 0.85 + GD.Randf() * 0.15);
        var bob = stepping ? F.Bob : 0;
        var offset = new Vector3((float)(Math.Cos(_bob / 2) * 0.08 * bob), (float)(Math.Abs(Math.Sin(_bob)) * 0.12 * bob - _slide * 2.15), 0);

        var speed = new Vector2(Body.Speed.X, Body.Speed.Z).Length();
        _speedFov += (Math.Clamp((speed - M.RunSpeed) / (M.MaxSpeed - M.RunSpeed), 0, 1) * 16 * F.SpeedFov - _speedFov) * Math.Min(1, dt * 9);
        Eyes.Fov = (float)(F.FieldOfView + _speedFov);

        var at = _from.Lerp(Body.GlobalPosition, (float)Engine.GetPhysicsInterpolationFraction());
        var turn = look * new Basis(Vector3.Right, _pitch);
        Eyes.GlobalTransform = new Transform3D(turn * new Basis(Vector3.Back, (float)_roll.X),
            at + look * offset + Vector3.Up * (EyeHeight + (float)_dip.X) + turn * Vector3.Back * EyeBack);
    }

    private void OnMove(Movement.Event what, float strength)
    {
        if (what == Movement.Event.Land)
            _dip.Punch(-Math.Clamp((strength - 12) / 90, 0, 1) * 1.6 * F.Landing);
        if (what is Movement.Event.Slide or Movement.Event.WallJump)
            Sfx.Play("whoosh", 0.3, 0.8);
        else if (what == Movement.Event.Dash)
            Sfx.Play("whoosh", 0.45);
        else if (what == Movement.Event.Land && strength > 40)
            Sfx.Play("land", 0.45);
    }
}
