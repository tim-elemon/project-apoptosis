using System.Linq;
using Godot;

namespace Apoptosis;

/// <summary>Loads the scene named by shoot=, waits and saves what the window shows. Used by tools/shoot.sh.</summary>
public partial class Shoot : Node
{
    public static string Arg(string name, string fallback) =>
        OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith(name + "="))?[(name.Length + 1)..] ?? fallback;

    public override async void _Ready()
    {
        AddChild(GD.Load<PackedScene>(Arg("shoot", "")).Instantiate());
        await ToSignal(GetTree().CreateTimer(Arg("wait", "2").ToFloat()), SceneTreeTimer.SignalName.Timeout);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        GetViewport().GetTexture().GetImage().SavePng("res://" + Arg("out", "shots/shot.png"));
        GetTree().Quit();
    }
}
