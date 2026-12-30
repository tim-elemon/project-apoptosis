using System;
using System.Linq;
using Apoptosis.Rules;
using Godot;
using P = Apoptosis.Rules.Tuning.Perks;

namespace Apoptosis;

/// <summary>What players do beyond shooting, as this screen shows it: ultimates, leaps, volleys, beams, zones, and what my perks let me see.</summary>
public partial class Acts : Node3D
{
    private static readonly Color Gold = Color.Color8(246, 226, 150), Rope = Color.Color8(255, 148, 138);

    private Match _match = null!;
    private Player _player = null!;
    private Hooks _hooks = null!;
    private double _motes;

    public static Acts Create(Match match, Player player, Hooks hooks) => new() { Name = "Acts", _match = match, _player = player, _hooks = hooks, ProcessPriority = 10 };

    public override void _Ready()
    {
        _match.ZonePlaced += zone => AddChild(ZoneLook.Create(_match, zone));
        _match.Leapt += Leap;
        _match.Volley += Volley;
        _match.Beamed += Beam;
        _match.UltimateUsed += Ultimate;
    }

    private void Leap(Fighter who, Vector3 to)
    {
        Fx.Whip(_hooks.Hand(who), to, Rope, 0.9f, 0.3f);
        if (who != _match.Me)
            return;
        _player.Body.Reel(null, to, (float)P.ExecSpeed);
        Sfx.Play("whoosh", 0.5);
    }

    private void Volley(Fighter who, Enemy[] targets, float gap)
    {
        var mine = who == _match.Me;
        var look = mine ? _player.Eyes.GlobalTransform : new Transform3D(Basis.LookingAt(who.Look), who.At);
        Fx.Volley(look * new Vector3(0, -0.6f, -4), look.Basis, targets, gap);
        if (!mine)
            return;
        Sfx.Play("strike_cast", 0.9);
        _player.Recoil(0.5, 0.035);
    }

    private void Beam(Fighter who, Vector3 from, Vector3 to, float width, Color color)
    {
        var mine = who == _match.Me;
        Fx.Beam(mine ? _hooks.Hand(who) : from, to, width, color, mine ? 7 : 0);
        if (!mine)
            return;
        Sfx.Cue("cytokine_echo", 1);
        _player.Recoil(0.7, 0.045);
    }

    // A wide, slow ring: big enough to notice, thin enough to see through.
    private void Ultimate(Fighter who)
    {
        var color = Match.ColorOf(who.Class.Modes[who.Class.ModeOrder[0]]);
        Fx.OpenRing(who.At + Vector3.Down * 2, color, 34, 0.7f);
        Fx.Bubble(who.At, 30, color, 0.7f);
        Fx.Splats(who.At, color, 16, 1.1f, 60);
        if (ResourceLoader.Exists($"res://assets/audio/cue_{who.Ultimate}.wav")) // the ones that last
            Sfx.Cue(who.Ultimate, 1);
        else
            Sfx.Play("land", 0.9);
    }

    public override void _Process(double delta)
    {
        // Rallied teammates shed ligands for as long as it lasts. My own would fly in my face.
        for (_motes += delta * 16; _motes >= 1; _motes--)
            foreach (var f in _match.Fighters.Values.Where(f => f != _match.Me && f.Hp > 0 && _match.Now < f.RallyUntil))
            {
                var way = new Vector3(GD.Randf() - 0.5f, GD.Randf() - 0.5f, GD.Randf() - 0.5f).Normalized();
                Fx.Drop(f.At, way * (float)GD.RandRange(3, 9.0), Gold, 0.45f, (float)GD.RandRange(0.5, 0.9), -14);
            }
        var me = _match.Me;
        var perks = me is { Hp: > 0 } ? me.Perks : [];
        var matching = _match.Fighters.Values.Any(f => f.Ulting("perfect_match", _match.Now));
        var chasing = false;
        foreach (var enemy in _match.Enemies)
        {
            enemy.Ring(matching);
            var hurt = perks.Contains("chemotaxis") && enemy.Hp < enemy.MaxHp / 2;
            var prey = perks.Contains("most_wanted") && enemy.Species == me!.Wanted || perks.Contains("engulf") && enemy.Hp <= enemy.MaxHp * P.EngulfBelow;
            enemy.Glow(hurt ? Ui.Danger : prey ? Ui.Gold : null);
            enemy.Gem(me != null && me.Marks.Contains(enemy.Species));
            if (!hurt)
                continue;
            var (to, go) = ((enemy.At - me!.At) * new Vector3(1, 0, 1), _player.Body.Speed * new Vector3(1, 0, 1));
            chasing |= go.Length() > 5 && to.Length() > 1 && to.Normalized().Dot(go.Normalized()) > Math.Cos(Mathf.DegToRad(35));
        }
        _player.Chasing = chasing;
        // While Clonal Strike is held, one antibody for every marked species spins up in front of the gun.
        var share = _player.Holding is > 0.1 and var held && held < P.HoldTime ? (float)(held / P.HoldTime) : 0;
        var count = share > 0 && me is { Class.Id: "BCell" } ? me.Marks.Length : 0;
        if (count == 0)
            return;
        var eye = GetViewport().GetCamera3D().GlobalTransform;
        for (var i = 1; i <= count; i++)
        {
            var turn = (float)i / count * Mathf.Tau + share * share * 7;
            var far = 1.9f - 1.1f * share;
            var outward = new Vector3(Mathf.Cos(turn), Mathf.Sin(turn), 0);
            Fx.Piece("antibody", eye.Basis * Basis.LookingAt(outward, Vector3.Back), eye * (outward * far + new Vector3(0, -0.3f, -4 + share)), Ui.Accent, 0.3f);
        }
    }
}
