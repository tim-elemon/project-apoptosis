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
        var size = Arg("size", "1920x1080").Split('x');
        GetWindow().Mode = Window.ModeEnum.Windowed; // the game itself starts maximised
        // A title bar would take its height from the picture.
        GetWindow().Borderless = true;
        GetWindow().Position = Vector2I.Zero;
        GetWindow().Size = new Vector2I(size[0].ToInt(), size[1].ToInt());
        AddChild(GD.Load<PackedScene>(Arg("shoot", "")).Instantiate());
        if (Arg("fps", "") != "")
            DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        await ToSignal(GetTree().CreateTimer(Arg("wait", "2").ToFloat()), SceneTreeTimer.SignalName.Timeout);
        if (Arg("fps", "") != "")
        {
            var worst = 0.0;
            var (from, frames) = (Time.GetTicksUsec(), 0);
            for (var last = from; Time.GetTicksUsec() - from < 5e6; frames++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                (worst, last) = (System.Math.Max(worst, (Time.GetTicksUsec() - last) / 1000.0), Time.GetTicksUsec());
            }
            GD.Print($"{frames / 5} frames a second, the slowest took {worst:0.0} ms, {RenderingServer.GetVideoAdapterName()}");
        }
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var picture = GetViewport().GetTexture().GetImage();
        if (picture.GetSize() != GetWindow().Size || Arg("size", "1920x1080") != $"{picture.GetWidth()}x{picture.GetHeight()}")
            GD.PushError($"The picture is {picture.GetSize()}, not {Arg("size", "1920x1080")}: the screen is too small");
        picture.SavePng("res://" + Arg("out", "shots/shot.png"));
        GetTree().Quit();
    }
}
