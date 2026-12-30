using System;
using System.Linq;
using System.Threading.Tasks;
using Apoptosis.Rules;
using Godot;

namespace Apoptosis;

/// <summary>Two of these run at once: one hosts, the other (join=1) joins. Each checks that it sees the other and the same enemies. Run by tools/check.sh.</summary>
public partial class JoinTest : Node3D
{
    private readonly Arena _arena = Arena.Create("liver");
    private readonly Player _player = new() { Name = "Player" };
    private readonly bool _joins = Shoot.Arg("join", "") != "";
    private Match _match = null!;
    private bool _good = true;

    private void Check(bool good, string what)
    {
        _good &= good;
        GD.Print(good ? "ok      " : "FAILED  ", _joins ? "guest: " : "host: ", what);
    }

    private async Task<bool> Until(Func<bool> so, double most)
    {
        var end = Time.GetTicksMsec() + most * 1000;
        while (!so() && Time.GetTicksMsec() < end)
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        return so();
    }

    public override async void _Ready()
    {
        try
        {
            await Meet();
        }
        catch (Exception e)
        {
            Check(false, e.ToString());
        }
        GetTree().Quit(_good ? 0 : 1);
    }

    private async Task KnockAtTheWrongOrgan()
    {
        var heart = Arena.Create("heart");
        AddChild(heart);
        AddChild(_match = Match.Create(heart));
        _match.Level = Difficulty.Of("heart", "easy");
        var place = "";
        _match.Elsewhere += (stage, bed) => place = $"{stage} {bed}";
        _match.JoinAt("127.0.0.1", "NKT", 4);
        Check(await Until(() => place != "", 30) && place == "liver hard", $"told where the host plays: {place}");
        _match.Free();
        heart.Free();
    }

    private async Task Meet()
    {
        Keys.Register();
        if (_joins)
            await KnockAtTheWrongOrgan();
        AddChild(_arena);
        AddChild(Fx.Create("liver"));
        AddChild(_match = Match.Create(_arena));
        _match.Level = Difficulty.Of("liver", "hard");
        var lost = "";
        _match.Lost += why => lost = why;
        if (_joins)
            _match.JoinAt("127.0.0.1", "NKT", 4);
        else
        {
            Check(_match.Open(), "the port is free");
            var knocks = 0;
            Multiplayer.PeerConnected += _ =>
            {
                if (++knocks == 2) // the first time they stand in the wrong organ
                    _match.Spawn("Staphylococcus", _arena.Organ + new Vector3(0, 60, 60)); // the guest hears of this one twice
            };
        }
        var me = _match.Join(Multiplayer.GetUniqueId(), _player.Body, "NKT", 4);
        _player.Match = _match;
        AddChild(_player);
        AddChild(Hooks.Create(_match, _player));
        _match.Begin();
        if (!_joins)
            _match.Spawn("Streptococcus", _arena.Organ + new Vector3(60, 60, 0)); // before the guest is here
        Check(await Until(() => _match.Fighters.Count == 2, 30), $"two players {lost}");
        if (!_joins)
            _match.Spawn("Salmonella", _arena.Organ + new Vector3(-60, 60, 0));
        Check(await Until(() => _match.Enemies.Count == 3, 5), $"the same enemies: {string.Join(", ", _match.Enemies.Select(e => $"{e.Def.Id} {e.No}"))}");
        var mate = _match.Fighters.Values.First(f => f != me);
        Check(await Until(() => mate.Body.GlobalPosition.DistanceTo(_arena.SpawnPos) < 30, 5), "the other one stands at the start");

        // The guest shoots what the host decides about.
        if (_joins)
        {
            var foe = _match.Enemies[0];
            var at = foe.At;
            Check(await Until(() => foe.At.DistanceTo(at) > 3, 5), "enemies move");
            var shells = me.Ammo;
            _match.Fire(me.Face, foe.Middle - me.Face);
            Check(await Until(() => me.Ammo == shells - 1, 3), "a shot counts");
            _match.Ability(me.Face, _match.Enemies[^1].Middle - me.Face);
            Check(await Until(() => _match.Enemies.Exists(e => e.OnHook), 3), "catches one with the hook, and leaves with it");
        }
        else
        {
            var shells = mate.Ammo;
            Check(await Until(() => mate.Ammo < shells, 15), "sees the guest shoot");
        }
        if (!_joins)
        {
            Check(await Until(() => _match.Fighters.Count == 1, 15), "the guest has left");
            var steps = 0;
            await Until(() => ++steps > 60, 5); // an error in here fails the check
            Check(_match.Enemies.All(e => !e.OnHook), "and what hung on their hook is free");
        }
    }
}
