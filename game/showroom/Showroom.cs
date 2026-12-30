using System.Linq;
using Godot;

namespace Apoptosis;

/// <summary>Phase 0's test room: shows every model, picture and font, one model in parts with "-- model=staph", and plays every sound once with "-- sounds".</summary>
public partial class Showroom : Node3D
{
    private const float Gap = 8.6f;
    private const int PerRow = 11;
    private const int PicturesPerRow = 16;

    public override void _Ready()
    {
        if (Shoot.Arg("model", "") is { Length: > 0 } only)
        {
            if (!ResourceLoader.Exists($"res://assets/models/{only}.glb"))
            {
                GD.PushError("no such model: " + only);
                return;
            }
            var root = GD.Load<PackedScene>($"res://assets/models/{only}.glb").Instantiate();
            var parts = root.FindChildren("*", "MeshInstance3D", true, false);
            for (var i = 0; i < parts.Count; i++)
            {
                var part = (MeshInstance3D)parts[i];
                part.Owner = null;
                part.GetParent().RemoveChild(part);
                Place(part, part.Name, new Vector3((i % 5 - (Mathf.Min(parts.Count, 5) - 1) / 2f) * 18, 2 + ((parts.Count - 1) / 5 / 2f - i / 5) * 17, 0), 13);
            }
            root.Free();
            return;
        }
        var names = Files("res://assets/models", ".glb").Select(f => f.GetFile()).ToArray();
        for (var i = 0; i < names.Length; i++)
            Place(GD.Load<PackedScene>("res://assets/models/" + names[i]).Instantiate<Node3D>(), names[i],
                new Vector3((i % PerRow - (PerRow - 1) / 2f) * Gap, i / PerRow * -Gap, 0), 6);
        var pictures = new[] { "textures", "ui" }.SelectMany(d => Files($"res://assets/{d}", ".png", ".jpg")).ToArray();
        for (var i = 0; i < pictures.Length; i++)
        {
            var picture = GD.Load<Texture2D>(pictures[i]);
            var spot = new Vector3((i % PicturesPerRow - (PicturesPerRow - 1) / 2f) * 5.6f, 20 - i / PicturesPerRow * 6.2f, 0);
            AddChild(new Sprite3D { Texture = picture, Position = spot, PixelSize = 4.6f / Mathf.Max(picture.GetWidth(), picture.GetHeight()) });
            Caption(pictures[i].GetFile().GetBaseName(), spot + new Vector3(0, -2.8f, 0));
        }
        var fonts = Files("res://assets/fonts", ".ttf");
        for (var i = 0; i < fonts.Length; i++)
            AddChild(new Label3D { Text = fonts[i].GetFile() + " 0123", Font = GD.Load<Font>(fonts[i]), FontSize = 72, PixelSize = 0.012f, Position = new Vector3((i - 2) * 18, 25, 0) });
        var sounds = Files("res://assets/audio", ".wav");
        var broken = sounds.Count(f => GD.Load<AudioStream>(f).GetLength() <= 0);
        GD.Print($"SHOWROOM {names.Length} models, {pictures.Length} pictures, {fonts.Length} fonts, {sounds.Length} sounds, {broken} without length");
        if (OS.GetCmdlineUserArgs().Contains("sounds"))
            PlayAll(sounds);
    }

    private void Place(Node3D model, string name, Vector3 spot, float size)
    {
        AddChild(model);
        var box = Bounds(model);
        model.Transform = Transform3D.Identity;
        model.Scale = Vector3.One * size / Mathf.Max(box.Size.X, Mathf.Max(box.Size.Y, box.Size.Z));
        model.Rotation = new Vector3(0, Mathf.DegToRad(125), 0);
        model.Position = spot - model.Basis * box.GetCenter();
        Caption(name, spot + new Vector3(0, size * -0.65f, 4));
    }

    private static string[] Files(string folder, params string[] endings) =>
        ResourceLoader.ListDirectory(folder).Where(f => endings.Any(f.EndsWith)).Select(f => folder + "/" + f).ToArray();

    private void Caption(string text, Vector3 at) => AddChild(new Label3D { Text = text, Position = at, PixelSize = 0.012f, FontSize = 52 });

    private async void PlayAll(string[] sounds)
    {
        var player = new AudioStreamPlayer();
        AddChild(player);
        foreach (var name in sounds.Where(s => !s.EndsWith("/room.wav")))
        {
            GD.Print(name);
            player.Stream = GD.Load<AudioStream>(name);
            player.Play();
            await ToSignal(player, AudioStreamPlayer.SignalName.Finished);
        }
    }

    private static Aabb Bounds(Node3D model)
    {
        if (model is MeshInstance3D alone)
            return alone.GetAabb();
        Aabb? all = null;
        foreach (var mesh in model.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>())
        {
            var box = mesh.Transform * mesh.GetAabb();
            all = all?.Merge(box) ?? box;
        }
        return all ?? new Aabb(Vector3.Zero, Vector3.One);
    }
}
