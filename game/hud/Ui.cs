using System;
using Apoptosis.Rules;
using Godot;

namespace Apoptosis;

/// <summary>The look of everything on screen: wine-crimson and cream, inked, as in Roblox's UiStyle.</summary>
public static class Ui
{
    public static readonly Color Glass = Color.Color8(24, 15, 20), FleshBorder = Color.Color8(118, 44, 58), FleshShadow = Color.Color8(64, 22, 32), Ink = Color.Color8(18, 11, 14),
        Text = Color.Color8(248, 240, 228), Muted = Color.Color8(186, 158, 162), Accent = Color.Color8(92, 212, 232), Gold = Color.Color8(239, 222, 152),
        Health = Color.Color8(92, 222, 134), Danger = Color.Color8(232, 68, 88), Raised = Color.Color8(40, 22, 30), Sheen = Color.Color8(204, 142, 154), Purple = Color.Color8(178, 108, 238);

    public static Color ColorOf(Strength strength) => strength switch { Strength.Rare => Gold, Strength.Mutation => Purple, Strength.Uncommon => Accent, _ => Muted };

    // Roblox gives the height of a line, Godot the size of a letter.
    private const float LetterSize = 0.9f;

    public static Font Title { get; } = GD.Load<Font>("res://assets/fonts/FredokaOne-Regular.ttf");
    public static Font Body { get; } = new FontVariation
    {
        BaseFont = GD.Load<Font>("res://assets/fonts/Nunito.ttf"), VariationOpentype = new Godot.Collections.Dictionary { [TextServerManager.GetPrimaryInterface().NameToTag("wght")] = 400 }, // it is hair-thin on its own
    };

    public static Label Label(Control parent, Rect2 at, int size, Color color, string text = "", HorizontalAlignment align = HorizontalAlignment.Center)
    {
        var label = new Label
        {
            Position = at.Position, Size = at.Size, Text = text, HorizontalAlignment = align, VerticalAlignment = VerticalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore,
            AutowrapMode = align == HorizontalAlignment.Center && at.Size.Y > size * 1.8f ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off,
        };
        label.AddThemeFontOverride("font", Title);
        label.AddThemeConstantOverride("line_spacing", -2);
        Resize(label, size);
        label.AddThemeColorOverride("font_color", color);
        parent.AddChild(label);
        return label;
    }

    public static void Resize(Label label, int size) => label.AddThemeFontSizeOverride("font_size", Mathf.RoundToInt(size * LetterSize));

    public static void Outline(Label label, int width = 3)
    {
        label.AddThemeConstantOverride("outline_size", width);
        label.AddThemeColorOverride("font_outline_color", Ink with { A = 0.85f });
    }

    public static StyleBoxFlat Box(Color fill, float radius, Color? rim = null, float width = 0)
    {
        var box = new StyleBoxFlat { BgColor = fill, BorderColor = rim ?? Colors.Transparent, AntiAliasing = true };
        box.SetCornerRadiusAll((int)radius);
        box.SetBorderWidthAll(Mathf.RoundToInt(width));
        // Roblox draws a rim outside of the panel.
        box.SetExpandMarginAll(Mathf.RoundToInt(width));
        return box;
    }

    public static Panel Panel(Control parent, Rect2 at, StyleBox box)
    {
        var panel = new Panel { Position = at.Position, Size = at.Size, MouseFilter = Control.MouseFilterEnum.Ignore };
        panel.AddThemeStyleboxOverride("panel", box);
        parent.AddChild(panel);
        return panel;
    }

    /// <summary>A dark glossy plate with two drops of fat on it.</summary>
    public static Panel Plate(Control parent, Rect2 at, float radius, Color? accent = null, bool drops = true)
    {
        var plate = Panel(parent, at, Box(Glass with { A = 0.84f }, radius, (accent ?? FleshBorder) with { A = accent == null ? 0.82f : 0.88f }, 2));
        Finish(plate, radius, drops);
        return plate;
    }

    /// <summary>The sheen of glass, and two fat drops in its corners.</summary>
    public static void Finish(Control plate, float radius, bool drops = true)
    {
        var size = plate.Size;
        var sheen = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/hud/sheen.gdshader") };
        sheen.SetShaderParameter("size", size);
        sheen.SetShaderParameter("radius", Math.Max(1, radius - 2)); // the rim bends with this radius on its outside
        plate.Material = sheen;
        if (!drops)
            return;
        var drop = Box(Gold with { A = 0.75f }, 2, Ink with { A = 0.65f }, 1);
        Panel(plate, new Rect2(7, 7, 5, 4), drop);
        Panel(plate, new Rect2(size.X - 12, size.Y - 11, 4, 5), drop);
    }

    public static TextureRect Picture(Control parent, Rect2 at, Texture2D? image)
    {
        var picture = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, Texture = image, Position = at.Position, Size = at.Size, PivotOffset = at.Size / 2, StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = Control.MouseFilterEnum.Ignore, TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps,
        };
        parent.AddChild(picture);
        return picture;
    }

    public static Button Button(Control parent, Rect2 at, string text, int size, Action pressed)
    {
        var button = new Button { Position = at.Position, Size = at.Size, Text = text };
        button.AddThemeFontOverride("font", Title);
        button.AddThemeFontSizeOverride("font_size", Mathf.RoundToInt(size * LetterSize));
        button.AddThemeColorOverride("font_color", Text);
        foreach (var (state, light) in new[] { ("normal", 0f), ("hover", 0.18f), ("pressed", -0.15f), ("focus", 0f) })
            button.AddThemeStyleboxOverride(state, state == "focus"
                ? Box(Colors.Transparent, at.Size.Y / 2, Gold, 2)
                : Box(light >= 0 ? FleshBorder.Lightened(light) : FleshBorder.Darkened(-light), at.Size.Y / 2));
        button.Pressed += pressed;
        parent.AddChild(button);
        return button;
    }

    /// <summary>A drawing that is alive: it leans and squeezes a little. `seed` keeps neighbours out of step; `vigour` above 1 is for something in distress.</summary>
    public static void Squirm(Control drawing, float width, float height, float seed, float vigour = 1)
    {
        var much = (float)Tuning.Feel.Squirm * vigour;
        var t = Time.GetTicksMsec() / 1000f + seed * 7.3f;
        var squeeze = (Mathf.Sin(t * 2.1f) + 0.5f * Mathf.Sin(t * 3.7f + seed)) * 0.022f * much;
        drawing.RotationDegrees = (Mathf.Sin(t * 1.3f) + 0.6f * Mathf.Sin(t * 2.9f + seed)) * 1.5f * much;
        drawing.Scale = new Vector2(width * (1 + squeeze), height * (1 - squeeze));
    }
}
