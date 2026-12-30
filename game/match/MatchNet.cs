using System.Collections.Generic;
using System;
using System.Linq;
using Apoptosis.Rules;
using Godot;

namespace Apoptosis;

// Several players in one match. Everybody moves their own body and says where it is; the host tells the rest.
public partial class Match
{
    public const int Port = 24870;
    public const int MostPlayers = 4;
    private const double TellEvery = 1 / 30.0, EnemiesEvery = 1 / 20.0;
    private const int Row = 9, Rows = 25; // numbers per enemy, and enemies per packet: more would not fit into one

    public static string Version => ProjectSettings.GetSetting("application/config/version", "dev").AsString();

    /// <summary>Why I am no longer in the match.</summary>
    public event Action<string>? Lost;

    private double _untilTell, _untilEnemies;
    private float _yaw, _pitch;

    /// <summary>Lets others on this PC join. False if a game here is open already.</summary>
    public bool Open()
    {
        try
        {
            new System.Net.Sockets.UdpClient(new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, Port)).Dispose();
        }
        catch (System.Net.Sockets.SocketException)
        {
            return false; // asking Godot instead would leave an error in the log
        }
        var peer = new ENetMultiplayerPeer();
        peer.SetBindIP("127.0.0.1"); // shortcut: this PC only, so Windows asks nothing; joining over the internet comes in phase 9
        if (peer.CreateServer(Port, MostPlayers - 1) != Error.Ok)
            return false;
        Multiplayer.MultiplayerPeer = peer;
        Multiplayer.PeerDisconnected += Leave;
        return _open = true;
    }

    /// <summary>Joins a match and answers through Placed, or Lost.</summary>
    public void JoinAt(string address, string classId, int level, params string[] perks)
    {
        var peer = new ENetMultiplayerPeer();
        if (peer.CreateClient(address, Port) != Error.Ok)
        {
            Lost?.Invoke("That address does not work.");
            return;
        }
        Multiplayer.MultiplayerPeer = peer;
        _knock = () => RpcId(Host, nameof(AskIn), Version, classId, level, perks, Arena.StageId, Level.Id);
        Multiplayer.ConnectedToServer += _knock;
        Multiplayer.ConnectionFailed += NobodyThere;
        Multiplayer.ServerDisconnected += HostGone;
        GetTree().CreateTimer(5).Connect(SceneTreeTimer.SignalName.Timeout, Callable.From(() =>
        {
            if (IsInstanceValid(this) && IsInsideTree())
                GiveUp();
        }));
    }

    // The network itself only gives up after half a minute.
    private void GiveUp()
    {
        if (Multiplayer.MultiplayerPeer.GetConnectionStatus() != MultiplayerPeer.ConnectionStatus.Connected)
            NobodyThere();
    }

    private bool _open;
    private Action? _knock;
    private void NobodyThere() => Lost?.Invoke("Nobody hosts a match there.");
    private void HostGone() => Lost?.Invoke("The host has left the match.");

    private List<PackedScene> _models = [];

    public override void _EnterTree() => _models = Models.All();

    public override void _ExitTree()
    {
        _models.ForEach(m => m.Dispose()); // or .NET still holds them when Godot is already gone
        if (_open)
            Multiplayer.PeerDisconnected -= Leave;
        if (_knock != null)
        {
            Multiplayer.ConnectedToServer -= _knock;
            Multiplayer.ConnectionFailed -= NobodyThere;
            Multiplayer.ServerDisconnected -= HostGone;
        }
        Multiplayer.MultiplayerPeer?.Close();
        Multiplayer.MultiplayerPeer = new OfflineMultiplayerPeer();
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer)]
    private void AskIn(string version, string classId, int level, string[] perks, string stage, string bed)
    {
        var id = Multiplayer.GetRemoteSenderId();
        if (!Multiplayer.IsServer() || Fighters.ContainsKey(id))
            return;
        if (version != Version || Classes.Roster.All(c => c.Id != classId))
        {
            RpcId(id, nameof(ShowRefused), $"The host plays version {Version}, you play {version}. Both need the same one.");
            return;
        }
        if (stage != Arena.StageId || bed != Level.Id)
        {
            RpcId(id, nameof(ShowElsewhere), Arena.StageId, Level.Id);
            return;
        }
        // Everybody hears of the new one, and the new one of everybody and everything.
        level = Math.Clamp(level, 1, Progression.Max);
        Rpc(nameof(ShowJoined), id, classId, level, Allowed(classId, level, perks));
        foreach (var f in Fighters.Values)
        {
            if (f.Id != id)
            {
                RpcId(id, nameof(ShowJoined), f.Id, f.Class.Id, f.Level, f.Perks.ToArray());
                RpcId(id, nameof(ShowBuild), f.Id, f.Class.Id, f.Level, f.Perks.ToArray(), f.Owned.ToArray());
            }
            Sync(f);
        }
        RpcId(id, nameof(ShowClock), Now, Arena.Layout);
        foreach (var e in Enemies)
            RpcId(id, nameof(ShowSpawn), e.Def.Id, e.No, e.At);
        foreach (var b in _bolts)
            RpcId(id, nameof(ShowBolt), b.No, b.At, b.Speed, b.Color, BoltSize, 0f, (float)(b.Until - Now), false);
        foreach (var g in _globs)
            RpcId(id, nameof(ShowBolt), g.No, g.At, g.Speed, g.Color, g.Size, g.Fall, (float)(g.Until - Now), g.Reach != null);
        foreach (var z in Zones)
            RpcId(id, nameof(ShowZone), z.No, z.Kind, z.Owner.Id, z.At, (float)z.Radius, z.Until, z.Acid);
        SendBoard(Board, id);
        Revive(Fighters[id]);
    }

    [Rpc(CallLocal = true)]
    private void ShowJoined(int id, string classId, int level, string[] perks)
    {
        if (Fighters.ContainsKey(id))
            return; // me
        var mate = Mate.Create(Classes.Roster.First(c => c.Id == classId));
        AddChild(mate);
        Join(id, mate, classId, level, perks);
    }

    /// <summary>The match is in another organ or bed: go there and ask again.</summary>
    public event Action<string, string>? Elsewhere;

    [Rpc]
    private void ShowElsewhere(string stage, string bed) => Elsewhere?.Invoke(stage, bed);

    [Rpc]
    private void ShowRefused(string why) => Lost?.Invoke(why);

    private void Leave(long id)
    {
        if (!Fighters.TryGetValue((int)id, out var gone))
            return;
        foreach (var zone in Zones.Where(z => z.Owner == gone).ToList())
            Take(zone);
        Rpc(nameof(ShowLeft), (int)id);
        if (_state.RecordPick((int)id)) // nobody waits for their card
            BeginShift();
    }

    [Rpc(CallLocal = true)]
    private void ShowLeft(int id)
    {
        if (!Fighters.Remove(id, out var gone))
            return;
        gone.Hp = 0; // lets go of whatever hangs on their hook
        gone.Body.QueueFree();
    }

    // shortcut: half the travel time late, which nobody sees on one PC; measure it when playing over the internet.
    [Rpc]
    private void ShowClock(double now, int layout)
    {
        Arena.MoveTo(now, 1);
        if (layout != Arena.Layout)
            Arena.SetLayout(layout);
    }

    /// <summary>Where I look, for the others.</summary>
    public void Facing(float yaw, float pitch) => (_yaw, _pitch) = (yaw, pitch);

    private void Tell(double dt)
    {
        _untilTell -= dt;
        if (_untilTell <= 0 && Me is { } me && Multiplayer.GetPeers().Length > 0)
        {
            _untilTell = TellEvery;
            Rpc(nameof(ShowBody), me.Body.GlobalPosition, _yaw, _pitch);
        }
        _untilEnemies -= dt;
        if (_untilEnemies > 0 || !Multiplayer.IsServer() || Multiplayer.GetPeers().Length == 0)
            return;
        _untilEnemies = EnemiesEvery;
        Rpc(nameof(ShowNow), Now);
        foreach (var some in Enemies.Chunk(Rows))
        {
            var rows = new float[some.Length * Row];
            for (var i = 0; i < some.Length; i++)
                some[i].Write(rows.AsSpan(i * Row, Row));
            Rpc(nameof(ShowEnemies), rows);
        }
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.UnreliableOrdered)]
    private void ShowBody(Vector3 at, float yaw, float pitch)
    {
        if (!at.IsFinite() || !float.IsFinite(yaw) || !float.IsFinite(pitch) || !Fighters.TryGetValue(Multiplayer.GetRemoteSenderId(), out var f) || f.Body is not Mate mate)
            return;
        f.Look = Vector3.Forward.Rotated(Vector3.Up, yaw);
        mate.MoveTo(at, yaw, pitch);
    }

    [Rpc(TransferMode = MultiplayerPeer.TransferModeEnum.UnreliableOrdered)]
    private void ShowNow(double now) => Arena.Now += Math.Abs(now - Arena.Now) > 0.25 ? now - Arena.Now : (now - Arena.Now) * 0.1;

    [Rpc(TransferMode = MultiplayerPeer.TransferModeEnum.UnreliableOrdered)]
    private void ShowEnemies(float[] rows)
    {
        for (var i = 0; i + Row <= rows.Length; i += Row)
            Enemies.Find(e => e.No == (int)rows[i])?.Read(rows.AsSpan(i, Row), EnemiesEvery);
    }
}
