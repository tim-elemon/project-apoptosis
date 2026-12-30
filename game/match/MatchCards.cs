using System;
using System.Collections.Generic;
using System.Linq;
using Apoptosis.Rules;
using Godot;
using C = Apoptosis.Rules.CombatMath;
using P = Apoptosis.Rules.Tuning.Perks;

namespace Apoptosis;

// Abilities, ultimates, perks and adaptation cards.
public partial class Match
{
    private const double ChipsEvery = 0.09, FlashRest = 0.15;

    internal bool Practising => _state.Phase == Phase.Testing;
    internal int Wave => _state.WaveIndex;
    internal IEnumerable<string> ComingIds => _state.RemainingSpawns;
    private bool Fighting => _state.Phase is Phase.Wave or Phase.Waiting or Phase.Testing;

    // --- What a player asks for --------------------------------------------------------------------------------------------

    public void Ability(Vector3 eye, Vector3 way, bool held = false) => RpcId(Host, nameof(AskAbility), eye, way, held);
    public void Ultimate(Vector3 eye, Vector3 way) => RpcId(Host, nameof(AskUltimate), eye, way);
    public void Slot(int slot) => RpcId(Host, nameof(AskSlot), slot);
    public void Tell(Moved what) => RpcId(Host, nameof(AskMoved), (int)what);
    public void Pick(string card) => RpcId(Host, nameof(AskPick), card);
    public void Reroll() => RpcId(Host, nameof(AskReroll));

    /// <summary>Another class, perks and cards. Only where nothing is at stake.</summary>
    public void Rebuild(string classId, string[] perks, string[] cards) => RpcId(Host, nameof(AskBuild), classId, perks, cards);

