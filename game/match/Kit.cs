using System.Collections.Generic;
using System.Linq;
using Apoptosis.Rules;
using Godot;

namespace Apoptosis;

/// <summary>What the player's own screen reports, because it moves the body itself.</summary>
public enum Moved { Slide, SlideEnd, WallJump, Dash, Hooked, Aim, AimEnd, TrapJump }

/// <summary>
/// What one class can do beyond shooting: its ability, perks, mutations and ultimates. Only the host has these. A new one
/// is made for every life, so whatever it remembers is gone with the body.
/// </summary>
public abstract class Kit(Match match, Fighter me)
{
    protected static readonly Color Gold = Color.Color8(246, 226, 150), Blue = Color.Color8(92, 184, 255), Cyan = Color.Color8(92, 212, 232), Red = Color.Color8(255, 72, 96);

    protected Match M => match;
    protected Fighter Me => me;
    protected double Now => match.Now;
    protected bool Has(string id) => me.Owned.Contains(id) || me.Perks.Contains(id);
    protected IEnumerable<Zone> Mine(string kind) => match.Zones.Where(z => z.Owner == me && z.Kind == kind);

    /// <summary>The key was pressed; `held` for a long press.</summary>
    public abstract void Ability(Vector3 eye, Vector3 way, bool held);

    /// <summary>Level 10: seconds until the next one and how long this one lasts, or null if it cannot start.</summary>
    public abstract (double Wait, double Lasts)? Ultimate(Vector3 eye, Vector3 way);

    /// <summary>The ultimate's key while it recovers. True if that did something.</summary>
    public virtual bool Recast(Vector3 eye, Vector3 way) => false;

    public virtual void Step(double dt) { }
    public virtual void Fire(AmmoMode mode, Vector3 way) { }

    /// <summary>Firing with an empty magazine: true if the round is paid for in another way.</summary>
    public virtual bool Dry() => false;

    public virtual (int Count, double Spread) Pellets(int count, double spread) => (count, spread);

    /// <summary>A bullet or a spray on its way to `stop`. True if it needs nothing more.</summary>
    public virtual bool Shot(AmmoMode mode, Vector3 eye, Vector3 way, Vector3 stop) => false;

    /// <summary>A shot met flesh.</summary>
    public virtual void Landed(AmmoMode mode, Vector3 at) { }

    /// <summary>Changes what a direct hit does; no enemy when it heals a teammate.</summary>
    public virtual HitResult Hit(HitResult hit, Enemy? enemy) => hit;

    public virtual void Kill(Enemy enemy, bool weak) { }

    /// <summary>A hit on its way to the player: true if it does no harm.</summary>
    public virtual bool Guard(double amount) => false;

    /// <summary>An enemy bolt near the player: true if it is caught.</summary>
    public virtual bool Bolt(Vector3 at) => false;

    /// <summary>How much of the class's life drain counts.</summary>
    public virtual double Drain => 1;

    /// <summary>Studs further than usual that enemies notice the player.</summary>
    public virtual double Aggro => 0;

    /// <summary>Health a second that a trap takes from what it holds.</summary>
    public virtual double TrapHurt(Zone trap) => 0;

    public virtual void Switched() { }
    public virtual void Moved(Moved what) { }

    /// <summary>What a chip has to tell about a card or perk of this class; null for one that only flashes.</summary>
    public virtual Chips.State? Status(string id) => null;

    protected static Chips.State On(bool yes, double ends = 0) => new(yes ? 1 : 0, 1, yes ? ends : 0);

    protected Chips.State Places(string kind, int? most = null)
    {
        var mine = Mine(kind).ToList();
        return new(mine.Count, most ?? Mathf.Max(1, mine.Count), most != null || mine.Count == 0 ? 0 : mine.Max(z => z.Until));
    }

    protected bool InAir => match.Cast(me.At, Vector3.Down * (float)Tuning.Perks.HunterHeight, false) == null;

    protected List<Enemy> Near(double reach) => [.. match.Enemies.Where(e => e.At.DistanceTo(me.At) <= reach).OrderBy(e => e.At.DistanceTo(me.At))];

    public static Kit Of(Match match, Fighter me) => me.Class.Id switch
    {
        "Macrophage" => new MacrophageKit(match, me),
        "Neutrophil" => new NeutrophilKit(match, me),
        "BCell" => new BCellKit(match, me),
        _ => new NKTKit(match, me),
    };
}
