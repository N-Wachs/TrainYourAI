using Godot;
using TrainYourAI.Simulation.Hardware;

namespace TrainYourAI.Game.Garage;

/// <summary>Finds and loads the models of the parts. While a model is missing, a simple shape takes its place.</summary>
public static class PartModels
{
    private const string PartFolder = "res://models/parts/";
    private const string RoomFolder = "res://models/room/";

    private static readonly Dictionary<string, PackedScene?> Scenes = [];

    /// <param name="isFirstPc">The old office tower at the desk looks different from a new small case.</param>
    public static Node3D CreatePart(PartId part, bool isFirstPc = false)
    {
        return LoadModel(PartFolder, GetFileName(part, isFirstPc)) ?? StandInParts.Create(part);
    }

    /// <summary>A model that is not a part, for example a cable. Null if there is none.</summary>
    public static Node3D? CreateExtra(string name) => LoadModel(PartFolder, name) ?? LoadModel(RoomFolder, name);

    public static string GetFileName(PartId part, bool isFirstPc = false)
    {
        string brand = (part.Kind, part.Brand) switch
        {
            (PartKinds.Case, 0) => "boxwood",
            (PartKinds.Case, _) => "monolit",
            (PartKinds.Board, 0) => "motherlode",
            (PartKinds.Board, _) => "baseline",
            (PartKinds.Cpu, 0) => "corvex",
            (PartKinds.Cpu, _) => "quillon",
            (PartKinds.Cooler, 0) => "brrr",
            (PartKinds.Cooler, _) => "zephyrine",
            (PartKinds.Ram, 0) => "memento",
            (PartKinds.Ram, _) => "hippocamp",
            (PartKinds.Gpu, 0) => "voltara",
            (PartKinds.Gpu, 1) => "pyrrhon",
            (PartKinds.Gpu, _) => "boreon",
            (PartKinds.Ssd, 0) => "attik",
            (PartKinds.Ssd, _) => "hoardr",
            (_, 0) => "ohmage",
            _ => "steadfast",
        };

        if (isFirstPc && part is { Kind: PartKinds.Case, Tier: 0, Brand: 0 })
        {
            return "case_old";
        }

        return part.Kind switch
        {
            PartKinds.Case => $"case_{brand}_{Math.Min(part.Tier, 2) + 1}",
            PartKinds.Board => $"board_{brand}_{Math.Min(part.Tier, 3) + 1}",
            PartKinds.Gpu => $"gpu_{brand}_{GetGpuSize(part.Tier)}",
            _ => $"{part.Kind}_{brand}",
        };
    }

    /// <summary>1 to 3 fans: small cards at the start, long ones for the high tiers.</summary>
    public static int GetGpuSize(int tier) => tier < 2 ? 1 : tier < 6 ? 2 : 3;

    private static Node3D? LoadModel(string folder, string name)
    {
        string path = $"{folder}{name}.glb";
        if (!Scenes.TryGetValue(path, out PackedScene? scene))
        {
            scene = ResourceLoader.Exists(path) ? ResourceLoader.Load<PackedScene>(path) : null;
            Scenes[path] = scene;
        }

        if (scene == null)
        {
            return null;
        }

        var model = scene.Instantiate<Node3D>();
        if (folder == PartFolder)
        {
            PartMaterials.Apply(model);
        }
        else
        {
            RoomMaterials.Apply(model);
        }

        return model;
    }
}
