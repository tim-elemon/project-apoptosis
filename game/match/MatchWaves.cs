using System;
using System.Linq;
using Apoptosis.Rules;
using Godot;
using W = Apoptosis.Rules.Tuning.Waves;

namespace Apoptosis;

/// <summary>What everybody's screen shows about the match.</summary>
public readonly record struct Board(Phase Phase, int Wave, int Total, double Organ, double OrganMax, int Left, int Timer, string Killer)
{
    /// <summary>Shots and abilities count. Not while anybody still chooses a card.</summary>
    public bool Fighting => Phase is Phase.Wave or Phase.Waiting or Phase.Testing;
}

// The organ, the waves, dying and coming back. Only the host runs this.
public partial class Match
{
    private const double BetweenWaves = 2.2;
    private const double AllHere = 3; // seconds from the last arrival to the first wave

    /// <summary>How many waves to play; 0 for none, to practise.</summary>
    public int Waves { get; set; }
    public Board Board { get; private set; } = new(Phase.Testing, 0, 0, 1, 1, 0, 0, "");

    private WaveState _state = new(1);
    private double _untilWave, _untilSpawn, _mended, _healed;

    public bool Over => Board.Phase is Phase.Victory or Phase.Defeat;

    /// <summary>From the start, with everybody back on their feet.</summary>
    public void Begin()
    {
        if (!Multiplayer.IsServer())
            return;
        Clear();
        _state = new WaveState(Fighters.Count) { Length = Waves };
        _state.SetStage(Arena.StageId, Level.Id);
        if (Waves == 0)
            _state.EnterTesting();
        else
            _state.Phase = Phase.Waiting;
        _untilWave = AllHere;
        foreach (var f in Fighters.Values)
        {
            Build(f, f.Class.Id, [.. f.Perks], StartCards);
            Revive(f);
        }
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true)]
    private void AskAgain()
    {
        if (Over)
            Begin();
    }

    public void Again() => RpcId(Host, nameof(AskAgain));

    /// <summary>Cards everybody has from the start, to try them.</summary>
    public string[] StartCards { get; set; } = [];

    private void Clear()
    {
        while (Zones.Count > 0)
            Take(Zones[^1]);
        foreach (var glob in _globs)
            Rpc(nameof(ShowBoltGone), glob.No);
        _globs.Clear();
        while (Enemies.Count > 0)
            Rpc(nameof(ShowGone), Enemies[^1].No);
        foreach (var f in Fighters.Values)
            f.ReelAt = null;
        foreach (var bolt in _bolts)
            Rpc(nameof(ShowBoltGone), bolt.No);
        _bolts.Clear();
    }

    private void RunWaves(double dt)
    {
        foreach (var f in Fighters.Values)
            if (f.Hp <= 0 && Now >= f.RespawnAt && !Over)
                Revive(f);
        // Roblox gives every body back 1% a second.
        _healed += dt;
        if (_healed >= 1)
        {
            _healed--;
            foreach (var f in Fighters.Values.Where(f => f.Hp > 0 && f.Hp < f.MaxHp))
                Heal(f, f.MaxHp / 100);
        }
        switch (_state.Phase)
        {
            case Phase.Wave:
                _untilSpawn -= dt;
                if (_untilSpawn <= 0)
                    SpawnNext();
                // The organ mends 1 a second. What it regains between waves is up to the difficulty.
                _mended += dt;
                if (_mended >= 1)
                {
                    _mended--;
                    _state.HealOrgan(1);
                }
                break;
            case Phase.Waiting:
                _mended = 0;
                _untilWave -= dt;
                if (_untilWave > 0 || !_state.StartNextWave(Fighters.Count))
                    break;
                _untilSpawn = 0.5;
                // shortcut: objectives come in phase 5. Until then every one counts as won, so that there are cards.
                _state.EndObjective(true, Fighters.Keys);
                Rpc(nameof(ShowLayout), (_state.WaveIndex - 1) % 4 + 1);
                break;
            case Phase.Adaptation:
                RunCards(dt);
                break;
        }
        var board = new Board(_state.Phase, _state.WaveIndex, Waves, _state.OrganHp, _state.OrganMaxHp, _state.ActiveEnemies + _state.RemainingSpawns.Count,
            (int)Math.Ceiling(_state.Phase switch { Phase.Waiting => Math.Max(0, _untilWave), Phase.Adaptation => _state.AdaptationTimer, _ => 0 }), _state.LastOrganAttackerId ?? "");
        if (board != Board)
            SendBoard(board, 0);
        if (Over && Enemies.Count + _bolts.Count + _globs.Count + Zones.Count > 0)
            Clear();
    }

    /// <summary>For pictures and tests: leaves this share of the organ's health.</summary>
    public void Wound(double share) => _state.DamageOrgan(Math.Max(0, _state.OrganHp - _state.OrganMaxHp * share));

    private void SendBoard(Board b, int to) => RpcId(to, nameof(ShowBoard), (int)b.Phase, b.Wave, b.Total, b.Organ, b.OrganMax, b.Left, b.Timer, b.Killer);

    [Rpc(CallLocal = true)]
    private void ShowBoard(int phase, int wave, int total, double organ, double organMax, int left, int timer, string killer) =>
        Board = new Board((Phase)phase, wave, total, organ, organMax, left, timer, killer);

    [Rpc(CallLocal = true)]
    private void ShowLayout(int layout)
    {
        if (layout != Arena.Layout)
            Arena.SetLayout(layout);
    }

    private void SpawnNext()
    {
        if (_state.PopSpawn() is not { } id)
            return;
        var hole = FreeHole();
        var pack = Rules.Enemies.All[id].Pack ?? 1;
        Spawn(id, hole);
        // The rest follow while there is room. Those that had to wait come later on their own.
        for (var i = 1; i < pack && _state.RemainingSpawns.TryPeek(out var next) && next == id && _state.PopSpawn() != null; i++)
            Spawn(id, hole + new Vector3(0, (i + 1) % 2 * 4, -5).Rotated(Vector3.Up, (i + 1) * Mathf.Tau / pack));
        _untilSpawn = _state.SpawnInterval;
    }

    // On the ground as it is right now, spread out, never inside the moving flesh.
    private void Revive(Fighter f)
    {
        var at = Arena.SpawnPos + new Vector3(GD.RandRange(-8, 8), 0, GD.RandRange(-4, 4));
        if (Cast(at + Vector3.Up * 20, Vector3.Down * 64, false) is { } ground)
            at.Y = ground.At.Y + 4.5f;
        f.Hp = f.MaxHp = Fighter.FullHp;
        f.RespawnAt = 0;
        Sync(f);
        RpcId(f.Id, nameof(ShowPlace), at);
    }

    /// <summary>I start here.</summary>
    public event Action<Vector3>? Placed;

    [Rpc(CallLocal = true)]
    private void ShowPlace(Vector3 at) => Placed?.Invoke(at);
}