    private static (Vector3 Eye, Vector3 Way) Aim(Fighter me, Vector3 eye, Vector3 way) =>
        (eye.IsFinite() && eye.DistanceTo(me.Face) < FurthestEye ? eye : me.Face, way.IsFinite() && way.Length() > 0.01f ? way.Normalized() : me.Look);

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true)]
    private void AskAbility(Vector3 eye, Vector3 way, bool held)
    {
        if (Asking is not { } me || !Fighting)
            return;
        (eye, way) = Aim(me, eye, way);
        me.Kit.Ability(eye, way, held);
        Sync(me);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true)]
    private void AskUltimate(Vector3 eye, Vector3 way)
    {
        if (Asking is not { Ultimate: not "" } me || _state.Phase is not (Phase.Wave or Phase.Testing))
            return;
        (eye, way) = Aim(me, eye, way);
        if (me.Kit.Recast(eye, way) || Now < me.UltReadyAt || me.Kit.Ultimate(eye, way) is not { } ult)
            return;
        me.UltUntil = Now + ult.Lasts;
        me.UltReadyAt = Math.Max(Now + (Practising ? P.LabWait : ult.Wait), me.UltUntil);
        Sync(me);
        Rpc(nameof(ShowUltimate), me.Id);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true)]
    private void AskSlot(int slot)
    {
        if (Asking is not { } me || slot < 0 || slot >= me.Class.ModeOrder.Length || slot == me.Slot)
            return;
        me.Slot = slot;
        me.Kit.Switched();
        me.ReloadUntil = 0;
        Sync(me);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true)]
    private void AskMoved(int kind)
    {
        if (Asking is not { } me || !Enum.IsDefined((Moved)kind))
            return;
        var what = (Moved)kind;
        if (what is Moved.Slide or Moved.SlideEnd or Moved.WallJump)
            me.MovedAt = Now;
        else if (what == Moved.Aim)
            me.AimSince = Now;
        else if (what == Moved.AimEnd)
            me.AimSince = null;
        else if (what == Moved.Dash && me.Owned.Contains("evasive_reload") && Now < me.ReloadUntil)
        {
            me.ReloadUntil = Now; // the next step fills the magazine
            Flash(me, "evasive_reload");
        }
        me.Kit.Moved(what);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true)]
    private void AskBuild(string classId, string[] perks, string[] cards)
    {
        if (Asking is { } me && Practising && Classes.GetClass(classId) != null)
            Build(me, classId, perks, cards);
    }

    // --- What the kits need ------------------------------------------------------------------------------------------------

    internal void Show(string what, params Variant[] with) => Rpc(what, with);
    internal void Streak(Vector3 from, Vector3 to, Color color, float width, float life = 0.11f) => Rpc(nameof(ShowStreak), from, to, color, width, life);
    internal void Feedback(Fighter me, string how) => RpcId(me.Id, nameof(ShowLanded), how);

    /// <summary>A few words under the crosshair: why nothing happened, or what just did.</summary>
    internal void Cue(Fighter me, string text) => RpcId(me.Id, nameof(ShowCue), text);

    /// <summary>A card just did its thing: its chip lights up for a moment.</summary>
    internal void Flash(Fighter me, string card)
    {
        if (Now < me.FlashedAt.GetValueOrDefault(card, double.NegativeInfinity) + FlashRest)
            return;
        me.FlashedAt[card] = Now;
        if (Fighters.ContainsKey(me.Id))
            RpcId(me.Id, nameof(ShowFlash), card);
    }

    /// <summary>Heals, or takes health as a price: a price never kills. `quiet` for what goes on all the time.</summary>
    internal void Heal(Fighter who, double amount, bool quiet = false)
    {
        if (who.Hp <= 0)
            return;
        var before = who.Hp;
        who.Hp = Math.Clamp(who.Hp + amount, Math.Min(1, who.Hp), who.MaxHp);
        if (quiet)
            who.Stale |= who.Hp != before;
        else if (who.Hp != before)
            Sync(who);
    }

    internal void MendOrgan(double share) => _state.HealOrgan(_state.OrganMaxHp * share);

    internal void TellMarks(Fighter me) => RpcId(me.Id, nameof(ShowMarks), me.Marks, me.Wanted);

    internal void HookEnemy(Enemy enemy, Fighter by, int side, int? row = null)
    {
        enemy.Hook(by, side, row, Now);
        by.HookAt = Now;
        by.ChokeUntil = Now + P.ChokeTime;
        Rpc(nameof(ShowHook), by.Id, enemy.Middle, enemy.No, true);
        Sync(by);
    }

    // --- What a player is made of --------------------------------------------------------------------------------------------

    /// <summary>One perk for each level that has a choice, if the level is high enough.</summary>
    private static string[] Allowed(string classId, int level, string[] perks) =>
        [.. Progression.Tracks[classId].Choices.Where(c => c.Key <= level).Select(c => c.Value.Select(o => o.Id).FirstOrDefault(perks.Contains)).OfType<string>()];

    // Everything of the old build goes with it.
    private void Build(Fighter me, string classId, string[] perks, string[] cards)
    {
        foreach (var zone in Zones.Where(z => z.Owner == me).ToList())
            Take(zone);
        me.Fresh();
        Rpc(nameof(ShowBuild), me.Id, classId, me.Level, Allowed(classId, me.Level, perks), cards.Where(c => Adaptations.GetById(c)?.ClassId == classId).ToArray());
        me.Kit = Kit.Of(this, me);
        TellMarks(me);
        Sync(me);
    }

    [Rpc(CallLocal = true)]
    private void ShowBuild(int id, string classId, int level, string[] perks, string[] cards)
    {
        if (!Fighters.TryGetValue(id, out var f))
            return;
        f.Level = level;
        if (f.Class.Id != classId || !f.Perks.SetEquals(perks))
            f.Become(classId, perks);
        f.Owned.Clear();
        f.Owned.UnionWith(cards);
        (f.Body as Mate)?.Paint(f.Class);
        Built?.Invoke(f);
    }

    /// <summary>Somebody has other cards, perks or another class now.</summary>
    public event Action<Fighter>? Built;

    private void Give(Fighter me, string card)
    {
        me.Offered = [];
        Rpc(nameof(ShowBuild), me.Id, me.Class.Id, me.Level, me.Perks.ToArray(), me.Owned.Append(card).ToArray());
    }

    // --- After a wave whose objective was met --------------------------------------------------------------------------------

    // What follows a wave that is over.
    private void AfterWave()
    {
        if (_state.Phase == Phase.Waiting)
            _untilWave = BetweenWaves;
        else if (_state.Phase == Phase.Adaptation)
            foreach (var f in Fighters.Values)
                Offer(f, []);
    }

    /// <summary>For pictures: the third wave is over and won.</summary>
    public void Deal()
    {
        while (_state.WaveIndex < 3)
        {
            _state.Phase = Phase.Waiting;
            _state.StartNextWave(1);
        }
        _state.RemainingSpawns.Clear();
        _state.EndObjective(true, Fighters.Keys);
        AfterWave();
    }

    // `avoid` keeps the cards a player just turned down out of the new hand, as long as enough others are left.
    private void Offer(Fighter me, string[] avoid)
    {
        var (alone, mutations) = (Fighters.Count == 1, me.Level >= 7);
        var hand = Adaptations.PickThree(me.Owned.Concat(avoid).ToHashSet(), Random.Shared.NextDouble, me.Class.Id, alone, mutations);
        if (hand.Count < 3)
            hand = Adaptations.PickThree(me.Owned, Random.Shared.NextDouble, me.Class.Id, alone, mutations);
        me.Offered = [.. hand.Select(c => c.Id)];
        if (hand.Count == 0 && _state.RecordPick(me.Id))
            BeginShift();
        RpcId(me.Id, nameof(ShowOffer), me.Offered);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true)]
    private void AskPick(string card)
    {
        if (Sender is not { } me || _state.Phase != Phase.Adaptation || !me.Offered.Contains(card))
            return;
        Give(me, card);
        if (_state.RecordPick(me.Id))
            BeginShift();
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true)]
    private void AskReroll()
    {
        if (Sender is not { Offered.Length: > 0 } me || _state.Phase != Phase.Adaptation || me.RerollsUsed >= Progression.Rerolls(me.Level))
            return;
        me.RerollsUsed++;
        Sync(me);
        Offer(me, me.Offered);
    }

    // Time is up: whoever has not chosen gets the first card.
    private void RunCards(double dt)
    {
        if (!_state.TickAdaptation(dt))
            return;
        foreach (var f in Fighters.Values.Where(f => f.Offered.Length > 0))
            Give(f, f.Offered[0]);
        BeginShift();
    }

    // A pause to try the new cards, while the ground takes its next shape.
    private void BeginShift()
    {
        _state.Phase = Phase.Waiting;
        _untilWave = WaveState.ShiftWaitDuration;
        Rpc(nameof(ShowLayout), _state.WaveIndex % 4 + 1);
    }

    // --- The chips -----------------------------------------------------------------------------------------------------------

    /// <summary>What my cards have to tell right now.</summary>
    public Dictionary<string, Chips.State> ChipStates { get; private set; } = [];

    private void TellChips(Fighter me)
    {
        if (Now < me.ChipsAt)
            return;
        me.ChipsAt = Now + ChipsEvery;
        var (ids, rows) = (new List<string>(), new List<double>());
        foreach (var id in me.Perks.Concat(me.Owned))
        {
            if (me.Kit.Status(id) is not { } state || state is { Have: 0, Ends: 0 })
                continue;
            ids.Add(id);
            rows.AddRange([state.Have, state.Need, state.Ends]);
        }
        if (me.ChipIds.SequenceEqual(ids) && me.ChipRows.SequenceEqual(rows))
            return;
        (me.ChipIds, me.ChipRows) = ([.. ids], [.. rows]);
        RpcId(me.Id, nameof(ShowChips), me.ChipIds, me.ChipRows);
    }

    public event Action<Dictionary<string, Chips.State>>? ChipsChanged; // with those before

    [Rpc(CallLocal = true)]
    private void ShowChips(string[] ids, double[] rows)
    {
        var before = ChipStates;
        ChipStates = ids.Select((id, i) => (id, new Chips.State(rows[i * 3], rows[i * 3 + 1], rows[i * 3 + 2]))).ToDictionary(p => p.id, p => p.Item2);
        ChipsChanged?.Invoke(before);
    }

    // --- To the screens ---------------------------------------------------------------------------------------------------------

    public event Action<string>? Cued; // words for me
    public event Action<string>? Flashed; // a card of mine has just triggered
    public event Action<string[]>? Offered; // cards to choose from
    public event Action<Fighter>? UltimateUsed;
    public event Action<Fighter, Vector3, Vector3, float, Color>? Beamed; // Cytokine Echo
    public event Action<Fighter, Vector3>? Leapt; // Execution throws them at an enemy there
    public event Action<Fighter, Enemy[], float>? Volley; // antibodies fly out at these, with that many seconds between them

    [Rpc(CallLocal = true)]
    private void ShowCue(string text) => Cued?.Invoke(text);

    [Rpc(CallLocal = true)]
    private void ShowFlash(string card) => Flashed?.Invoke(card);

    [Rpc(CallLocal = true)]
    private void ShowOffer(string[] cards) => Offered?.Invoke(cards);

    [Rpc(CallLocal = true)]
    private void ShowMarks(string[] marks, string wanted)
    {
        if (Me is { } me)
            (me.Marks, me.Wanted) = (marks, wanted);
    }

    [Rpc(CallLocal = true)]
    private void ShowUltimate(int who)
    {
        if (Fighters.TryGetValue(who, out var f))
            UltimateUsed?.Invoke(f);
    }

    [Rpc(CallLocal = true)]
    internal void ShowLeap(int who, Vector3 to)
    {
        if (Fighters.TryGetValue(who, out var f))
            Leapt?.Invoke(f, to);
    }

    [Rpc(CallLocal = true)]
    internal void ShowVolley(int who, int[] at, float gap)
    {
        if (Fighters.TryGetValue(who, out var f))
            Volley?.Invoke(f, [.. at.Select(no => Enemies.Find(e => e.No == no)).OfType<Enemy>()], gap);
    }

    [Rpc(CallLocal = true)]
    internal void ShowStrike(Vector3 at) => Fx.Strike(at);

    [Rpc(CallLocal = true)]
    internal void ShowEngulf(int who, Vector3 at, Color color)
    {
        if (who == Multiplayer.GetUniqueId())
            Sfx.Play("gulp", 0.8);
        if (Fighters.TryGetValue(who, out var f))
            Fx.Engulf(at, () => MouthOf(f), color);
    }

    [Rpc(CallLocal = true)]
    internal void ShowRally(Vector3 at, float radius)
    {
        var reached = Fighters.Values.Where(f => f.Hp > 0 && f.At.DistanceTo(at) <= radius).ToList();
        if (reached.Contains(Me!))
            Sfx.Cue("rally", 0.8);
        Fx.Rally(at, radius, reached.Select(f => f.At));
    }

    [Rpc(CallLocal = true)]
    private void ShowWeb(Vector3 at, int[] caught, float seconds) => Fx.Web(at, [.. caught.Select(no => Enemies.Find(e => e.No == no)).OfType<Enemy>()], seconds);

    [Rpc(CallLocal = true)]
    internal void ShowChain(Vector3 from, Vector3 to, Color color) => Fx.Chain(from, to, color);

    [Rpc(CallLocal = true)]
    private void ShowStreak(Vector3 from, Vector3 to, Color color, float width, float life) => Fx.Tracer(from, to, color, width, life);

    [Rpc(CallLocal = true)]
    private void ShowBeam(int who, Vector3 from, Vector3 to, float width, Color color)
    {
        if (Fighters.TryGetValue(who, out var f))
            Beamed?.Invoke(f, from, to, width, color);
    }

    [Rpc(CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Unreliable)]
    private void ShowSpray(int who, Vector3 from, Vector3 way, float range, float cone, Color color)
    {
        if (who != Multiplayer.GetUniqueId()) // drawn at once, by the gun
            Fx.Spray(from, way, range, cone, color);
    }

    // Where what they eat flies to.
    private Vector3 MouthOf(Fighter f) => f == Me && GetViewport().GetCamera3D() is { } eyes ? eyes.GlobalTransform * new Vector3(0, -0.8f, -1) : f.Face;
}
