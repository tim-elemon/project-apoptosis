using System;
using System.Collections.Generic;
using Apoptosis.Rules;
using Godot;
using M = Apoptosis.Rules.Tuning.Movement;

namespace Apoptosis;

/// <summary>
/// Fast momentum movement, the same rules in the same order as Roblox's Movement.luau. The origin is the middle of the
/// body, FootDrop above the ground. Knows nothing of keys, so that a replay or a bot can drive it.
/// </summary>
public partial class Movement : CharacterBody3D
{
    public const float FootDrop = 3.445f; // from the middle of the body to the ground: hip height + half the root
    private const float BodyRadius = 0.7f; // of the ground probe
    private const float WallContact = 1.7f; // closer than this the wall stops velocity
    private const int WallRays = 16;
    private const float StepDown = 1.8f; // how far below the feet the ground may drop before you leave it
    private const float Gravity = 196.2f;
    private const int PhysicsPerSecond = 240; // Roblox lets gravity work in steps this small
    private static readonly float WalkableY = Mathf.Cos(Mathf.DegToRad((float)M.WalkableSlope));

    public enum Event { Jump, Land, Slide, WallJump, Dash, Hooked }

    /// <summary>What the player wants in this step. Wish is flat.</summary>
    public readonly record struct Wish(Vector3 Direction, Vector3 Look, bool Jump, bool Slide, bool Hook = false);

    private readonly record struct Hit(Vector3 Normal, float Distance, Vector3 Velocity);

    public bool Aiming { get; set; }
    public double SpeedMult { get; set; } = 1;
    public double FallLimit { get; set; } = double.PositiveInfinity; // slowest of this and gravity
    public bool CanSwing { get; set; } // while the hook's key is held
    public event Action<Event, float>? Happened; // the strength of a landing is its fall speed

    public bool Grounded { get; private set; }
    public bool Sliding { get; private set; }
    public Vector3 Speed { get; private set; }
    public int WallSide { get; private set; } // -1 wall on the left, 1 on the right, 0 none
    public double Dashes { get; private set; } = M.Dashes;
    public bool Reeling { get; private set; }
    public bool Swinging => Reeling && _rope != null;

    private double _now;
    private Vector3 _body; // the velocity physics left us with
    private float _lastSetY, _lastY, _fallSpeed;
    private Vector3 _lastFlat, _lastPos;
    private double _lastStep = 1 / 60.0;
    private bool _jumpWasHeld;
    private double _jumpPressedAt = -1, _groundedAt = -1, _leftGroundAt = -1, _wallJumpedAt = -1, _wallSeenAt = -1, _dashUntil = -1;
    private int _wallJumps;
    private Vector3 _wallNormal = Vector3.Right, _wallVelocity, _dashDir;
    private float _dashSpeed;
    private Vector3? _launch;
    private Node3D? _reelPiece; // the flesh the hook bit into, or null for a place that keeps still
    private Vector3 _reelTo, _reelFrom; // where to, seen from that piece
    private double _reelStuck, _reelSpeed;
    private float? _rope; // its length while swinging
    private bool _hookHeld;
    private double _heldUp; // seconds spent not falling although nothing walkable is below
    private readonly PhysicsShapeQueryParameters3D _probe = new() { Shape = new SphereShape3D { Radius = BodyRadius }, CollisionMask = 1 };
    private readonly PhysicsRayQueryParameters3D _ray = new() { CollisionMask = 1 };

    public Movement()
    {
        CollisionLayer = 2;
        CollisionMask = 1;
        // Head to waist: the legs never collide, that is what lets you run up a step.
        AddChild(new CollisionShape3D { Shape = new CapsuleShape3D { Radius = 0.6f, Height = 2.9f }, Position = new Vector3(0, 0.55f, 0) });
    }

    public void Place(Vector3 at, float falling = 0)
    {
        GlobalPosition = _lastPos = at;
        _lastFlat = Speed = Vector3.Zero;
        _body = Vector3.Down * falling;
        _lastSetY = 0;
        _lastY = at.Y;
        Grounded = Sliding = Reeling = false;
        _launch = null;
    }

    /// <summary>Lets go of everything, as a dead body does.</summary>
    public void Stop() => Sliding = Reeling = false;

    /// <summary>Throws the player. The only way to do it from outside.</summary>
    public void Launch(Vector3 velocity) => _launch = velocity;

