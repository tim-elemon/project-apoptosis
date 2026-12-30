using System;
using System.Collections.Generic;
using Godot;

namespace Apoptosis;

/// <summary>The ropes and claws of all grappling hooks, and my own flight along one.</summary>
public partial class Hooks : Node3D
{
    private const float ClawSpeed = 700;
    private static readonly Color Rope = Color.Color8(255, 148, 138);

    private sealed class Thrown
    {
        public required Fighter Owner;
        public required MeshInstance3D Claw;
        public required Vector3 At; // seen from the piece, if there is one
        public required Node3D? Piece;
        public required Enemy? Enemy;
        public required bool Holds;
        public required double Flight;
        public double Age;
        public bool Bit;
    }

    private Match _match = null!;
    private Player _player = null!;
    private readonly List<Thrown> _thrown = [];

    public static Hooks Create(Match match, Player player)
    {
        var hooks = new Hooks { Name = "Hooks", _match = match, _player = player, ProcessPriority = 10 };
        match.Hooked += hooks.Throw;
        return hooks;
    }

    private bool Mine(Fighter f) => f == _match.Me;

    public Vector3 Hand(Fighter f) => Mine(f)
        ? _player.Eyes.GlobalTransform * new Vector3(0.78f, -0.55f, -2.6f)
        : f.Body.GlobalPosition + f.Look.Cross(Vector3.Up) + f.Look * 2 + Vector3.Up * 0.6f;

    private void Throw(Fighter owner, Vector3 at, Enemy? enemy, bool holds)
    {
        var from = Hand(owner);
        Node3D? piece = null;
        var anchor = at;
        if (holds && enemy == null)
        {
            // The flesh moves, so hold on to the piece of it that was hit.
            var way = at - from;
            if (_match.Cast(from, way.Normalized() * (way.Length() + 10), false) is { } hit && hit.At.DistanceTo(at) < 14)
            {
                piece = hit.What;
                anchor = piece.ToLocal(hit.At);
                // Stop where the body fits, not inside the surface, or a grazing shot snags on the way.
                if (Mine(owner))
                    _player.Body.Reel(piece, hit.At + hit.Normal * (1.6f + 1.6f * Math.Abs(hit.Normal.Y)));
            }
            else if (Mine(owner))
            {
                _player.Body.Reel(null, at - way.Normalized() * 3);
            }
        }
        var first = !_thrown.Exists(h => h.Owner == owner && h.Age == 0);
        var claw = Models.Prop("claw");
        claw.Scale = Vector3.One * 1.5f;
        AddChild(claw);
        _thrown.Add(new Thrown { Owner = owner, Claw = claw, At = anchor, Piece = piece, Enemy = enemy, Holds = holds, Flight = Math.Max(0.05, from.DistanceTo(at) / ClawSpeed) });
        if (Mine(owner) && first) // Death Grip throws many at once
            Sfx.Play("hook", 0.5);
    }

    public override void _Process(double delta)
    {
        for (var i = _thrown.Count - 1; i >= 0; i--)
        {
            var h = _thrown[i];
            if (!IsInstanceValid(h.Owner.Body)) // left the match
            {
                h.Claw.QueueFree();
                _thrown.RemoveAt(i);
                continue;
            }
            h.Age += delta;
            var reeling = Mine(h.Owner) && _player.Body.Reeling;
            var hand = Hand(h.Owner);
            var gone = h.Enemy != null && !IsInstanceValid(h.Enemy);
            var goal = gone ? hand : h.Enemy?.Middle ?? h.Piece?.ToGlobal(h.At) ?? h.At;
            var done = gone || h.Age > 5 && !reeling;
            if (h.Enemy != null)
                done |= gone || h.Age > 0.4 && h.Enemy.HookedBy != h.Owner || h.Age > 0.4 && !h.Enemy.OnHook;
            else if (!h.Holds)
                done |= h.Age > h.Flight * 2;
            else if (Mine(h.Owner))
                done |= !reeling;
            else
                done |= hand.DistanceTo(goal) < 8;
            if (done)
            {
                h.Claw.QueueFree();
                _thrown.RemoveAt(i);
                continue;
            }
            var way = h.Age / h.Flight;
            if (way > 1 && !h.Holds)
                way = 2 - way;
            var tip = hand.Lerp(goal, (float)Math.Clamp(way, 0, 1));
            if (h.Holds && way >= 1 && !h.Bit)
            {
                h.Bit = true;
                Fx.Splats(goal, Rope, 8, 1.2f, 26);
                Fx.OpenRing(goal, Rope, 3.4f, 0.24f);
            }
            var line = hand.DistanceTo(goal) > 0.1f ? (goal - hand).Normalized() : Vector3.Back;
            var turn = Basis.LookingAt(line, Math.Abs(line.Y) > 0.99f ? Vector3.Right : Vector3.Up);
            // The rope whips while it flies and goes taut once it bites.
            var slack = (float)Math.Max(0, 1 - h.Age / (h.Flight + 0.25)) * 5;
            var bend = slack > 0 ? hand.DistanceTo(tip) * 0.3f : 0;
            var whip = (float)Math.Sin(h.Age * 40) * 0.12f * slack;
            Fx.Strand(hand, hand + (line * Mathf.Cos(whip) + turn.Y * Mathf.Sin(whip)) * bend, tip - line * bend, tip, Rope, 0.5f);
            h.Claw.GlobalTransform = new Transform3D(turn.Scaled(Vector3.One * 1.5f), tip);
        }
    }
}
