using System;
using System.Linq;
using Apoptosis.Rules;
using Godot;
using F = Apoptosis.Rules.Tuning.Feel;
using M = Apoptosis.Rules.Tuning.Movement;
using P = Apoptosis.Rules.Tuning.Perks;

namespace Apoptosis;

/// <summary>The player at this screen: keys in, first-person eyes and movement sounds out.</summary>
public partial class Player : Node3D
{
    private const float MaxPitch = 1.39f;
    private const float EyeHeight = 1.5f;
    private const float EyeBack = 0.5f; // Roblox's first person sits half a stud behind the head
    private const float StickTurn = 3.5f; // radians per second at full tilt

    public static float MouseSpeed { get; set; } = 0.26f; // degrees per count, as in the user's Roblox

    public Movement Body { get; } = new() { Name = "Body" };
    public Camera3D Eyes { get; } = new() { Near = 0.1f, Far = 1200 };

    /// <summary>The fight this player is in. Without one there is no gun.</summary>
    public Match? Match { get; set; }

    /// <summary>With a menu, or anything else that needs the mouse: no shooting.</summary>
    public bool Busy { get; set; }

    private readonly Gun _gun = new() { Name = "Gun" };
    private float _yaw, _pitch, _lastYaw, _lastPitch;
    private Spring _recoilPitch = new(1.8, 0.7), _recoilYaw = new(1.8, 0.7);
    private double _ads, _cooldown, _reloadHeard;
    private Vector3 _from;
    private Spring _dip = new(2.8, 0.5), _roll = new(3, 0.8);
    private double _slide, _bob, _speedFov;
    private float _size = 1; // a giant cell sees from higher up

    public override void _Ready()
    {
        AddChild(Body);
        AddChild(Eyes);
        Eyes.MakeCurrent();
        if (Match != null)
        {
            AddChild(_gun);
            Match.Bitten += OnBitten;
            Match.Landed += OnLanded;
            Match.Placed += at => Place(at, Mathf.Pi);
        }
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
        if (Dead || Busy)
        {
            // Not the stick: each of its movements would count as a press.
            if (Dead && e is not InputEventJoypadMotion)
                Switch((e.IsActionPressed("right") || e.IsActionPressed("next") ? 1 : 0) - (e.IsActionPressed("left") || e.IsActionPressed("previous") ? 1 : 0));
            return;
        }
        if (e is InputEventMouseMotion mouse && Input.MouseMode == Input.MouseModeEnum.Captured)
            Turn(mouse.ScreenRelative * Mathf.DegToRad(MouseSpeed) * new Vector2(1, 0.77f)); // looking up is slower in Roblox
        else if (e.IsActionPressed("dash"))
            Body.Dash(Want());
        else if (e.IsActionPressed("reload"))
            Match?.Reload();
        else if (e.IsActionPressed("ability"))
            if (Match?.Me?.Class.Id == "BCell")
                Holding = 0; // a tap marks, holding strikes
            else
                Match?.Ability(Eyes.GlobalPosition, -Eyes.GlobalBasis.Z);
        else if (e.IsActionReleased("ability"))
            Release(false);
        else if (e.IsActionPressed("ultimate"))
            Ultimate();
        else if (e.IsActionPressed("next") || e.IsActionPressed("previous"))
            Cycle(e.IsActionPressed("next") ? 1 : -1);
        else
            for (var i = 0; i < 3; i++)
                if (e.IsActionPressed($"slot{i + 1}"))
                    Match?.Slot(i);
    }

    private void Cycle(int by)
    {
        if (Match?.Me is { } me)
            Match.Slot(Mathf.PosMod(me.Slot + by, me.Class.ModeOrder.Length));
    }

    /// <summary>Seconds the B-Cell's ability has been held for, or null.</summary>
    public double? Holding { get; private set; }

    private void Release(bool held)
    {
        if (Holding == null)
            return;
        Holding = null;
        Match?.Ability(Eyes.GlobalPosition, -Eyes.GlobalBasis.Z, held);
    }

    private void Ultimate()
    {
        if (Match is not { Me.Ultimate: not "" } match)
            return;
        if (match.ChipStates.ContainsKey("swallow")) // spits it all out again
        {
            Recoil(0.6, 0.05);
            Sfx.Play("strike_cast", 0.9);
        }
        match.Ultimate(Eyes.GlobalPosition, -Eyes.GlobalBasis.Z);
    }

    /// <summary>I am running at somebody my Chemotaxis smells.</summary>
    public bool Chasing { get; set; }

