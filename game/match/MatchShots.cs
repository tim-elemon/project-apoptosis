using System;
using System.Collections.Generic;
using System.Linq;
using Apoptosis.Rules;
using Godot;
using C = Apoptosis.Rules.CombatMath;
using P = Apoptosis.Rules.Tuning.Perks;

namespace Apoptosis;

// What a shot does, from the trigger to the last card that a kill sets off. The order is Roblox's: it decides which card sees what.
public partial class Match
{
    internal static readonly string[] HitKinds = ["hit", "weakpoint", "kill", "weakpoint_kill"];
    private const float LobFall = 70;
    private static readonly Color Cyan = Color.Color8(92, 212, 232), Split = Color.Color8(92, 238, 255), Red = Color.Color8(255, 72, 96), Blue = Color.Color8(92, 184, 255);

    public void Fire(Vector3 eye, Vector3 way) => RpcId(Host, nameof(AskFire), eye, way);

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true)]
    private void AskFire(Vector3 eye, Vector3 way)
    {
        if (Asking is not { } me || !Fighting || !way.IsFinite() || !eye.IsFinite() || way.Length() < 0.01f || eye.DistanceTo(me.Face) > FurthestEye || Now < me.ReloadUntil)
            return;
        if (C.AcceptShot(Now, me.LastShot, me.FireCooldown(Now)) is not { } time)
            return;
        var free = Now < me.BloodlustUntil;
        if (!free && me.Ammo <= 0 && !(free = me.Kit.Dry()))
        {
            StartReload(me);
            return;
        }
        var mode = me.Mode;
        me.LastShot = time;
        way = way.Normalized();
        me.Kit.Fire(mode, way);
        if (!free)
        {
            me.Ammo--;
            if (me.Ammo <= 0 && !me.Perks.Contains("blood_price"))
                StartReload(me);
            Sync(me);
        }

        var side = way.Cross(Vector3.Up).Length() > 0.01f ? way.Cross(Vector3.Up).Normalized() : Vector3.Right;
        var up = side.Cross(way);
        var hit = Cast(eye, way * (float)mode.Range, true, me);
        var stop = hit?.At ?? eye + way * (float)mode.Range;
        var muzzle = eye.DistanceTo(stop) > 5 ? eye + way * 3 + side * 0.45f - up * 0.32f : eye + way * 1.2f;
        if (mode.Id == "Cytokine" && me.Kit is MacrophageKit { Echoes: true })
        {
            Beam(me, mode, eye, way);
        }
        else if (mode.Lob is { } speed)
        {
            Lob(me, mode, eye, way * (float)speed);
        }
        else if (mode.Cone is { } cone)
        {
            Spray(me, mode, eye, way, cone);
            me.Kit.Shot(mode, eye, way, stop);
        }
        else if (mode.Pellets is { } pellets)
        {
            Shell(me, mode, eye, way, side, up, muzzle, stop, pellets);
        }
        else
        {
            Bullet(me, mode, eye, way, muzzle, stop, hit);
        }
    }

    // --- The kinds of shots ----------------------------------------------------------------------------------------------

    private void Bullet(Fighter me, AmmoMode mode, Vector3 eye, Vector3 way, Vector3 muzzle, Vector3 stop, (Vector3 At, Vector3 Normal, Node3D What)? hit)
    {
        var color = ColorOf(mode);
        var banks = me.Perks.Contains("bank_shot");
        Rpc(nameof(ShowShot), me.Id, muzzle, new[] { stop }, color);
        if (me.Kit.Shot(mode, eye, way, stop))
            return;
        if (banks && hit is { } wall && EnemyOf(hit) == null)
        {
            me.Kit.Landed(mode, stop);
            eye = stop + wall.Normal * 0.3f;
            way = way.Bounce(wall.Normal);
            hit = Cast(eye, way * (float)mode.Range, true, me);
            if (EnemyOf(hit) == null) // it would miss: turn to the enemy closest to its path, if one is close enough to it
            {
                var (path, best) = (way, (float)P.BankSeek);
                foreach (var other in Enemies)
                {
                    var to = other.Middle - eye;
                    if (to.Length() <= mode.Range && to.Normalized().Dot(path) > best && Cast(eye, to, false) == null)
                        (best, way) = (to.Normalized().Dot(path), to.Normalized());
                }
                if (way != path)
                    hit = Cast(eye, way * (float)mode.Range, true, me);
            }
            stop = hit?.At ?? eye + way * (float)mode.Range;
            ((BCellKit)me.Kit).Banked = true;
            Streak(eye, stop, color, (float)P.BankWidth, (float)P.BankLinger);
        }
        var enemy = EnemyOf(hit);
        if (enemy == null && me.Owned.Contains("adrenal_siphon"))
            Heal(me, -C.AdrenalMissHp);
        if (hit == null)
            return;
        if (Fighters.Values.FirstOrDefault(f => f.Body == hit.Value.What.GetParent()) is { } ally)
        {
            if (mode.Id == "Repair")
                Mend(me, mode, ally, stop);
            return;
        }
        if (enemy == null)
        {
            me.Kit.Landed(mode, stop);
            return;
        }
        if (mode.Id == "Repair")
            return;
        var weak = hit.Value.What.Name == "Weak";
        Rpc(nameof(ShowImpact), stop, color, weak);
        if (mode.SplashRadius > 0)
            Report(me, Splash(me, mode, enemy.Middle, enemy, weak), weak);
        else
            Feedback(me, Land(enemy, me, mode, weak));
    }

    // All pellets fly at once, so each finds its enemy before any of them does damage.
    private void Shell(Fighter me, AmmoMode mode, Vector3 eye, Vector3 way, Vector3 side, Vector3 up, Vector3 muzzle, Vector3 stop, int count)
    {
        var color = ColorOf(mode);
        (count, var spread) = me.Kit.Pellets(count, mode.SpreadRad ?? 0.09);
        var hits = new List<(Enemy Enemy, bool Weak)>();
        var ends = new Vector3[count];
        for (var i = 0; i < count; i++)
        {
            var flight = (way + side * (GD.Randf() * 2 - 1) * (float)spread + up * (GD.Randf() * 2 - 1) * (float)spread).Normalized() * (float)mode.Range;
            var hit = Cast(eye, flight, true, me);
            ends[i] = hit?.At ?? eye + flight;
            if (EnemyOf(hit) is not { } enemy)
                continue;
            var weak = hit!.Value.What.Name == "Weak";
            hits.Add((enemy, weak));
            Rpc(nameof(ShowImpact), ends[i], color, weak);
        }
        Rpc(nameof(ShowShot), me.Id, muzzle, ends, color);
        var last = hits.Count > 0 ? hits[^1].Enemy.Middle : stop;
        var killed = false;
        foreach (var (enemy, weak) in hits)
            if (enemy.Hp > 0) // an earlier pellet
                killed |= Strike(enemy, Resolve(me, mode, enemy, weak), me, mode, false);
        if (me.Owned.Contains("point_blank_fury") && hits.Count == count)
        {
            var struck = hits.Select(h => h.Enemy).ToHashSet();
            for (var i = 0; i < C.NktFuryChains; i++)
            {
                if (Enemies.Where(e => !struck.Contains(e) && e.Middle.DistanceTo(last) < C.NktFuryReach).MinBy(e => e.Middle.DistanceTo(last)) is not { } next)
                    break;
                Flash(me, "point_blank_fury");
                Rpc(nameof(ShowChain), last, next.Middle, color);
                Rpc(nameof(ShowImpact), next.Middle, color, true);
                var hit = Resolve(me, mode, next, false);
                struck.Add(next);
                last = next.Middle;
                killed |= Strike(next, hit with { Damage = Math.Floor(hit.Damage * count * C.NktFuryFrac) }, me, mode, true);
            }
        }
        Report(me, (hits.Count, killed), hits.Exists(h => h.Weak));
    }

    // The acid spray: everything in the cone that no flesh is in front of.
    private void Spray(Fighter me, AmmoMode mode, Vector3 eye, Vector3 way, double cone)
    {
        Rpc(nameof(ShowSpray), me.Id, eye + way * 3, way, (float)mode.Range, (float)cone, ColorOf(mode));
        var (hits, weakest, killed) = (0, false, false);
        foreach (var enemy in Enemies.ToList())
        {
            var to = enemy.Middle - eye;
            var girth = enemy.Size * 1.5;
            var off = Math.Acos(Math.Clamp(to.Normalized().Dot(way), -1, 1)) - Math.Atan2(girth, to.Length());
            if (enemy.Hp <= 0 || to.Length() > mode.Range + girth || off > cone || Cast(eye, to, false) != null)
                continue;
            var tip = enemy.WeakSpot - eye;
            var weak = (tip - way * tip.Dot(way)).Length() <= enemy.WeakSize / 2 + 0.6;
            killed |= Land(enemy, me, mode, weak).EndsWith("kill");
            hits++;
            weakest |= weak;
        }
        if (hits == 0 && me.Owned.Contains("adrenal_siphon"))
            Heal(me, -C.AdrenalMissHp);
        Report(me, (hits, killed), weakest);
    }

    // Cytokine Echo: instead of the usual shot, a thick beam through everything up to the next wall.
    private void Beam(Fighter me, AmmoMode mode, Vector3 eye, Vector3 way)
    {
        var stop = Cast(eye, way * (float)mode.Range, false)?.At ?? eye + way * (float)mode.Range;
        Flash(me, "cytokine_echo");
        Rpc(nameof(ShowBeam), me.Id, eye, stop, (float)C.EchoWidth, ColorOf(mode));
        var (hits, killed) = (0, false);
        foreach (var enemy in Enemies.ToList())
        {
            var to = enemy.Middle - eye;
            var along = Math.Clamp(to.Dot(way), 0, eye.DistanceTo(stop));
            if (enemy.Hp <= 0 || (to - way * along).Length() > C.EchoWidth + enemy.Size * 1.5)
                continue;
            var hit = Resolve(me, mode, enemy, false);
            hits++;
            killed |= Strike(enemy, hit with { Damage = hit.Damage + C.EchoDamage }, me, mode, false);
        }
        Mucus(me, mode, stop);
        Report(me, (hits, killed), false);
    }

    // The mortar's shot: it flies, falls and bursts, whatever it carries.
    private void Lob(Fighter me, AmmoMode mode, Vector3 eye, Vector3 speed)
    {
        var color = ColorOf(mode);
        var combo = ((MacrophageKit)me.Kit).Combo; // Combo Chamber belongs to this shot, not to the one fired when it lands
        Throw(me, color, 2.4f, eye, speed, LobFall, 4, (at, direct, weak) =>
        {
            if (me.Kit is not MacrophageKit kit)
                return; // another class by now
            var current = kit.Combo;
            kit.Combo = combo;
            Rpc(nameof(ShowBlast), at, (float)mode.SplashRadius, color);
            if (mode.Id == "Repair")
                foreach (var ally in Fighters.Values.Where(f => f.Hp > 0 && f.At.DistanceTo(at) <= mode.SplashRadius).ToList())
                    if (ally == me)
                    {
                        Heal(me, mode.Heal * (combo ? P.ComboTimes : 1));
                        Feedback(me, "heal");
                    }
                    else
                    {
                        Mend(me, mode, ally, at);
                    }
            else
                Report(me, Splash(me, mode, at, direct, weak), weak);
            if (direct == null)
                kit.Landed(mode, at);
            kit.Combo = current;
        });
    }

    // --- Where it lands --------------------------------------------------------------------------------------------------

    private static Enemy? EnemyOf((Vector3, Vector3, Node3D What)? hit) => hit?.What.GetParent() as Enemy;

    private HitResult Resolve(Fighter me, AmmoMode mode, Enemy enemy, bool weak) => C.ResolveHit(mode, me.Owned, new Target(TargetKind.Enemy, enemy.SlowUntil > Now, weak));

    /// <summary>One direct hit. Returns the word the shooter's hit marker needs.</summary>
    internal string Land(Enemy enemy, Fighter me, AmmoMode mode, bool weak)
    {
        var killed = enemy.Hp > 0 && Strike(enemy, Resolve(me, mode, enemy, weak), me, mode, false);
        return HitKinds[(weak ? 1 : 0) + (killed ? 2 : 0)];
    }

    // A shot that bursts. Only the enemy it hit directly can take it on the weak point.
    private (int Hits, bool Killed) Splash(Fighter me, AmmoMode mode, Vector3 at, Enemy? direct, bool weak)
    {
        var (hits, killed) = (0, false);
        foreach (var other in Enemies.ToList())
        {
            if (other.Hp <= 0 || other != direct && other.Middle.DistanceTo(at) > mode.SplashRadius)
                continue;
            var hit = Resolve(me, mode, other, other == direct && weak);
            hits++;
            killed |= Strike(other, other == direct ? hit : hit with { RootDuration = 0 }, me, mode, false);
        }
        Mucus(me, mode, at);
        return (hits, killed);
    }

    private void Mucus(Fighter me, AmmoMode mode, Vector3 at)
    {
        if (mode.Id != "Cytokine" || !me.Owned.Contains("mucus_trap"))
            return;
        Flash(me, "mucus_trap");
        Place("MucusTrap", me, at, Math.Max(mode.SplashRadius, C.MucusNetRadius), C.PuddleDuration, int.MaxValue);
    }

    // A Repair hit on a teammate.
    private void Mend(Fighter me, AmmoMode mode, Fighter ally, Vector3 at)
    {
        var hit = me.Kit.Hit(C.ResolveHit(mode, me.Owned, new Target(TargetKind.Ally)), null);
        Heal(ally, hit.Heal);
        if (hit.PullCdTrim > 0)
        {
            Flash(me, "repair_conduit");
            me.AbilityReadyAt = Math.Max(Now, me.AbilityReadyAt - hit.PullCdTrim);
            Sync(me);
        }
        if (hit.TriageDamage > 0)
        {
            Flash(me, "triage_splash");
            Blast(at, C.TriageRadius, hit.TriageDamage, Color.Color8(150, 236, 120), me);
        }
        Feedback(me, "heal");
    }

    private void Report(Fighter me, (int Hits, bool Killed) how, bool weak)
    {
        if (how.Hits > 0 || how.Killed)
            Feedback(me, HitKinds[(weak ? 1 : 0) + (how.Killed ? 2 : 0)]);
    }

    // One hit with everything the cards make of it. `chain`: it is not the shot itself. True if the enemy died.
    private bool Strike(Enemy enemy, HitResult hit, Fighter me, AmmoMode mode, bool chain)
    {
        if (!chain)
            hit = me.Kit.Hit(hit, enemy);
        if (hit.SlowDuration > 0)
            enemy.Slow(Now + hit.SlowDuration, hit.SlowFactor);
        if (hit.RootDuration > 0)
            Pin(enemy, hit.RootDuration, me);
        if (hit.DetonatedMark)
            Flash(me, "cross_presentation");
        var bursts = me.Owned.Contains("myeloperoxidase") && hit.Weakpoint && enemy.BurnStacks >= C.BurnMax;
        if (bursts)
            enemy.BurnStacks = 0;
        else if (hit.BurnStacks > 0)
            enemy.Burn(Math.Min(C.BurnMax, enemy.BurnStacks + hit.BurnStacks), Now + C.BurnDuration, me);
        if (hit.SelfHealSip > 0)
        {
            Heal(me, hit.SelfHealSip);
            Flash(me, "adrenal_siphon");
        }
        var slowed = enemy.SlowUntil > Now;
        var webbed = enemy.Webbed && enemy.RootUntil > Now;
        var at = enemy.Middle;
        enemy.Hp = Math.Max(0, enemy.Hp - hit.Damage);
        if (enemy.Hp <= 0)
        {
            Remove(enemy);
            Reward(me, enemy, hit.Weakpoint);
            Killed(enemy, at, hit.Weakpoint, slowed, webbed, me, mode, chain);
        }
        if (bursts)
        {
            Flash(me, "myeloperoxidase");
            Blast(at, C.BurnBlastRadius, C.BurnBlastDamage, Color.Color8(255, 138, 42), me);
        }
        return enemy.Hp <= 0;
    }

    // Sticky Pseudopods: two that are pinned close to each other are dragged together.
    private void Pin(Enemy enemy, double seconds, Fighter me)
    {
        enemy.RootUntil = Math.Max(enemy.RootUntil, Now + seconds);
        if (Enemies.Find(e => e != enemy && e.PinnedBy == me && Now - e.PinnedAt < C.PinTime && e.At.DistanceTo(enemy.At) < C.PinReach) is { } other)
        {
            // Meet in the middle, a body's width apart.
            var apart = other.At - enemy.At;
            var gap = apart.Length() > 6 ? apart.Normalized() * 3 : apart / 2;
            enemy.DragTo = enemy.At + apart / 2 - gap;
            other.DragTo = enemy.At + apart / 2 + gap;
            other.RootUntil = Math.Max(other.RootUntil, enemy.RootUntil);
            Flash(me, "sticky_pseudopods");
            Rpc(nameof(ShowChain), enemy.At, other.At, Cyan);
        }
        (enemy.PinnedBy, enemy.PinnedAt) = (me, Now);
    }

    // What the cards do when a shot kills.
    private void Killed(Enemy enemy, Vector3 at, bool weak, bool slowed, bool webbed, Fighter me, AmmoMode mode, bool chain)
    {
        bool Has(string card) => me.Owned.Contains(card);
        if (Has("rapid_phagocytosis") && me.Ammo < C.LastRounds)
        {
            PutBack(me, C.LastRoundsRefund);
            Flash(me, "rapid_phagocytosis");
        }
        if (Has("savage_momentum") && Now - me.MovedAt <= C.NktSavageWindow)
        {
            Heal(me, C.NktSavageHeal);
            me.SavageUntil = Now + C.NktSavageDuration;
            Flash(me, "savage_momentum");
            Sync(me);
        }
        if (webbed && Has("sticky_webbing"))
        {
            Flash(me, "sticky_webbing");
            var near = Enemies.Where(e => e.At.DistanceTo(at) <= C.WebSpreadRadius).ToList();
            foreach (var other in near)
                other.Web(Now + C.WebSpreadStun);
            Rpc(nameof(ShowWeb), at, near.Select(e => e.No).ToArray(), (float)C.WebSpreadStun);
        }
        if (Has("perforin_shrapnel") && at.DistanceTo(me.At) <= C.NktPointBlankDist)
        {
            Flash(me, "perforin_shrapnel");
            Heal(me, -C.NktShrapnelCost);
            Blast(at, C.NktShrapnelRadius, C.NktShrapnelDamage, Red, me);
        }
        if (weak && Has("antigen_tag"))
            Place("Antigen", me, Cast(at, Vector3.Down * 200, false) is { } ground ? ground.At + Vector3.Up * 3 : at, C.AntigenReach, C.AntigenLifetime, int.MaxValue);
        if (weak && Has("memory_recall") && ++me.RecallKills >= C.BcellRecallKills)
        {
            me.RecallKills = 0;
            PutBack(me, mode.MagSize);
            Flash(me, "memory_recall");
        }
        if (weak && Has("germinal_poise") && me.Hp >= me.MaxHp - 0.5)
        {
            me.AbilityReadyAt = Math.Max(Now, me.AbilityReadyAt - C.BcellGerminalCdTrim);
            Flash(me, "germinal_poise");
            Sync(me);
        }
        if (me.Class.Id == "BCell" && (!chain || Has("endless_chain")))
            ChainBullets(at, weak, me, mode, chain);
        if (chain)
            return;
        if (weak && Has("oxidative_burst"))
        {
            Flash(me, "oxidative_burst");
            Blast(at, C.OxidativeRadius, C.OxidativeDamage, Color.Color8(255, 190, 64), me);
        }
        if (slowed && Has("complement_cascade"))
        {
            Flash(me, "complement_cascade");
            Blast(at, C.CascadeRadius, C.CascadeDamage, Cyan, me, 1);
        }
        if (mode.Id != "Phagocyte" || !Has("phagocytic_chain"))
            return;
        // The newest ones, not the nearest, as in Roblox.
        foreach (var other in Enemies.Where(e => e.Middle.DistanceTo(at) <= 30).Reverse().Take(C.ChainCount).ToList())
        {
            if (other.Hp <= 0)
                continue;
            Rpc(nameof(ShowChain), at, other.Middle, Split);
            Rpc(nameof(ShowBlast), other.Middle, 3.8f, Split);
            Flash(me, "phagocytic_chain");
            var hit = Resolve(me, mode, other, false);
            Strike(other, hit with { Damage = Math.Floor(hit.Damage * 0.65), SlowDuration = C.ChainSlowDuration, SlowFactor = C.ChainSlowFactor }, me, mode, true);
        }
    }

    // The B-Cell's chain bullet. With Endless Chain a bolt that kills jumps on.
    private void ChainBullets(Vector3 at, bool weak, Fighter me, AmmoMode mode, bool chain)
    {
        var (left, radius, share) = C.GetBCellChainParams(me.Owned, at.DistanceTo(me.At));
        var seeks = me.Owned.Contains("endless_chain");
        foreach (var other in Enemies.ToList())
        {
            if (left == 0)
                break;
            if (other.Hp <= 0 || other.Middle.DistanceTo(at) > radius)
                continue;
            left--;
            Flash(me, "chain_resonance");
            if (chain)
                Flash(me, "endless_chain");
            else if (radius > C.BcellChainRadius)
                Flash(me, "pure_line");
            var goal = seeks ? other.WeakSpot : other.Middle;
            Rpc(nameof(ShowChain), at, goal, Blue);
            Rpc(nameof(ShowBlast), goal, 3.2f, Blue);
            var hit = Resolve(me, mode, other, seeks || weak && me.Owned.Contains("chain_resonance"));
            Strike(other, hit with { Damage = Math.Floor(hit.Damage * share) }, me, mode, true);
        }
    }

    // --- Any other harm ----------------------------------------------------------------------------------------------------

    /// <summary>Damage from anything but a shot. True if it killed.</summary>
    internal bool Harm(Enemy enemy, double amount, Fighter? by)
    {
        if (enemy.Hp <= 0)
            return false;
        enemy.Hp = Math.Max(0, enemy.Hp - amount);
        if (enemy.Hp > 0)
            return false;
        Remove(enemy);
        if (by != null && Fighters.ContainsKey(by.Id))
            Reward(by, enemy, false);
        return true;
    }

    /// <summary>Hurts every enemy around, never players. Returns the first one it killed.</summary>
    internal Enemy? Blast(Vector3 at, double radius, double harm, Color color, Fighter by, int depth = 0)
    {
        Rpc(nameof(ShowBlast), at, (float)radius, color);
        var cascades = by.Owned.Contains("complement_cascade") && depth < C.CascadeMaxDepth;
        var next = new List<Vector3>();
        Enemy? dead = null;
        foreach (var enemy in Enemies.Where(e => e.Middle.DistanceTo(at) <= radius).ToList())
        {
            var (slowed, middle) = (enemy.SlowUntil > Now, enemy.Middle);
            if (!Harm(enemy, harm, by))
                continue;
            dead ??= enemy;
            if (slowed && cascades)
                next.Add(middle);
        }
        if (next.Count > 0)
            Flash(by, "complement_cascade");
        foreach (var place in next)
            Blast(place, C.CascadeRadius, C.CascadeDamage, Cyan, by, depth + 1);
        return dead;
    }

    // Every kill, however it came about.
    private void Reward(Fighter by, Enemy enemy, bool weak)
    {
        if (!Practising)
            by.Kills += enemy.Worth;
        if (by.Class.KillHeal > 0)
            Heal(by, by.Class.KillHeal);
        if (by.Owned.Contains("engulfment_dash") && Now < by.RallyUntil)
        {
            by.RallyUntil += C.RallyKillExtend;
            Flash(by, "engulfment_dash");
        }
        if (enemy.QuickKill(by, Now)) // on the hook: gives it back
        {
            by.AbilityReadyAt = Now;
            if (by.Owned.Contains("hook_reload"))
            {
                PutBack(by, C.NktHookReloadShells);
                Flash(by, "hook_reload");
            }
            if (by.Owned.Contains("blood_tether"))
            {
                // 1 while it is still on its way or just here, 0 when the window for a refund closes.
                Heal(by, C.NktTetherHeal * Math.Clamp((enemy.HookUntil + C.NktHookRefundWindow - Now) / (C.NktHookHold + C.NktHookRefundWindow), 0, 1));
                Flash(by, "blood_tether");
            }
        }
        if (by.Owned.Contains("bloodlust_momentum"))
        {
            by.KillTimes.RemoveAll(at => Now - at > C.BloodlustWindow);
            by.KillTimes.Add(Now);
            if (by.KillTimes.Count >= 3)
            {
                by.BloodlustUntil = Now + C.BloodlustDuration;
                by.KillTimes.Clear();
                Flash(by, "bloodlust_momentum");
            }
        }
        // Whatever dies in a Tissue Graft feeds it.
        foreach (var graft in Zones.Where(z => z.Kind == "TissueGraft" && z.At.DistanceTo(enemy.At) <= z.Radius + enemy.Size))
        {
            graft.Radius = Math.Min(P.GraftMost, graft.Radius + P.GraftGrow);
            Rpc(nameof(ShowZoneMoved), graft.No, graft.At, (float)graft.Radius);
            Flash(graft.Owner, "tissue_graft");
        }
        by.Kit.Kill(enemy, weak);
        Sync(by);
        if (enemy.Def.Trait == Trait.Burst) // killed in time, it takes its neighbours along
            Blast(enemy.At, Tuning.Enemies.BurstRadius, Tuning.Enemies.BurstHarm, enemy.Color, by);
    }

    // --- Reloading -------------------------------------------------------------------------------------------------------

    public void Reload() => RpcId(Host, nameof(AskReload));

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true)]
    private void AskReload()
    {
        if (Asking is { } me)
            StartReload(me);
    }

    private void StartReload(Fighter me)
    {
        if (Now < me.ReloadUntil || me.Ammo >= me.Mode.MagSize)
            return;
        me.ReloadStart = Now;
        me.ReloadUntil = Now + C.GetReloadDuration(me.Mode.ReloadTime / me.Bonus.Reload, me.Owned, me.Share, Now < me.RallyUntil).Duration / me.Boost;
        Sync(me);
    }

    /// <summary>Puts rounds back into the magazine. That also calls off a reload the last shot has just started.</summary>
    internal void PutBack(Fighter me, int rounds)
    {
        me.Ammo = Math.Min(me.Mode.MagSize, me.Ammo + rounds);
        me.ReloadUntil = 0;
        Sync(me);
    }
}
