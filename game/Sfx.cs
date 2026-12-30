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
        player.Play();
    }
}