    /// <summary>Aims through a scope.</summary>
    public bool Scoped { get; private set; }

    // What the class, its perks and cards do to the body.
    private bool _slid, _aimed;
    private double _nextLeap;

    private void Shape(Fighter me)
    {
        var now = Match!.Now;
        Body.CanSwing = me.Perks.Contains("swing");
        Body.SpeedMult = me.Bonus.Move * (now < me.RallyUntil ? CombatMath.RallySpeedMult : 1) * me.Boost * (Chasing ? P.ChemoSpeed : 1);
        Body.FallLimit = me.Perks.Contains("airborne") && Body.Aiming ? P.AirborneFall : double.PositiveInfinity;
        if (_slid && !Body.Sliding)
            Match.Tell(Moved.SlideEnd);
        _slid = Body.Sliding;
        if (_aimed != Body.Aiming)
            Match.Tell(Body.Aiming ? Moved.Aim : Moved.AimEnd);
        _aimed = Body.Aiming;
        if (Body.Calm || !me.Perks.Contains("trap_jump") || now < _nextLeap || !Match.Zones.Any(z => z.Kind == "NETosisTrap" && z.Owner == me && z.At.DistanceTo(me.At) < z.Radius * 0.6))
            return;
        _nextLeap = now + 0.8;
        Match.Tell(Moved.TrapJump);
        Body.Launch(new Vector3(Body.Speed.X, (float)P.TrapJumpUp, Body.Speed.Z));
    }

    // Airborne: a kill in the air gives a dash back.
    private void OnLanded(string how)
    {
        if (how.EndsWith("kill") && !Body.Grounded && Match!.Me!.Perks.Contains("airborne") && Body.Refund())
            Sfx.Cue("airborne", 0.6);
    }

    /// <summary>Kicks the gun and the view.</summary>
    public void Recoil(double kick, double climb, double ads = 0)
    {
        climb *= 1.5 * F.Recoil * (1 - ads * 0.35);
        _recoilPitch.Punch(climb);
        _recoilYaw.Punch(climb * 0.35 * (GD.Randf() * 2 - 1));
        _gun.Kick(kick, ads);
    }

    private void Turn(Vector2 by)
    {
        _yaw = Mathf.Wrap(_yaw - by.X, -Mathf.Pi, Mathf.Pi);
        _pitch = Mathf.Clamp(_pitch - by.Y, -MaxPitch, MaxPitch);
    }

    private bool Dead => Match?.Me is { Hp: <= 0 };

    private Movement.Wish Want()
    {
        var keys = Input.GetVector("left", "right", "forward", "back");
        var look = Basis.FromEuler(new Vector3(0, _yaw, 0));
        return new Movement.Wish(look * new Vector3(keys.X, 0, keys.Y).Normalized(), look * Vector3.Forward,
            Input.IsActionPressed("jump"), Input.IsActionPressed("slide"), Input.IsActionPressed("ability"));
    }

    public override void _PhysicsProcess(double delta)
    {
        _from = Body.GlobalPosition;
        if (Match?.Me is { } me)
            me.Look = Basis.FromEuler(new Vector3(0, _yaw, 0)) * Vector3.Forward;
        Match?.Facing(_yaw, _pitch);
        if (Dead)
        {
            Body.Stop();
            Holding = null;
            (_slid, _aimed) = (false, false); // the kit forgets it with the body
            return;
        }
        Body.Calm = Match is { Board.Fighting: false };
        if (Match?.Me is { } alive)
            Shape(alive);
        Body.Step(delta, Busy ? new Movement.Wish(Vector3.Zero, Vector3.Forward, false, false) : Want());
    }

    public override void _Process(double delta)
    {
        var stick = Input.GetVector("look_left", "look_right", "look_up", "look_down");
        Turn(stick * stick.Length() * StickTurn * (float)delta);
        _gun.Visible = !Dead;
        if (Dead)
        {
            Watch(delta);
            return;
        }
        Look(Math.Min(delta, 0.1));
        if (Match?.Me is { } me)
            Shoot(me, Math.Min(delta, 0.1));
        if (Busy)
            Holding = null;
        else if (Holding is { } held && (Holding = held + delta) >= P.HoldTime)
            Release(true);
    }

    /// <summary>Whom I watch while I am dead; null for the organ.</summary>
    public Fighter? Watched { get; private set; }

