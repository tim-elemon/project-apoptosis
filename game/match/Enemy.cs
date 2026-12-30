using System;
using System.Collections.Generic;
using System.Linq;
using Apoptosis.Rules;
using Godot;
using EnemyDef = Apoptosis.Rules.Enemy;
using T = Apoptosis.Rules.Tuning.Enemies;

namespace Apoptosis;

/// <summary>
/// One pathogen: what can be hit, what is seen, and on the host how it swims and bites. The node is the hitbox; the
/// picture glides between two physics steps.
/// </summary>
public partial class Enemy : Node3D
{
    public const uint Layer = 4;
    private const float FastSwim = 4.2f, SlowSwim = 2.6f;

    private static readonly Dictionary<(string, double, string), Shape3D> Hulls = [];

    public EnemyDef Def { get; private init; } = null!;
    public int No { get; private init; }
    public float Size { get; private init; }
    public Color Color { get; private init; }
    public Vector3 At { get; set; } // where it swims; the pose bobs around it
    public Quaternion Facing { get; set => field = value.Normalized(); }
    public double Hp { get; set; }
    public double MaxHp { get; private init; }
    public Vector3 WeakSpot => ToGlobal(_weakAt);
    public Vector3 Middle => GlobalPosition;
    public float WeakSize => (float)Def.Weak[2] * Size;
    public string Species => Def.Kin ?? Def.Id; // for the B-Cell's marks
    public double Worth => Def.Worth ?? 1;

    public static string SpeciesOf(string id) => Rules.Enemies.All[id].Kin ?? id;

    public double RootUntil { get; set; }
    public double SlowUntil { get; set; }
    public double SlowFactor { get; set; } = 1;
    public Fighter? HookedBy { get; set; }
    public double? HookedAt { get; private set; }
    public bool OnHook { get; private set; } // on the rope, or stunned in front of whoever pulled it in

    public double HookUntil { get; private set; }

    public int BurnStacks { get; set; }
    public double BurnUntil { get; private set; }
    public Fighter? BurnBy { get; private set; }
    public double CrosslinkUntil { get; set; }
    public bool Webbed { get; set; } // by a trap, a net or another webbed one
    public Fighter? PinnedBy { get; set; }
    public double PinnedAt { get; set; }
    public Vector3? DragTo { get; set; } // glides there while it is rooted

    private double _lastBite, _phase = GD.RandRange(0, Math.Tau), _bittenAt = -1, _checkedAt, _now, _chargeAt = -100;
    private double? _burstAt; // it swells until then
    private bool _spat; // its last attack was a shot, or the start of a charge: it draws back
    private Vector3 _chargeWay;
    private bool _hookArrived;
    private int _hookSide, _stuck;
    private int? _hookRow; // of many that are held at once
    private Vector3 _hookFrom;
    private readonly int _height = GD.RandRange(0, 18); // how high it likes to swim
    private int _way = GD.Randf() < 0.5f ? -1 : 1; // round obstacles
    private Level _level = null!;
    private Vector3 _weakAt, _checked;
    private Transform3D _from;
    private Node3D _picture = null!;
    private readonly List<(Node3D Part, Vector3 Joint, float Shift, Transform3D Home)> _tails = [];
    private MeshInstance3D _bar = null!;
    private double _wag;
    private float _barShown = -1;
    private Color _barColor;

    public static Enemy Create(EnemyDef def, int no, Vector3 at, Vector3 lookAt, Level level, double now)
    {
        var hp = Math.Round(def.Hp * level.Health, MidpointRounding.AwayFromZero);
        var facing = at.DistanceTo(lookAt) > 0.1f ? Look(lookAt - at) : Quaternion.Identity;
        return new Enemy
        {
            Name = $"Enemy{no}", Def = def, No = no, Size = (float)def.SizeScale, Hp = hp, MaxHp = hp, _level = level, At = at, Facing = facing,
            Color = new Color((float)def.Color[0], (float)def.Color[1], (float)def.Color[2]), _checked = at, _checkedAt = now, _now = now,
        };
    }

    private static Quaternion Look(Vector3 way) =>
        Basis.LookingAt(way, Math.Abs(way.Normalized().Y) > 0.999f ? Vector3.Right : Vector3.Up).GetRotationQuaternion();