    /// <summary>Gives a dash back. False if none was missing.</summary>
    public bool Refund()
    {
        var missing = Dashes < M.Dashes;
        Dashes = Math.Min(M.Dashes, Dashes + 1);
        return missing;
    }

    /// <summary>Flies all the way to a place on a piece of flesh, at the hook's speed unless told otherwise.</summary>
    public void Reel(Node3D? piece, Vector3 to, float? speed = null)
    {
        _reelSpeed = speed ?? M.HookSpeed;
        _rope = CanSwing && speed == null && _hookHeld ? to.DistanceTo(GlobalPosition) : null;
        (_reelPiece, _reelTo) = (piece, piece?.ToLocal(to) ?? to);
        _reelStuck = 0;
        _reelFrom = GlobalPosition - Speed / 60;
        Reeling = true;
    }

    // False once the player has arrived, let go or got stuck.
    private bool ReelStep(float dt, bool letGo)
    {
        var to = (_reelPiece?.ToGlobal(_reelTo) ?? _reelTo) - GlobalPosition;
        if (_rope is { } rope)
        {
            if (letGo || !_hookHeld)
            {
                _launch = Speed + Vector3.Up * (letGo ? (float)M.JumpSpeed * 0.5f : 0);
                return false;
            }
            Swing(to, rope, dt);
            return true;
        }
        var moved = GlobalPosition.DistanceTo(_reelFrom);
        _reelFrom = GlobalPosition;
        _reelStuck = moved < _reelSpeed * dt * 0.25 ? _reelStuck + dt : 0;
        var way = to.Length() > 0.1f ? to.Normalized() : Vector3.Zero;
        if (letGo) // jumping off the rope keeps the speed
        {
            _launch = Flat(way) * (float)Math.Min(M.HookSpeed, M.MaxSpeed) + Vector3.Up * (float)Math.Max(M.JumpSpeed * 0.7, way.Y * M.MaxSpeed);
            return false;
        }
        if (to.Length() < M.HookStop || _reelStuck > 0.2)
        {
            _launch = way * (float)M.HookExit + Vector3.Up * 12;
            Happened?.Invoke(Event.Hooked, 1);
            return false;
        }
        Speed = way * (float)Math.Min(_reelSpeed, to.Length() / dt);
        Grounded = Sliding = false;
        Dashes = M.Dashes;
        _wallJumps = 0;
        _lastFlat = Vector3.Zero;
        Glide(Speed * dt);
        return true;
    }

    // Hanging from the anchor: gravity does the work, the rope only stops the body from getting further away.
    private void Swing(Vector3 to, float rope, float dt)
    {
        var velocity = Speed;
        var moved = (GlobalPosition - _reelFrom) / dt;
        _reelFrom = GlobalPosition;
        if (moved.Length() < velocity.Length() * 0.4f) // only a wall may take speed away
            velocity = moved;
        velocity += Vector3.Down * Gravity * dt + _swingWish * (float)M.SwingSteer * dt;
        var length = Math.Max(6, Math.Min(rope, to.Length()) - (float)M.SwingReel * dt);
        _rope = length;
        if (to.Length() > length)
        {
            var way = to.Normalized();
            velocity += way * Math.Max(0, Math.Min((to.Length() - length) * 10, 40) - velocity.Dot(way));
        }
        Speed = velocity.LimitLength((float)M.SwingMax);
        Grounded = Sliding = false;
        Dashes = M.Dashes;
        _wallJumps = 0;
        _lastFlat = Vector3.Zero;
        Glide(Speed * dt);
    }

    private Vector3 _swingWish;

    /// <summary>Plain walking and jumping, nothing else: while the others choose their cards.</summary>
    public bool Calm { get; set; }

    public void Dash(Wish wish)
    {
        if (Dashes < 1 || Calm)
            return;
        _dashDir = wish.Direction.IsZeroApprox() ? FlatUnit(wish.Look) : wish.Direction;
        _dashSpeed = Math.Max((float)M.DashSpeed, Flat(Speed).Length());
        _dashUntil = _now + M.DashTime;
        Dashes--;
        Happened?.Invoke(Event.Dash, 1);
    }

