using System.Collections.Generic;
using Apoptosis.Rules;
using Godot;

namespace Apoptosis;

/// <summary>Sounds that come from the player's own head. Never faster than normal: that raises the pitch.</summary>
public static class Sfx
{
    private static readonly Dictionary<string, AudioStreamPlayer> Players = [];

    public static void Play(string name, double volume, double speed = 1)
    {
        if (!Players.TryGetValue(name, out var player) || !GodotObject.IsInstanceValid(player))
        {
            player = new AudioStreamPlayer { Stream = GD.Load<AudioStream>($"res://assets/audio/{name}.wav"), MaxPolyphony = 4 };
            ((SceneTree)Engine.GetMainLoop()).Root.AddChild(player);
            Players[name] = player;
        }
        player.VolumeLinear = (float)(volume * Tuning.Sound.Volume);
        player.PitchScale = (float)System.Math.Min(speed, 1);
        if (DisplayServer.GetName() != "headless") // a test that ends during a sound would report it as a leak
            player.Play();
    }

    /// <summary>How wet steps and landings sound: 0 as in Roblox, 1 damp, 2 wet, 3 soaked.</summary>
    public static int Wetness { get; set; } = 2;

    public static void Step() => Play(Wetness == 0 ? "step" : $"step_wet{Wetness}_{GD.Randi() % 3}", Wetness == 0 ? 0.13 : 0.16, 0.85 + GD.Randf() * 0.15);

    public static void Land() => Play(Wetness == 0 ? "land" : $"land_wet{Wetness}", 0.45, Wetness == 0 ? 1 : 0.9 + GD.Randf() * 0.1);
}