    public override void _Ready()
    {
        var weakSize = (float)Def.Weak[2] * Size;
        _weakAt = new Vector3(0, (float)Def.Weak[0], -(float)Def.Weak[1]) * Size;
        var body = new StaticBody3D { CollisionLayer = Layer, CollisionMask = 0 };
        AddChild(body);
        var box = Def.Body;
        body.AddChild(new CollisionShape3D
        {
            Shape = box.Length == 1 ? new SphereShape3D { Radius = (float)box[0] * Size / 2 } : new BoxShape3D { Size = new Vector3((float)box[0], (float)box[1], (float)box[2]) * Size },
        });
        if (Def.Tail) // wagging tails always count as hit
            body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(2.2f, 1.8f, 4.4f) * Size }, Position = new Vector3(0, 0, 3.6f * Size) });
        var weak = new StaticBody3D { Name = "Weak", CollisionLayer = Layer, CollisionMask = 0, Position = _weakAt };
        weak.AddChild(new CollisionShape3D { Shape = new SphereShape3D { Radius = weakSize / 2 } });
        AddChild(weak);

        _picture = Models.Load(Def.Asset);
        _picture.TopLevel = true;
        foreach (var part in _picture.GetChildren().Cast<MeshInstance3D>().ToList())
        {
            part.Transform = new Transform3D(part.Basis.Scaled(Vector3.One * Size), part.Position * Size);
            Models.Dim(part);
            var key = (Def.Asset, Def.SizeScale, part.Name.ToString());
            if (!Hulls.TryGetValue(key, out var hull))
                Hulls[key] = hull = new ConvexPolygonShape3D { Points = [.. part.Mesh.CreateConvexShape().Points.Select(p => part.Transform * p)] };
            body.AddChild(new CollisionShape3D { Shape = hull });
            if (part.Name.ToString().Contains("tail") || part.Name == "flagellum")
            {
                var middle = (part.Transform * part.GetAabb()).GetCenter();
                // Two tails kick in turn.
                _tails.Add((part, new Vector3(0, 0, -middle.Z * 0.35f), _tails.Count % 2 == 1 ? Mathf.Pi : 0, part.Transform));
            }
        }
        // The glowing knot of DNA shows where to aim; the skin around it is as large as what counts.
        var knot = Models.Prop("nucleoid");
        Models.Dim(knot, 0.7f);
        var box3 = knot.GetAabb();
        var scale = weakSize * 0.92f / Math.Max(box3.Size.X, box3.Size.Y);
        knot.Transform = new Transform3D(Basis.Identity.Scaled(Vector3.One * scale), _weakAt + Vector3.Forward * weakSize * 0.3f - box3.GetCenter() * scale);
        _picture.AddChild(knot);
        var skin = Fx.Skin(Color.Color8(255, 224, 118));
        skin.Scale = Vector3.One * weakSize;
        skin.Position = _weakAt;
        _picture.AddChild(skin);
        AddChild(_picture);
        AddBar();
        Pose(false);
        _from = GlobalTransform;
    }

    // --- The host's side ------------------------------------------------------------------------------------------------

    public void Hook(Fighter by, int side, int? row, double now)
    {
        (OnHook, _hookArrived, HookedBy, HookedAt, _hookSide, _hookRow, _hookFrom) = (true, false, by, now, side, row, At);
        HookUntil = now + 5; // gives up if it cannot catch the player
    }

    /// <summary>It died, and the hook had only just let go of it.</summary>
    public bool QuickKill(Fighter by, double now) => HookedBy == by && CombatMath.ShouldRefundHook(HookedAt, now);

    public void Slow(double until, double factor)
    {
        SlowUntil = Math.Max(SlowUntil, until);
        SlowFactor = Math.Min(SlowFactor, factor);
    }

    public void Burn(int stacks, double until, Fighter by) => (BurnStacks, BurnUntil, BurnBy) = (stacks, until, by);

    /// <summary>Stuck in a web until then, and slow for a while after.</summary>
    public void Web(double until)
    {
        RootUntil = Math.Max(RootUntil, until);
        Slow(until + CombatMath.TrapSlowDuration, 0.35);
        Webbed = true;
    }

    /// <summary>Throws it back from a place. It glides there and is let go on arrival.</summary>
    public void Shove(Vector3 from, float studs, double now)
    {
        var away = new Vector3(At.X - from.X, 0, At.Z - from.Z);
        DragTo = At + (away.Length() > 0.1f ? away.Normalized() : Vector3.Right) * studs + Vector3.Up * 4;
        RootUntil = Math.Max(RootUntil, now + 0.35);
    }

    /// <summary>One step of the host's clock.</summary>
    public void Step(Match match, double dt, double now)
    {
        _from = GlobalTransform;
        _now = now;
        if (BurnStacks > 0 && now < BurnUntil)
        {
            if (match.Harm(this, BurnStacks * CombatMath.BurnDpsPerStack * dt, BurnBy))
                return;
        }
        else
        {
            BurnStacks = 0;
        }
        var held = OnHook && Reel(match, (float)dt, now);
        if (Hp <= 0)
            return; // the barb finished it
        if (DragTo is { } drag)
        {
            var to = drag - At;
            At += to * Math.Min(1, (float)(CombatMath.PinDragSpeed * dt) / Math.Max(to.Length(), 0.01f));
            if (to.Length() < 4 || RootUntil <= now)
                DragTo = null;
        }
        var rooted = held || RootUntil > now;
        var slowed = SlowUntil > now;
        _phase += dt * (Def.Rod ? FastSwim : SlowSwim) * (rooted ? 2.8 : slowed ? 0.5 : 1);
        if (held)
        {
            Pose(true);
            return;
        }
        var prey = match.Prey(this);
        var goal = prey?.At ?? match.Arena.Organ;
        var near = prey == null ? float.PositiveInfinity : At.DistanceTo(goal);
        if (Def.Trait == Trait.Burst)
        {
            if (_burstAt == null && near <= T.BurstReach)
                _burstAt = now + T.BurstFuse;
            if (now >= _burstAt)
            {
                match.Burst(this);
                return;
            }
        }
        else if (Def.Trait == Trait.Charge)
        {
            if (!rooted && near <= T.ChargeReach && now - _chargeAt >= T.ChargeWait)
                (_chargeAt, _bittenAt, _spat) = (now, now, true);
            if (now - _chargeAt < T.ChargeAim && prey != null)
                _chargeWay = (goal - At).Normalized();
        }
        if (!rooted)
            Swim(match, goal, prey != null, (float)dt, now, slowed);
        Pose(rooted);

        if (Def.AttackKind == AttackKind.Ranged && At.DistanceTo(goal) <= Def.RangedRange)
        {
            if (now - _lastBite >= Def.AttackCooldown)
            {
                (_lastBite, _bittenAt, _spat) = (now, now, true);
                match.Spit(this, goal);
            }
        }
        else if (prey != null && At.DistanceTo(prey.At) <= 9.5f)
        {
            if (now - _lastBite >= Def.AttackCooldown)
            {
                (_lastBite, _bittenAt, _spat) = (now, now, false);
                match.Hurt(prey, Def.PlayerDamage * _level.Harm, At);
            }
        }
        else if (prey == null && At.DistanceTo(match.Arena.Organ) <= Match.OrganRadius)
        {
            match.ReachOrgan(this, Def.OrganDamage * _level.Harm);
        }
    }

    // --- On the screens of the others ---------------------------------------------------------------------------------------

    private Vector3 _goal;
    private Quaternion _goalFacing = Quaternion.Identity;
    private double _goalIn;

    /// <summary>Everything about it that changes, in Match's packet of nine numbers.</summary>
    public void Write(Span<float> row)
    {
        var turn = Facing.W < 0 ? -Facing : Facing; // so that W need not be sent
        var state = (RootUntil > _now ? 1 : 0) + (SlowUntil > _now ? 2 : 0) + (OnHook ? 4 : 0) + (_now - _bittenAt < 0.12 ? 8 : 0) + (_spat ? 16 : 0) + (_burstAt != null ? 32 : 0);
        (row[0], row[1], row[2], row[3], row[4], row[5], row[6], row[7], row[8]) = (No, At.X, At.Y, At.Z, turn.X, turn.Y, turn.Z, (float)Hp, state);
    }

    public void Read(ReadOnlySpan<float> row, double every)
    {
        _goal = new Vector3(row[1], row[2], row[3]);
        var turn = new Vector3(row[4], row[5], row[6]);
        _goalFacing = new Quaternion(turn.X, turn.Y, turn.Z, MathF.Sqrt(Math.Max(0, 1 - turn.LengthSquared())));
        _goalIn = every;
        Hp = row[7];
        var state = (int)row[8];
        RootUntil = (state & 1) != 0 ? _now + every * 3 : 0;
        SlowUntil = (state & 2) != 0 ? _now + every * 3 : 0;
        OnHook = (state & 4) != 0;
        _spat = (state & 16) != 0;
        if ((state & 32) != 0)
            _burstAt ??= _now + T.BurstFuse;
        if ((state & 8) != 0 && _now - _bittenAt > 0.3)
            _bittenAt = _now;
    }

    /// <summary>One step towards where the host last saw it.</summary>
    public void Follow(double dt, double now)
    {
        _from = GlobalTransform;
        _now = now;
        var rooted = OnHook || RootUntil > now;
        _phase += dt * (Def.Rod ? FastSwim : SlowSwim) * (rooted ? 2.8 : SlowUntil > now ? 0.5 : 1);
        if (_goalIn > 0)
        {
            var share = (float)Math.Min(1, dt / _goalIn);
            At = At.Lerp(_goal, share);
            Facing = Facing.Slerp(_goalFacing.Normalized(), share);
            _goalIn -= dt;
        }
        Pose(rooted);
    }

    // Pulls it all the way to the face of whoever threw the hook and holds it there. False once it is free again.
    private bool Reel(Match match, float dt, double now)
    {
        if (HookedBy is not { Hp: > 0 } by || now > HookUntil)
        {
            OnHook = false;
            HookedBy = HookedBy is { Hp: > 0 } ? HookedBy : null;
            (_checked, _checkedAt) = (At, now);
            return false;
        }
        var length = (float)(Def.Body.Length > 2 ? Def.Body[2] : Def.Body[0]) * Size / 2;
        var goal = by.Face + by.Look * (length + (float)(CombatMath.NktHookFaceGap + (_hookRow != null ? Tuning.Perks.GripGap : 0)))
            + by.Look.Cross(Vector3.Up) * _hookSide * (float)Def.Body[0] * Size * 1.2f
            + Vector3.Up * (_hookRow ?? 0) * (float)Def.Body[Def.Body.Length > 2 ? 1 : 0] * Size * 1.2f;
        var step = (float)CombatMath.NktHookPullSpeed * dt;
        var to = goal - At;
        At += to * Math.Min(1, step / Math.Max(to.Length(), 0.01f));
        if (At.DistanceTo(by.Face) > 0.5f)
            Facing = Look(by.Face - At);
        HookedAt = now; // the window for a refund starts when it is let go
        if (!_hookArrived && to.Length() <= step + 1)
        {
            _hookArrived = true;
            HookUntil = now + CombatMath.NktHookHold;
            RootUntil = Math.Max(RootUntil, HookUntil);
            (by.MovedAt, by.HookAt, by.ChokeUntil) = (now, now, now + Tuning.Perks.ChokeTime);
            if (by.Owned.Contains("serrated_barb"))
            {
                match.Flash(by, "serrated_barb");
                match.Show(nameof(Match.ShowImpact), At, Color.Color8(255, 72, 96), true);
                match.Harm(this, Math.Min(CombatMath.NktBarbMax, At.DistanceTo(_hookFrom) * CombatMath.NktBarbPerStud), by);
            }
            match.Sync(by);
        }
        return true;
    }

    private void Swim(Match match, Vector3 goal, bool hunting, float dt, double now, bool slowed)
    {
        // A tumor cell never swims, it only turns.
        var aiming = _burstAt != null || now - _chargeAt < T.ChargeAim || Def.Speed == 0;
        var charging = !aiming && now - _chargeAt < T.ChargeAim + T.ChargeTime;
        var speed = charging ? T.ChargeSpeed : Def.Speed * _level.Speed * (0.86 + 0.22 * Math.Sin(now * 3.8 + _phase));
        if (slowed)
            speed *= SlowFactor;
        else
            SlowFactor = 1;
        if (match.Zones.Exists(z => z.Kind == "MucusTrap" && z.At.DistanceTo(At) <= z.Radius))
            speed *= Classes.Macrophage.Modes["Cytokine"].SlowFactor;
        var flat = new Vector2(goal.X - At.X, goal.Z - At.Z).Length();
        if (flat > Tuning.Waves.FarFrom)
            speed *= Tuning.Waves.FarSpeed;
        var height = hunting ? goal.Y + 2.2f : goal.Y + Math.Clamp(flat * 0.25f, 0, _height);
        var way = new Vector3(goal.X - At.X, height - At.Y, goal.Z - At.Z);
        if (charging)
            way = _chargeWay * 40; // straight on, even past the player
        var stop = Def.AttackKind == AttackKind.Ranged ? Def.RangedRange * 0.65 : hunting ? T.BiteFrom : 3.2;
        if (aiming || !charging && (At.DistanceTo(goal) <= stop || way.Length() <= 3.2f))
        {
            // Close enough, or aiming. Standing still on purpose is not being stuck.
            (_checked, _checkedAt) = (At, now);
            if (At.DistanceTo(goal) > 0.1f)
                Facing = Facing.Slerp(Look(goal - At), Math.Min(1, dt * 8));
            return;
        }
        var (x, y, z) = CombatMath.SteerAroundObstacles(At.X, At.Y, At.Z, way.X, way.Y, way.Z, match.Arena.Obstacles, _way);
        var move = new Vector3((float)x, (float)y, (float)z);
        var next = At + move * (float)speed * dt;
        next.Y = Math.Clamp(next.Y, match.Arena.FloorAt(next.X, next.Z) + 3.6f * Size, match.Arena.WallHeight - 10);
        Facing = Facing.Slerp(Look(move), Math.Min(1, dt * 6.5f));
        At = next;
        if (now - _checkedAt < 1.1)
            return;
        if (next.DistanceTo(_checked) >= 2.2f)
        {
            _stuck = 0;
        }
        else
        {
            _way = -_way;
            switch (++_stuck)
            {
                case 1:
                    At += Vector3.Up * 10;
                    break;
                case 2:
                    var ahead = (match.Arena.Organ - next).Normalized();
                    At += ahead * 10 + new Vector3(-ahead.Z, 0, ahead.X).Normalized() * _way * 14 + Vector3.Up * 16;
                    break;
                default:
                    At = match.FreeHole();
                    _stuck = 0;
                    break;
            }
            _from.Origin = At; // it appears there, it does not fly
        }
        (_checked, _checkedAt) = (At, now);
    }

    private void Pose(bool rooted)
    {
        var (up, pitch, sway, roll) = CombatMath.SampleSwimPose(_phase, Def.Rod, rooted);
        GlobalTransform = new Transform3D(new Basis(Facing) * Basis.FromEuler(new Vector3((float)pitch, (float)sway, (float)roll), EulerOrder.Xyz), At + Vector3.Up * (float)up);
        foreach (var child in GetChildren()) // or shots of this step would meet the last one
            (child as StaticBody3D)?.ForceUpdateTransform();
    }

    // --- What is seen ---------------------------------------------------------------------------------------------------

    public override void _Process(double delta)
    {
        var rooted = RootUntil > _now || OnHook;
        var slowed = SlowUntil > _now;
        _wag += delta * (Def.Rod ? FastSwim : SlowSwim) * (rooted ? 2.8 : slowed ? 0.5 : 1);
        var at = _from.InterpolateWith(GlobalTransform, (float)Engine.GetPhysicsInterpolationFraction());
        var age = (_now - _bittenAt) / 0.35;
        if (age is >= 0 and < 1)
        {
            var lunge = (float)Math.Sin(age * Math.PI);
            at *= _spat ? new Transform3D(new Basis(Vector3.Right, lunge * 0.16f), new Vector3(0, 0, lunge * 1.45f))
                : new Transform3D(new Basis(Vector3.Right, -lunge * 0.24f), new Vector3(0, lunge * 0.65f, -lunge * 2.2f));
        }
        if (_burstAt is { } then) // swells and trembles until it goes off
        {
            var full = (float)Math.Clamp(1 - (then - _now) / T.BurstFuse, 0, 1);
            at *= new Transform3D(new Basis(Vector3.Back, Mathf.Sin(Time.GetTicksMsec() * 0.06f) * 0.12f * full).Scaled(Vector3.One * (1 + 0.45f * full)), Vector3.Zero);
        }
        _picture.GlobalTransform = at;
        var far = rooted ? 0.1f : 0.2f;
        foreach (var (part, joint, shift, home) in _tails)
        {
            var wag = new Basis(Vector3.Right, -Mathf.Cos((float)_wag * 1.6f + shift) * far * 0.45f) * new Basis(Vector3.Up, Mathf.Sin((float)_wag * 2.1f + shift) * far);
            part.Transform = new Transform3D(wag, joint) * new Transform3D(Basis.Identity, -joint) * home;
        }
        _bar.GlobalPosition = at * _weakAt + Vector3.Up * (1.85f * Size + 1.6f);
        if (_ring is { Visible: true })
            _ring.GlobalPosition = at * _weakAt;
        if (_gem is { Visible: true })
            _gem.GlobalPosition = at.Origin + Vector3.Up * (1.6f * Size + 1);
        ShowBar(rooted, slowed);
    }

    // Drawn over everything, flesh too: 0 the ring of Perfect Match, 1 the gem of Clonal Strike.
    private MeshInstance3D? _ring, _gem;
    private static readonly QuadMesh Quad = new();
    private static Shader? _signLook, _glowLook;

    private MeshInstance3D Sign(int kind, Color color)
    {
        var look = new ShaderMaterial { Shader = _signLook ??= GD.Load<Shader>("res://game/match/sign.gdshader"), RenderPriority = 3 };
        look.SetShaderParameter("kind", kind);
        look.SetShaderParameter("color", Fx.Numbers(color));
        var sign = new MeshInstance3D { Mesh = Quad, MaterialOverride = look, TopLevel = true, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(-Vector3.One * 20, Vector3.One * 40) };
        AddChild(sign);
        return sign;
    }

    /// <summary>A golden ring on the weak spot.</summary>
    public void Ring(bool on)
    {
        if (on)
            _ring ??= Sign(0, Cream);
        if (_ring != null)
            _ring.Visible = on;
    }

    /// <summary>A small gem over it: marked.</summary>
    public void Gem(bool on)
    {
        if (on)
            _gem ??= Sign(1, Cyan);
        if (_gem != null)
            _gem.Visible = on;
    }

    private Color? _glow;

    /// <summary>Shines through walls in this colour, or not at all.</summary>
    public void Glow(Color? color)
    {
        if (color == _glow)
            return;
        _glow = color;
        ShaderMaterial? look = null;
        if (color is { } c)
        {
            look = new ShaderMaterial { Shader = _glowLook ??= GD.Load<Shader>("res://game/match/glow.gdshader"), RenderPriority = 2 };
            look.SetShaderParameter("color", Fx.Numbers(c));
        }
        foreach (var part in _picture.GetChildren().OfType<MeshInstance3D>())
            part.MaterialOverlay = look;
    }

    private static readonly Color Green = Color.Color8(92, 222, 134), Amber = Color.Color8(239, 200, 92), Red = Color.Color8(232, 68, 88),
        Cream = Color.Color8(239, 222, 152), Cyan = Color.Color8(92, 212, 232);

    private void ShowBar(bool rooted, bool slowed)
    {
        var share = (float)Math.Clamp(Hp / Math.Max(1, MaxHp), 0, 1);
        var color = rooted ? Cream : slowed ? Cyan : share > 0.5f ? Green : share > 0.25f ? Amber : Red;
        if (share == _barShown && color == _barColor)
            return;
        (_barShown, _barColor) = (share, color);
        _bar.SetInstanceShaderParameter("share", share);
        _bar.SetInstanceShaderParameter("fill", Fx.Numbers(color));
    }

    private static readonly QuadMesh BarQuad = new() { Size = new Vector2(7.6f, 1.85f) };
    private static ShaderMaterial? _barLook;

    // Name and health above it, seen up to 85 studs away and never through walls.
    private void AddBar()
    {
        _barLook ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://game/match/health_bar.gdshader") };
        _bar = new MeshInstance3D { Mesh = BarQuad, MaterialOverride = _barLook, TopLevel = true, VisibilityRangeEnd = 85, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        _bar.SetInstanceShaderParameter("dark", Fx.Numbers(Color.Color8(24, 15, 20)));
        _bar.SetInstanceShaderParameter("rim", Fx.Numbers(Color.Color8(118, 44, 58)));
        // As large as fits its plate.
        var font = GD.Load<Font>("res://assets/fonts/FredokaOne-Regular.ttf");
        var pixel = Math.Min(0.0125f, 7.2f / font.GetStringSize(Def.Label, fontSize: 64).X);
        _bar.AddChild(new Label3D
        {
            Text = Def.Label, Font = font, FontSize = 64, OutlineSize = 10, PixelSize = pixel, Position = new Vector3(0, 0.48f, 0), Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            Modulate = Fx.Shown(Color.Color8(248, 240, 228)).LinearToSrgb(), OutlineModulate = Color.Color8(18, 11, 14), RenderPriority = 2, OutlineRenderPriority = 1, Shaded = false, VisibilityRangeEnd = 85,
        });
        AddChild(_bar);
    }
}