    public void Step(double delta, Wish want)
    {
        var dt = (float)Math.Min(delta, 0.05);
        _now += dt;
        Dashes = Math.Min(M.Dashes, Dashes + dt / M.DashRefill);
        if (Calm)
            want = want with { Slide = false };
        var wish = _swingWish = want.Direction;
        _hookHeld = want.Hook;
        if (Reeling)
        {
            Reeling = !Calm && ReelStep(dt, want.Jump && !_jumpWasHeld);
            _jumpWasHeld = want.Jump;
            if (Reeling)
                return;
        }

        // Only something in the way may take speed: then the body has not come along. A push out of a wall never adds any.
        var flown = Flat(_body);
        var moved = Flat(GlobalPosition - _lastPos) / (float)_lastStep;
        if (moved.Length() > _lastFlat.Length() * 0.5f)
            flown = _lastFlat;
        else if (flown.Length() > _lastFlat.Length())
            flown = flown.Normalized() * _lastFlat.Length();
        _lastPos = GlobalPosition;
        _lastStep = dt;
        var velocity = flown + Vector3.Up * _body.Y;
        if (_launch is { } thrown)
        {
            velocity = thrown;
            _launch = null;
            Grounded = false;
            _dashUntil = -1;
            _leftGroundAt = _now;
        }

        if (want.Jump && !_jumpWasHeld)
            _jumpPressedAt = _now;
        _jumpWasHeld = want.Jump;

        // Ground: walkable, within reach, and not just left by a jump.
        var wasGrounded = Grounded;
        var floor = FindFloor();
        var (n, floorVelocity, slopeRise, gap) = (Vector3.Up, Vector3.Zero, 0f, float.PositiveInfinity);
        var grounded = false;
        if (floor is { } f && f.Normal.Y >= WalkableY && _now - _leftGroundAt > 0.12)
        {
            (n, floorVelocity) = (f.Normal, f.Velocity);
            var rel = velocity - floorVelocity;
            slopeRise = -(rel.X * n.X + rel.Z * n.Z) / n.Y;
            gap = f.Distance - FootDrop;
            grounded = wasGrounded ? gap < StepDown : gap < 0.5f && rel.Y < slopeRise + 6;
        }
        // Wedged in a crevice or on a steep edge: whatever stops the fall counts as ground, so you can jump out.
        var blocked = _lastSetY < -8 && GlobalPosition.Y - _lastY > _lastSetY * dt * 0.4f;
        _heldUp = grounded || _now - _leftGroundAt < 0.2 ? 0 : blocked ? Math.Min(_heldUp + dt, 0.2) : Math.Max(0, _heldUp - dt);
        _lastY = GlobalPosition.Y;
        var perched = !grounded && _heldUp > 0.07;
        if (perched)
            (grounded, floorVelocity, slopeRise) = (true, Vector3.Zero, 0);
        var carry = grounded ? Flat(floorVelocity) : Vector3.Zero;
        var flat = Flat(velocity) - carry;
        if (grounded)
        {
            _groundedAt = _now;
            _wallJumps = 0;
            if (!wasGrounded)
                Happened?.Invoke(Event.Land, _fallSpeed);
        }
        else
        {
            _fallSpeed = Math.Max(0, -velocity.Y);
        }

        var walls = FindWalls();
        if (walls.Count > 0)
            (_wallSeenAt, _wallNormal, _wallVelocity) = (_now, FlatUnit(walls[0].Normal), walls[0].Velocity);

        // Horizontal velocity: dash, slide, run or air steering.
        var dashing = _now < _dashUntil;
        var sliding = grounded && want.Slide && !dashing;
        if (dashing)
        {
            // A push, not a trip: what comes next starts from this speed.
            flat = _dashDir * _dashSpeed;
            if (want.Slide)
            {
                _dashUntil = -1;
                dashing = false;
                sliding = grounded;
            }
        }
        else
        {
            flat = FlatUnit(flat) * (float)MoveMath.Bleed(flat.Length(), M.MaxSpeed, M.OverDrag, dt);
        }
        if (dashing)
        {
            // straight on
        }
        else if (sliding)
        {
            if (!Sliding)
                flat = StartSlide(flat, velocity - floorVelocity, wasGrounded ? null : floor?.Normal, want);
            var speed = (float)MoveMath.SlideSpeed(Math.Max(flat.Length(), M.SlideSpeed), flat.Length() > 1 ? slopeRise / flat.Length() : 0,
                M.SlideSpeed, M.SlideSlopePull, M.SlideDrag, M.MaxSpeed, dt);
            if (!wish.IsZeroApprox())
                flat = FromFlat(MoveMath.Steer(flat.X, flat.Z, wish.X, wish.Z, speed, M.SlideTurn, 0, dt));
            flat = FlatUnit(flat) * speed;
        }
        else if (grounded || !wish.IsZeroApprox())
        {
            var goal = (Calm ? M.HubSpeed : Aiming && grounded ? M.AimSpeed : M.RunSpeed) * SpeedMult;
            var accel = !grounded ? M.AirAccel : wish.IsZeroApprox() ? M.GroundStop : M.GroundAccel;
            flat = FromFlat(MoveMath.Steer(flat.X, flat.Z, wish.X, wish.Z, goal, accel, grounded ? M.GroundDrag : M.AirDrag, dt));
        }

        // Jumps: ground first, then walls. A held key hops off the ground but never climbs walls by itself.
        var pressed = _now - _jumpPressedAt < M.JumpBuffer;
        float? rise = null;
        if ((grounded || _now - _groundedAt < M.Coyote) && _now - _leftGroundAt > M.Coyote + 0.05 && (pressed || (M.AutoHop && want.Jump)))
        {
            rise = (float)((sliding ? M.SlideJumpSpeed : M.JumpSpeed) + Math.Max(0, floorVelocity.Y) * M.SurfaceLift);
            if (sliding || dashing)
            {
                var speed = Math.Max(flat.Length(), M.SlideSpeed);
                flat = FlatUnit(flat) * (float)Math.Max(speed, Math.Min(M.MaxSpeed, speed + M.SlideJumpBoost));
            }
            flat += carry;
            Happened?.Invoke(Event.Jump, 1);
        }
        else if (pressed && !Calm && !grounded && _now - _wallSeenAt < M.Coyote && _now - _wallJumpedAt > 0.15 && _wallJumps < M.WallJumps)
        {
            flat = FromFlat(MoveMath.WallJump(flat.X, flat.Z, _wallNormal.X, _wallNormal.Z, wish.X, wish.Z,
                M.WallJumpPush + Math.Max(0, _wallVelocity.Dot(_wallNormal)) * M.SurfaceLift, M.WallJumpSteer, M.MaxSpeed));
            rise = (float)M.WallJumpUp;
            _wallJumps++;
            _wallJumpedAt = _now;
            _wallSeenAt = -1;
            Happened?.Invoke(Event.WallJump, 1);
        }
        if (rise != null)
        {
            _jumpPressedAt = _dashUntil = -1;
            _leftGroundAt = _now;
            grounded = sliding = false;
        }

        // Never press into a wall: slide along it, and move with it when it bulges.
        var pressingWall = false;
        for (var i = 0; i < 2; i++) // twice, so leaving one side of a corner does not push into the other
        {
            foreach (var side in walls)
            {
                if (side.Distance >= WallContact)
                    continue;
                var away = FlatUnit(side.Normal);
                var bulge = away * Math.Max(0, (side.Velocity - carry).Dot(away));
                flat = FromFlat(MoveMath.Clip(flat.X - bulge.X, flat.Z - bulge.Z, away.X, away.Z)) + bulge;
                pressingWall |= wish.Dot(away) < -0.3f;
            }
        }

        var y = velocity.Y;
        if (rise is { } up)
        {
            y = up;
        }
        else if (perched)
        {
            y = -9; // keeps testing whether something still holds the player up
        }
        else if (grounded)
        {
            // Follow the slope and the moving surface, and pull down onto it when it drops away.
            y = floorVelocity.Y - (flat.X * n.X + flat.Z * n.Z) / n.Y - Math.Clamp((gap - 0.25f) * 12, 0, 24);
            flat += carry;
        }
        else if (dashing)
        {
            y = 0;
        }
        else if (pressingWall && !Calm)
        {
            y = Math.Max(y, -(float)M.WallFallSpeed);
        }
        if (rise == null && !grounded)
            y = (float)Math.Max(y, -FallLimit);
        _lastSetY = y;
        _lastFlat = flat;

        (Grounded, Sliding, Speed) = (grounded, sliding, new Vector3(flat.X, y, flat.Z));
        var right = want.Look.Cross(Vector3.Up);
        WallSide = walls.Count > 0 && !grounded && walls[0].Distance < 2.6f ? -Math.Sign(_wallNormal.Dot(right)) : 0;
        Fly(dt, grounded && !perched ? gap : null);
    }

