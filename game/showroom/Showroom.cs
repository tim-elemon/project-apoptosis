using System.Linq;
using Godot;

namespace Apoptosis;

/// <summary>Phase 0's test room: shows every model and picture, and plays every sound once with "-- sounds".</summary>
public partial class Showroom : Node3D
{
    private const float Gap = 9;
    private const int PerRow = 8;

    public override void _Ready()
    {
        var names = ResourceLoader.ListDirectory("res://assets/models").Where(f => f.EndsWith(".glb")).ToArray();
        for (var i = 0; i < names.Length; i++)
        {
            var model = GD.Load<PackedScene>("res://assets/models/" + names[i]).Instantiate<Node3D>();
            AddChild(model);
            var box = Bounds(model);
            var scale = 6 / Mathf.Max(box.Size.X, Mathf.Max(box.Size.Y, box.Size.Z));
            var spot = new Vector3((i % PerRow - (PerRow - 1) / 2f) * Gap, 0, i / PerRow * -Gap);
            model.Scale = Vector3.One * scale;
            model.Position = spot - box.GetCenter() * scale;
            AddChild(new Label3D { Text = names[i], Position = spot + new Vector3(0, -3.9f, 2), PixelSize = 0.012f });
        }
        var sounds = ResourceLoader.ListDirectory("res://assets/audio").Where(f => f.EndsWith(".wav")).ToArray();
        var broken = sounds.Count(f => GD.Load<AudioStream>("res://assets/audio/" + f).GetLength() <= 0);
        GD.Print($"SHOWROOM {names.Length} models, {sounds.Length} sounds, {broken} without length");
        if (OS.GetCmdlineUserArgs().Contains("sounds"))
            PlayAll(sounds);
    }

    private async void PlayAll(string[] sounds)
    {
        var player = new AudioStreamPlayer();
        AddChild(player);
        foreach (var name in sounds.Where(s => s != "room.wav"))
        {
            GD.Print(name);
            player.Stream = GD.Load<AudioStream>("res://assets/audio/" + name);
            player.Play();
            await ToSignal(player, AudioStreamPlayer.SignalName.Finished);
        }
    }

    private static Aabb Bounds(Node3D model)
    {
        Aabb? all = null;
        foreach (var mesh in model.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>())
        {
            var box = mesh.Transform * mesh.GetAabb();
            all = all?.Merge(box) ?? box;
        }
        return all ?? new Aabb(Vector3.Zero, Vector3.One);
    }
}