    /// <summary>Play goes on: takes the mouse. Not from another window; then a click takes it.</summary>
    public void Take()
    {
        if (DisplayServer.GetName() == "headless" || Apoptosis.Shoot.Arg("shoot", "") != "")
        {
            Busy = false;
            return;
        }
        Busy = !GetWindow().HasFocus();
        Input.MouseMode = Busy ? Input.MouseModeEnum.Visible : Input.MouseModeEnum.Captured;
    }

    /// <summary>Watches the next teammate, or the one before.</summary>
    public void Switch(int by) => _watched += by;

    private int _watched;
    private double _circle;

    private void Watch(double dt)
    {
        var alive = Match!.Fighters.Values.Where(f => f.Hp > 0).ToList();
        Watched = alive.Count > 0 ? alive[Mathf.PosMod(_watched, alive.Count)] : null;
        Eyes.Fov = (float)F.FieldOfView;
        if (Watched is { } mate)
        {
            // Behind them, but not behind a wall.
            var over = mate.Body.GlobalPosition + Vector3.Up * 2;
            var back = -mate.Look * 12 + Vector3.Up * 4;
            var hit = Match.Cast(over, back, false);
            Eyes.LookAtFromPosition(hit is { } wall ? over + (wall.At - over) * 0.9f : over + back, over + mate.Look * 4);
            return;
        }
        _circle += dt * 0.28;
        var organ = Match.Arena.Organ;
        Eyes.LookAtFromPosition(organ + new Vector3((float)Math.Cos(_circle) * 76, 32, (float)Math.Sin(_circle) * 76), organ);
    }

    private void Shoot(Fighter me, double dt)
    {
        if (me.ReloadUntil > 0 && me.ReloadStart != _reloadHeard)
        {
            _reloadHeard = me.ReloadStart;
            Sfx.Play("reload", 0.45);
            GetTree().CreateTimer(0.68).Timeout += () =>
            {
                if (me.ReloadUntil > 0)
                    Sfx.Play("land", 0.3);
            };
        }
        if (_cooldown > 0)
            _cooldown -= dt;
        if (!Input.IsActionPressed("fire") || Busy || Body.Calm || _cooldown > 0 || me.ReloadUntil > 0 || me.Hp <= 0)
            return;
        if (me.Ammo <= 0 && !(me.Perks.Contains("blood_price") && me.Hp > 2)) // came back to life with an empty gun
        {
            _cooldown = 0.3; // or it would ask every frame until the host has answered
            Match!.Reload();
            return;
        }
        _cooldown += me.FireCooldown(Match!.Now); // adding keeps the leftover part of a frame, so the rate does not depend on the screen
        Recoil(me.Mode.RecoilKick, me.Mode.RecoilPitch, _ads);
        _gun.Flash(me.Mode);
        _gun.Trace(Match!, me, Eyes.GlobalTransform);
        if (me.Mode.Kick is { } kick)
            Body.Launch(Body.Speed + Eyes.GlobalBasis.Z * (float)kick);
        Sfx.Play("gun_" + GunOf(me).ToLowerInvariant(), 0.75 * Tuning.Sound.Guns, 0.95 + GD.Randf() * 0.05);
        Match!.Fire(Eyes.GlobalPosition, -Eyes.GlobalBasis.Z);
    }

    private static string GunOf(Fighter me) => me.Gun != "" ? me.Gun : me.Class.Id;

    // Knocked aside, and a thud.
    private void OnBitten(double amount, Vector3 from)
    {
        var strength = Math.Clamp(amount / 22, 0.45, 1);
        var to = Eyes.GlobalBasis.Inverse() * (from - Eyes.GlobalPosition);
        var flat = new Vector2(to.X, to.Z).Normalized();
        var jolt = strength * Tuning.Hurt.Jolt;
        _roll.Punch(flat.X * 0.09 * jolt);
        _recoilPitch.Punch((0.02 + 0.05 * Math.Max(0, -flat.Y)) * jolt);
        _recoilYaw.Punch(flat.X * 0.05 * jolt);
        _gun.Jolt(jolt);
        Sfx.Play("cue_hurt", (0.5 + 0.5 * strength) * Tuning.Hurt.Thud * Tuning.Sound.Cards, 1.06 - 0.12 * strength);
    }

