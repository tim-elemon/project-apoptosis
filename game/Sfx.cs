using System.Collections.Generic;
using System.IO;
using System.Linq;
using Apoptosis.Rules;
using Godot;

namespace Apoptosis;

/// <summary>Sounds that come from the player's own head. Never faster than normal: that raises the pitch.</summary>
public static class Sfx
{
    private const int Voices = 4; // of one sound at once
    private static readonly HashSet<string> Outside = ["beep", "alarm", "flatline", "charge", "shock"];
    private static readonly Dictionary<string, AudioStreamPlayer[]> Players = [];
    private static readonly Dictionary<string, int> Turn = [];

    public static void Play(string name, double volume, double speed = 1)
    {
        if (!Players.TryGetValue(name, out var players) || !GodotObject.IsInstanceValid(players[0]))
            Players[name] = players = Load(name);
        // Each voice has its own player: volume and speed belong to the player and would also change what still sounds.
        var player = players[Turn[name] = (Turn.GetValueOrDefault(name) + 1) % Voices];
        player.VolumeLinear = (float)(volume * Tuning.Sound.Volume);
        player.PitchScale = (float)System.Math.Min(speed, 1);
        if (DisplayServer.GetName() != "headless") // a test that ends during a sound would report it as a leak
            player.Play();
    }

    /// <summary>One of the sounds for pickups, buffs and ultimates.</summary>
    public static void Cue(string name, double volume, double speed = 1) => Play("cue_" + name, volume * Tuning.Sound.Cards, speed);

    private static AudioStreamPlayer[] Load(string name)
    {
        if (AudioServer.GetBusIndex("Outside") < 0)
            MakeBuses();
        var players = new AudioStreamPlayer[Voices];
        for (var i = 0; i < Voices; i++)
        {
            players[i] = new AudioStreamPlayer { Stream = name.EndsWith(".wav") ? AudioStreamWav.LoadFromFile(name) : GD.Load<AudioStream>($"res://assets/audio/{name}.wav"), Bus = Outside.Contains(name) ? "Outside" : "Master" };
            ((SceneTree)Engine.GetMainLoop()).Root.AddChild(players[i]);
        }
        return players;
    }

    // Many sounds at once must not crackle. What comes from outside the body is dull and echoes.
    private static void MakeBuses()
    {
        AudioServer.AddBusEffect(0, new AudioEffectHardLimiter { CeilingDb = -1 });
        AudioServer.AddBus();
        var bus = AudioServer.BusCount - 1;
        AudioServer.SetBusName(bus, "Outside");
        AudioServer.SetBusSend(bus, "Master");
        AudioServer.AddBusEffect(bus, new AudioEffectLowPassFilter { CutoffHz = (float)Tuning.Patient.Outside, Db = AudioEffectFilter.FilterDB.Filter24Db });
        AudioServer.AddBusEffect(bus, new AudioEffectReverb { RoomSize = 0.8f, Damping = 0.5f, Dry = 0.8f, Wet = 0.35f });
    }

    /// <summary>Steps and landings: 0 dry as in Roblox, 1 damp, 2 damp without the flesh letting go.</summary>
    public static int Wetness { get; private set; } = 1;

    // WAV files in sound_options/ come after the three of our own. Not in the finished game: the folder is only on this PC.
    private static string[] Extra { get; } = Options();

    private static string[] Options()
    {
        var folder = ProjectSettings.GlobalizePath("res://sound_options");
        return Directory.Exists(folder) ? [.. Directory.GetFiles(folder, "*.wav", new EnumerationOptions { RecurseSubdirectories = true }).Order()] : [];
    }

    public static string StepName => Wetness < 3 ? new[] { "dry", "damp", "damp 2" }[Wetness] : Path.GetFileNameWithoutExtension(Extra[Wetness - 3]);

    public static void NextStep()
    {
        Wetness = (Wetness + 1) % (3 + Extra.Length);
        Land();
    }

    public static void Step() => Play(Wetness > 2 ? Extra[Wetness - 3] : Wetness == 0 ? "step" : $"step_wet{Wetness}_{GD.Randi() % 3}", Wetness == 0 ? 0.13 : 0.16, 0.85 + GD.Randf() * 0.15);

    public static void Land() => Play(Wetness > 2 ? Extra[Wetness - 3] : Wetness == 0 ? "land" : $"land_wet{Wetness}", 0.45, Wetness == 0 ? 1 : 0.9 + GD.Randf() * 0.1);
}
