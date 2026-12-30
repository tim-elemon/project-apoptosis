using Godot;

namespace Apoptosis;

/// <summary>Every action with its keys and gamepad buttons. In code, because the settings will change them.</summary>
public static class Keys
{
    public static void Register()
    {
        Add("forward", Of(Key.W), Of(Key.Up), Of(JoyAxis.LeftY, -1));
        Add("back", Of(Key.S), Of(Key.Down), Of(JoyAxis.LeftY, 1));
        Add("left", Of(Key.A), Of(Key.Left), Of(JoyAxis.LeftX, -1));
        Add("right", Of(Key.D), Of(Key.Right), Of(JoyAxis.LeftX, 1));
        Add("look_up", Of(JoyAxis.RightY, -1));
        Add("look_down", Of(JoyAxis.RightY, 1));
        Add("look_left", Of(JoyAxis.RightX, -1));
        Add("look_right", Of(JoyAxis.RightX, 1));
        Add("jump", Of(Key.Space), Of(JoyButton.A));
        Add("slide", Of(Key.C), Of(Key.Ctrl), Of(JoyButton.B));
        Add("fire", Of(MouseButton.Left), Of(JoyAxis.TriggerRight, 1));
        Add("aim", Of(MouseButton.Right), Of(JoyAxis.TriggerLeft, 1));
        Add("reload", Of(Key.R), Of(JoyButton.X));
        Add("ability", Of(Key.F), Of(JoyButton.Y));
        Add("ultimate", Of(Key.Q), Of(JoyButton.RightStick));
        Add("slot1", Of(Key.Key1));
        Add("slot2", Of(Key.Key2));
        Add("slot3", Of(Key.Key3));
        Add("previous", Of(MouseButton.WheelUp), Of(JoyButton.LeftShoulder));
        Add("next", Of(MouseButton.WheelDown), Of(JoyButton.RightShoulder));
        Add("dash", Of(Key.Shift), Of(JoyButton.LeftStick));
    }

    private static void Add(string action, params InputEvent[] events)
    {
        if (InputMap.HasAction(action))
            return;
        InputMap.AddAction(action, 0.15f);
        foreach (var e in events)
            InputMap.ActionAddEvent(action, e);
    }

    // By place on the keyboard, so that WASD also works on a French one.
    private static InputEventKey Of(Key key) => new() { PhysicalKeycode = key };
    private static InputEventMouseButton Of(MouseButton button) => new() { ButtonIndex = button };
    private static InputEventJoypadButton Of(JoyButton button) => new() { ButtonIndex = button };
    private static InputEventJoypadMotion Of(JoyAxis axis, float way) => new() { Axis = axis, AxisValue = way };
}
