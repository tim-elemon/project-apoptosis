using Godot;

namespace Apoptosis;

/// <summary>The sniper's scope: a thin ring with cross lines.</summary>
public partial class Scope : Control
{
    public override void _Draw()
    {
        var middle = Size / 2;
        DrawArc(middle, Size.X / 2, 0, Mathf.Tau, 96, Ui.Accent with { A = 0.82f }, 2.5f, true);
        DrawLine(new Vector2(0, middle.Y), new Vector2(Size.X, middle.Y), Ui.Accent with { A = 0.65f }, 1);
        DrawLine(new Vector2(middle.X, 0), new Vector2(middle.X, Size.Y), Ui.Accent with { A = 0.65f }, 1);
    }
}