    // Landing on a down slope turns the fall into slide speed.
    private Vector3 StartSlide(Vector3 flat, Vector3 rel, Vector3? landedOn, Wish want)
    {
        if (landedOn is { } n)
        {
            var along = Flat(rel - n * rel.Dot(n));
            if (along.Length() > flat.Length())
                flat = along;
        }
        if (flat.Length() < 8)
            flat = want.Direction.IsZeroApprox() ? FlatUnit(want.Look) : want.Direction;
        Happened?.Invoke(Event.Slide, 1);
        return flat;
    }

    // What Roblox's physics does with that velocity: legs hold the body at standing height, otherwise it falls.
    private void Fly(float dt, float? gap)
    {
        var step = Speed * dt;
        _body = Speed;
        if (gap is { } above)
        {
            step.Y -= above * (1 - Mathf.Exp(-LegStrength * dt));
        }
        else
        {
            _body.Y -= Gravity * dt;
            step.Y -= Gravity * dt * (dt + 1f / PhysicsPerSecond) / 2;
        }
        Glide(step);
    }

    // Along whatever is in the way.
    private void Glide(Vector3 step)
    {
        for (var i = 0; i < 4 && MoveAndCollide(step) is { } hit; i++)
        {
            var normal = hit.GetNormal();
            step = hit.GetRemainder().Slide(normal);
            _body -= normal * Math.Min(0, _body.Dot(normal));
        }
    }

