using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Apoptosis;

/// <summary>The painted models at the size and place Roblox gives them (HANDOFF 4b). They point to -Z.</summary>
public static class Models
{
    // By Roblox's name: the file, its factor to studs, and what moves its origin to Roblox's pivot.
    private static readonly Dictionary<string, (string File, float Factor, Vector3 Move)> Files = new()
    {
        ["NktShotgunModel"] = ("nkt_shotgun", 1.65f, new(0, -0.01f, -0.05f)),
        ["NktDoubleModel"] = ("nkt_double", 1.658f, new(0, -0.007f, -0.2f)),
        ["MacrophageGunModel"] = ("macrophage_gun", 1.829f, new(0, -0.59f, 0.03f)),
        ["MacrophageMortarModel"] = ("macrophage_mortar", 1.704f, new(0, -0.483f, -0.01f)),
        ["NeutrophilSmgModel"] = ("neutrophil_smg", 2.039f, new(0, -0.692f, 0.206f)),
        ["NeutrophilSprayModel"] = ("neutrophil_spray", 1.897f, new(0, -0.581f, 0.215f)),
        ["BCellSniperModel"] = ("bcell_sniper", 1.454f, new(0, 0.03f, 0.03f)),
        ["BCellRepeaterModel"] = ("bcell_repeater", 1.603f, new(0, 0.069f, -0.122f)),
        ["antibody"] = ("antibody", 1, Vector3.Zero),
        ["StaphModel"] = ("staph", 3.17f, new(-0.04f, -1.82f, -0.25f)),
        ["StrepModel"] = ("streptococcus", 2.34f, new(-0.03f, -1.32f, -0.46f)),
        ["SalmonellaModel"] = ("salmonella", 2.625f, new(0, -1.45f, 0)),
        ["EColiModel"] = ("bacterium", 2.61f, new(0, -1.43f, 0)),
        ["KlebsiellaModel"] = ("klebsiella", 2.81f, new(0, -1.52f, 0)),
        ["TuberculosisModel"] = ("tuberculosis", 2.8f, new(-0.03f, -1.54f, 0.04f)),
        ["InfluenzaModel"] = ("influenza", 3, new(0, -1.65f, 0)),
        ["AspergillusModel"] = ("aspergillus", 3, new(0, -1.65f, 0)),
        ["EntamoebaModel"] = ("entamoeba", 3, new(0, -1.65f, 0)),
        ["CandidaModel"] = ("candida", 3, new(0, -1.65f, 0)),
        ["TrypanosomaModel"] = ("trypanosoma", 3, new(0, -1.65f, 0)),
        ["TumorModel"] = ("tumor", 2.25f, new(-0.02f, -1.62f, -0.09f)),
    };

    /// <summary>A pivot with the model's parts in it, each a MeshInstance3D by its own name.</summary>
    public static Node3D Load(string name)
    {
        var (file, factor, move) = Files[name];
        var pivot = new Node3D { Name = name };
        foreach (var part in Parts(file))
        {
            part.Transform = new Transform3D(Basis.Identity.Scaled(Vector3.One * factor), move);
            pivot.AddChild(part);
        }
        return pivot;
    }

    /// <summary>One piece of fx_props, around its own middle.</summary>
    public static MeshInstance3D Prop(string name)
    {
        var parts = Parts("fx_props").ToList();
        foreach (var other in parts.Where(p => p.Name != name))
            other.Free();
        return parts.First(p => GodotObject.IsInstanceValid(p));
    }

    /// <summary>Its painted glow as strong as Roblox shows it on enemies. The material is shared, so once is enough for all of its kind.</summary>
    public static void Dim(MeshInstance3D part, float glow = 0.45f)
    {
        using var look = (BaseMaterial3D)part.Mesh.SurfaceGetMaterial(0);
        look.EmissionEnergyMultiplier = glow;
    }

    /// <summary>Everything a fight needs. Whoever holds this keeps it loaded: reading a model when its first enemy appears stops the game for 150 ms.</summary>
    public static List<PackedScene> All() => [.. Files.Values.Select(m => m.File).Append("fx_props").Select(Scene)];

    private static PackedScene Scene(string file) => GD.Load<PackedScene>($"res://assets/models/{file}.glb");

    private static IEnumerable<MeshInstance3D> Parts(string file)
    {
        var scene = Scene(file).Instantiate();
        var parts = scene.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>().ToList();
        foreach (var part in parts)
        {
            part.Owner = null;
            part.GetParent().RemoveChild(part);
            part.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        }
        scene.Free();
        return parts;
    }
}
