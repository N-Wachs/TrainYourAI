using Godot;
using TrainYourAI.Simulation.Hardware;

namespace TrainYourAI.Game.Garage;

/// <summary>Finds and loads the models of the parts. While a model is missing, a simple shape takes its place.</summary>
public static class PartModels
{
    private const string PartFolder = "res://models/parts/";
    private const string ServerFolder = "res://models/server/";
    private const string RoomFolder = "res://models/room/";

    private static readonly Dictionary<string, PackedScene?> Scenes = [];

    /// <param name="isFirstPc">The old office tower at the desk looks different from a new small case.</param>
    public static Node3D CreatePart(PartId part, bool isFirstPc = false)
    {
        return part.Form == PartForms.Server
            ? ServerMaterials.Load(GetFileName(part))
            : LoadModel(PartFolder, GetFileName(part, isFirstPc)) ?? StandInParts.Create(part);
    }

    /// <summary>Where the model of a part or server module lies, to load it in the background.</summary>
    public static string GetPath(PartId part) => $"{(part.Form == PartForms.Server ? ServerFolder : PartFolder)}{GetFileName(part)}.glb";

    /// <summary>A model that is not a part, for example a cable. Null if there is none.</summary>
    public static Node3D? CreateExtra(string name) => LoadModel(PartFolder, name) ?? LoadModel(RoomFolder, name);

    public static string GetFileName(PartId part, bool isFirstPc = false)
    {
        if (part.Form == PartForms.Server)
        {
            return ServerMaterials.GetModuleName(part.Kind, part.Brand, part.Tier);
        }

        string brand = (part.Kind, part.Brand) switch
        {
            (PartKinds.Case, 0) => "boxwood",
            (PartKinds.Case, _) => "monolit",
            (PartKinds.Board, 0) => "motherlode",
            (PartKinds.Board, _) => "baseline",
            (PartKinds.Cpu, 0) => "corvex",
            (PartKinds.Cpu, 1) => "quillon",
            (PartKinds.Cpu, _) => "tessarix",
            (PartKinds.Cooler, 0) => "brrr",
            (PartKinds.Cooler, _) => "zephyrine",
            (PartKinds.Ram, 0) => "memento",
            (PartKinds.Ram, 1) => "hippocamp",
            (PartKinds.Ram, _) => "engramm",
            (PartKinds.Gpu, 0) => "voltara",
            (PartKinds.Gpu, 1) => "pyrrhon",
            (PartKinds.Gpu, 2) => "boreon",
            (PartKinds.Gpu, _) => "obsidra",
            (PartKinds.Ssd, 0) => "attik",
            (PartKinds.Ssd, _) => "hoardr",
            (PartKinds.Psu, 0) => "ohmage",
            (PartKinds.Psu, _) => "steadfast",
            _ => throw new ArgumentException($"No model is known for a {part.Kind}"),
        };

        if (isFirstPc && part is { Kind: PartKinds.Case, Tier: 0, Brand: 0 })
        {
            return "case_old";
        }

        return part.Kind switch
        {
            PartKinds.Case => $"case_{brand}_{Math.Min(part.Tier, 2) + 1}",
            PartKinds.Board => $"board_{brand}_{Math.Min(part.Tier, 3) + 1}",
            _ => $"{part.Kind}_{brand}_{GetGeneration(part.Kind, part.Tier)}",
        };
    }

    /// <summary>Which look a part has: 1 is old and simple, 3 is high-end, GPUs have 4 as their flagship. The table is in blender/NAMES.md.</summary>
    public static int GetGeneration(string kind, int tier) => kind switch
    {
        PartKinds.Gpu => tier < 2 ? 1 : tier < 6 ? 2 : tier < 11 ? 3 : 4,
        PartKinds.Cpu => tier < 2 ? 1 : tier < 4 ? 2 : 3,
        PartKinds.Cooler or PartKinds.Psu => tier < 1 ? 1 : tier < 3 ? 2 : 3,
        _ => tier < 4 ? 1 : tier < 9 ? 2 : 3,
    };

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
