using System;
using System.Collections.Generic;
using System.Linq;
using Apoptosis.Rules;
using Godot;

namespace Apoptosis;

// What flies and what bursts. The host decides whom it hits.
public partial class Match
{
    private const float BoltSpeed = 52, BoltReach = 3.6f;
    private const double BoltLife = 2.2;

    private sealed class Bolt
    {
        public required int No;
        public required Vector3 At, Speed;
        public required double Harm, OrganHarm, Until;
        public required string From;
        public required Color Color;
    }

    private readonly List<Bolt> _bolts = [];
    private int _boltCount;

    public void Spit(Enemy enemy, Vector3 at)
    {
        var from = enemy.WeakSpot;
        var bolt = new Bolt
        {
            No = ++_boltCount, At = from, Speed = (at - from).Normalized() * BoltSpeed, Harm = enemy.Def.RangedDamage * Level.Harm, OrganHarm = enemy.Def.RangedOrganDamage * Level.Harm,
            Until = Now + BoltLife, From = enemy.Def.Id, Color = enemy.Color,
        };
        _bolts.Add(bolt);
        Rpc(nameof(ShowBolt), bolt.No, bolt.At, bolt.Speed, bolt.Color, (float)BoltLife);
    }

    // They fly through walls, as in Roblox. The user wants them to hit cover once the copy is complete (HANDOFF 4).
    private void RunBolts(double dt)
    {
        for (var i = _bolts.Count - 1; i >= 0; i--)
        {
            var b = _bolts[i];
            var before = b.At;
            b.At += b.Speed * (float)dt;
            var burst = 0f;
            if (Fighters.Values.FirstOrDefault(f => f.Hp > 0 && f.Body.GlobalPosition.DistanceTo(b.At) <= BoltReach) is { } struck)
            {
                Hurt(struck, b.Harm, before - b.Speed);
                burst = 3;
            }
            else if (b.At.DistanceTo(Arena.Organ) <= OrganRadius)
            {
                _state.DamageOrgan(b.OrganHarm, b.From);
                Rpc(nameof(ShowOrganHurt));
                burst = 3.5f;
            }
            if (burst > 0)
            {
                Rpc(nameof(ShowBoltGone), b.No);
                Rpc(nameof(ShowBlast), b.At, burst, b.Color);
            }
            if (burst > 0 || Now >= b.Until)
                _bolts.RemoveAt(i);
        }
    }

    /// <summary>Hurts every enemy around. Never players.</summary>
    private void Blast(Vector3 at, double radius, double harm, Color color, Fighter by)
    {
        Rpc(nameof(ShowBlast), at, (float)radius, color);
        foreach (var enemy in Enemies.Where(e => e.Middle.DistanceTo(at) <= radius).ToList())
            Harm(enemy, harm, by);
    }

    /// <summary>It goes off by itself: only players are hurt.</summary>
    public void Burst(Enemy enemy)
    {
        var at = enemy.At;
        Remove(enemy, true);
        Rpc(nameof(ShowBlast), at, (float)Tuning.Enemies.BurstRadius, enemy.Color);
        foreach (var f in Fighters.Values)
            if (f.Hp > 0 && f.Body.GlobalPosition.DistanceTo(at) <= Tuning.Enemies.BurstRadius)
                Hurt(f, enemy.Def.PlayerDamage * Level.Harm, at);
    }

    [Rpc(CallLocal = true)]
    private void ShowBolt(int no, Vector3 at, Vector3 speed, Color color, float life) => Fx.Fly(no, at, speed, color, 1.8f, life);

    [Rpc(CallLocal = true)]
    private void ShowBoltGone(int no) => Fx.Land(no);

    [Rpc(CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Unreliable)]
    private void ShowBlast(Vector3 at, float radius, Color color) => Fx.Blast(at, radius, color);
}