    private void Look(double dt)
    {
        var me = Match?.Me;
        var turn = new Vector2(Mathf.AngleDifference(_lastYaw, _yaw), _pitch - _lastPitch) / (float)dt;
        // Recoil is added to the aim, then most of it is taken back as the spring settles.
        var (kickedUp, kickedAside) = (_recoilPitch.X, _recoilYaw.X);
        _pitch = Mathf.Clamp(_pitch + (float)(_recoilPitch.Advance(0, dt) - kickedUp), -MaxPitch, MaxPitch);
        _yaw = Mathf.Wrap(_yaw + (float)(_recoilYaw.Advance(0, dt) - kickedAside), -Mathf.Pi, Mathf.Pi);
        (_lastYaw, _lastPitch) = (_yaw, _pitch);
        Body.Aiming = me is { ReloadUntil: 0, Hp: > 0 } && Input.IsActionPressed("aim") && !Busy && !Body.Calm;
        _ads += ((Body.Aiming ? 1 : 0) - _ads) * Math.Min(1, dt * 16);

        var look = Basis.FromEuler(new Vector3(0, _yaw, 0));
        var strafe = Math.Clamp((Body.Speed * look).X / M.RunSpeed, -1.6, 1.6);
        var lean = -strafe * 0.028 + (Body.Sliding ? 0.07 : 0) + Body.WallSide * 0.09;
        _roll.Advance(lean * F.Tilt * (1 - _ads * 0.6), dt);
        _dip.Advance(0, dt);
        _slide += ((Body.Sliding ? 1 : 0) - _slide) * Math.Min(1, dt * 16);

        var stepping = Body.Grounded && Body.Speed.Length() > 4 && !Body.Sliding;
        var step = Math.Floor(_bob / Math.PI);
        _bob += dt * (stepping ? 13 : 1.5);
        if (stepping && Math.Floor(_bob / Math.PI) > step)
            Sfx.Step();
        var bob = stepping ? F.Bob * (1 - _ads * 0.85) : 0;
        var swing = new Vector2((float)(Math.Cos(_bob / 2) * 0.08 * bob), (float)(Math.Abs(Math.Sin(_bob)) * 0.12 * bob));
        var offset = new Vector3(swing.X, swing.Y - (float)_slide * 2.15f, 0);

        var speed = new Vector2(Body.Speed.X, Body.Speed.Z).Length();
        _speedFov += (Math.Clamp((speed - M.RunSpeed) / (M.MaxSpeed - M.RunSpeed), 0, 1) * 16 * F.SpeedFov - _speedFov) * Math.Min(1, dt * 9);
        var fov = F.FieldOfView + _speedFov + (me != null && Match!.Now < me.RallyUntil ? 4 : 0);
        Eyes.Fov = (float)(me == null ? fov : fov + (me.Mode.AdsFov - fov) * _ads);

        _size = Mathf.Lerp(_size, me?.Grown ?? 1, Math.Min(1, (float)dt * 8));
        var at = _from.Lerp(Body.GlobalPosition, (float)Engine.GetPhysicsInterpolationFraction());
        var aim = look * new Basis(Vector3.Right, _pitch);
        Eyes.GlobalTransform = new Transform3D(aim * new Basis(Vector3.Back, (float)_roll.X),
            at + look * offset + Vector3.Up * (EyeHeight + (EyeHeight + Movement.FootDrop) * (_size - 1) + (float)_dip.X) + aim * Vector3.Back * EyeBack);
        if (me == null)
            return;
        _gun.Take(GunOf(me));
        _gun.Hidden = Scoped = GunOf(me) == "BCell" && _ads > 0.65 && !Busy;
        double? reload = me.ReloadUntil > 0 ? Math.Clamp((Match!.Now - me.ReloadStart) / Math.Max(0.1, me.ReloadUntil - me.ReloadStart), 0, 1) : null;
        _gun.Glow(Match.ColorOf(me.Mode), reload is { } r ? Gun.GlowAt(r) : 1);
        _gun.Hold(dt, Eyes.GlobalTransform, turn, Body.Speed * aim, _ads, _slide, swing, _dip.X, reload);
    }

    private void OnMove(Movement.Event what, float strength)
    {
        if (what == Movement.Event.Land)
            _dip.Punch(-Math.Clamp((strength - 12) / 90, 0, 1) * 1.6 * F.Landing);
        _gun.OnMove(what);
        if (what switch { Movement.Event.Slide => Moved.Slide, Movement.Event.WallJump => Moved.WallJump, Movement.Event.Dash => Moved.Dash, Movement.Event.Hooked => Moved.Hooked, _ => (Moved?)null } is { } told)
            Match?.Tell(told);
        if (what is Movement.Event.Slide or Movement.Event.WallJump)
            Sfx.Play("whoosh", 0.3, 0.8);
        else if (what == Movement.Event.Dash)
            Sfx.Play("whoosh", 0.45);
        else if (what == Movement.Event.Hooked || what == Movement.Event.Land && strength > 40)
            Sfx.Land();
    }
}
