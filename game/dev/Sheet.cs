using Godot;

namespace Apoptosis;

/// <summary>Repeats a row of effects in front of the camera, to compare with docs/reference/effects_sheet.jpg.</summary>
public partial class Sheet : Node3D
{
    private double _next;

    public override void _Process(double delta)
    {
        _next -= delta;
        if (_next > 0)
            return;
        _next = 0.3;
        var c = GetViewport().GetCamera3D().GlobalTransform;
        var (yellow, blue) = (Color.Color8(255, 200, 60), Color.Color8(90, 150, 235));
        Fx.Tracer(c * new Vector3(-2, -1, -3), c * new Vector3(-14, 2, -40), Color.Color8(255, 140, 150), 0.05f);
        Fx.Splats(c * new Vector3(-10, 4, -20), yellow, 14, 1.2f, 22);
        Fx.OpenRing(c * new Vector3(-4, 4, -20), yellow, 3.4f, 0.24f);
        Fx.Splats(c * new Vector3(-4, 4, -20), blue, 14, 1.2f, 22);
        Fx.Gibs("chunk", c * new Vector3(4, 5, -20), Color.Color8(235, 120, 50), 6, 1, 18);
        Fx.Whip(c * new Vector3(-10, -2, -18), c * new Vector3(4, -2, -18), Color.Color8(255, 148, 138), 0.5f, 0.4f);
    }
}