    private const float LegStrength = 20;

    private Hit? FindFloor()
    {
        var space = GetWorld3D().DirectSpaceState;
        var ignore = new Godot.Collections.Array<Rid>();
        for (var i = 0; i < 3; i++)
        {
            _probe.Exclude = ignore;
            _probe.Transform = new Transform3D(Basis.Identity, GlobalPosition);
            _probe.Motion = Vector3.Down * (FootDrop + 3);
            var reach = space.CastMotion(_probe);
            if (reach[1] >= 1)
                return null;
            _probe.Transform = new Transform3D(Basis.Identity, GlobalPosition + _probe.Motion * reach[1]);
            _probe.Motion = Vector3.Zero;
            _probe.Margin = 0.03f;
            var touch = space.GetRestInfo(_probe);
            _probe.Margin = 0;
            if (touch.Count == 0)
                return null;
            if (reach[1] <= 0) // already inside it, so it is beside the player and not below
            {
                ignore.Add((Rid)touch["rid"]);
                continue;
            }
            var normal = (Vector3)touch["normal"];
            // Straight down to the plane that touches there: exact, where the cast itself only comes close.
            var below = (GlobalPosition - (Vector3)touch["point"]).Dot(normal) / normal.Y;
            return new Hit(normal, below, (Vector3)touch["linear_velocity"]);
        }
        return null;
    }

    // Solid surfaces around the body that are too steep to stand on, nearest first.
    private List<Hit> FindWalls()
    {
        var space = GetWorld3D().DirectSpaceState;
        var found = new List<Hit>();
        for (var i = 1; i <= WallRays; i++)
        {
            var (sin, cos) = Mathf.SinCos(i * Mathf.Tau / WallRays);
            _ray.From = GlobalPosition;
            _ray.To = GlobalPosition + new Vector3(cos, 0, sin) * (float)M.WallReach;
            var hit = space.IntersectRay(_ray);
            if (hit.Count == 0 || Math.Abs(((Vector3)hit["normal"]).Y) >= WalkableY)
                continue;
            var velocity = (hit["collider"].AsGodotObject() as StaticBody3D)?.ConstantLinearVelocity ?? Vector3.Zero;
            found.Add(new Hit((Vector3)hit["normal"], GlobalPosition.DistanceTo((Vector3)hit["position"]), velocity));
        }
        found.Sort((p, q) => p.Distance.CompareTo(q.Distance));
        return found;
    }

    private static Vector3 Flat(Vector3 v) => new(v.X, 0, v.Z);

    private static Vector3 FlatUnit(Vector3 v) => Flat(v).Length() > 0.05f ? Flat(v).Normalized() : Vector3.Zero;

    private static Vector3 FromFlat((double X, double Z) v) => new((float)v.X, 0, (float)v.Z);
}
