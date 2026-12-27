using Godot;

namespace TrainYourAI.Game;

/// <summary>
/// Loads the rack, its modules and cables and gives them their materials by name. Everything that PC parts use as well
/// comes from PartMaterials, only the colours of the server brands, glass and the lights are made here.
/// </summary>
public static class ServerMaterials
{
    public const int BayCount = 5;

    private const string ModelFolder = "res://models/server/";
    private const string TextureFolder = "res://textures/server/";
    private const string LightMark = "server_lights";
    private const string BusyName = "GlowBusy";

    private static readonly Dictionary<string, PackedScene> Scenes = [];
    private static readonly Dictionary<string, Material> Materials = [];

    /// <summary>Loads a model such as "rack" or "srv_gpu_stratorack_1" with its finished materials.</summary>
    public static Node3D Load(string name)
    {
        if (!Scenes.TryGetValue(name, out PackedScene? scene))
        {
            scene = GD.Load<PackedScene>($"{ModelFolder}{name}.glb");
            Scenes[name] = scene;
        }

        Node3D model = scene.Instantiate<Node3D>();
        model.Name = name;
        Apply(model);
        return model;
    }

    /// <summary>File name of a module. The second look begins with the fifth tier.</summary>
    public static string GetModuleName(string kind, int brand, int tier) =>
        $"srv_{kind}_{(brand == 0 ? "stratorack" : "colossum")}_{(tier < 4 ? 1 : 2)}";

    /// <summary>Replaces the materials of all meshes below the node by name.</summary>
    public static void Apply(Node root)
    {
        if (root is MeshInstance3D { Mesh: { } mesh } instance)
        {
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
            {
                instance.SetSurfaceOverrideMaterial(surface, Get(GetName(mesh, surface)));
            }
        }

        foreach (Node child in root.GetChildren())
        {
            Apply(child);
        }
    }

    /// <summary>
    /// Brightness of all lights of this model: 0 is off, 1 normal. The first call gives the model its own copies of the
    /// glowing materials, so other modules keep their light. busy: 0 to 1, how much the lights for activity flicker.
    /// </summary>
    /// <param name="time">Seconds that run on, only needed if the module is busy.</param>
    public static void SetLights(Node3D model, float brightness, float busy = 0, double time = 0)
    {
        foreach (BaseMaterial3D light in GetLights(model))
        {
            string name = light.ResourceName;
            float energy = brightness;
            if (busy > 0 && name.StartsWith(BusyName, StringComparison.Ordinal) && IsBlinkedOut(name[^1] - '0', busy, time))
            {
                energy *= 0.06f;
            }

            // The colour goes down as well, otherwise a lamp that is off would still look coloured.
            Material source = Get(name);
            light.EmissionEnergyMultiplier = ((BaseMaterial3D)source).EmissionEnergyMultiplier * energy;
            light.AlbedoColor = ((BaseMaterial3D)source).AlbedoColor * Mathf.Lerp(0.18f, 1, Mathf.Min(1, energy));
        }
    }

    /// <summary>The shared material with this name.</summary>
    public static Material Get(string name)
    {
        if (!Materials.TryGetValue(name, out Material? material))
        {
            material = Create(name);
            if (material == null)
            {
                return PartMaterials.Get(name);
            }

            material.ResourceName = name;
            Materials[name] = material;
        }

        return material;
    }

    /// <summary>Null for everything that PartMaterials knows.</summary>
    private static Material? Create(string name) => name switch
    {
        "StratoPaint" => Tinted("PaintBlack", "5f8f86", 0.1f),
        "StratoPanel" => Tinted("PaintBlack", "46524f", 0.2f),
        "ColossumPaint" => Tinted("PaintBlack", "9e3b2d", 0.1f),
        "ColossumPanel" => Tinted("PaintBlack", "42292b", 0.2f),
        "VentSteel" => Tinted("HolesBlackFine", "b2b4b5", 0.5f),
        "VentDark" => Tinted("HolesBlackFine", "44464b", 0.3f),
        "RackPaint" => Tinted("PaintBlack", "3c4046", 0.15f),
        "RackInside" => Tinted("PaintBlack", "4a4e54", 0.2f),
        "SleeveAccentStrato" => Tinted("SleeveAccent", "6fa89d", 0),
        "SleeveAccentColossum" => Tinted("SleeveAccent", "a8402f", 0),
        "CableGreen" => Tinted("WireBlue", "4f9a72", 0),
        "PlasticFrost" => Tinted("PlasticWhite", "b9c2c8", 0),
        "ServerDecals" => Stickers(),
        "ClearCover" => Clear(new Color(0.75f, 0.8f, 0.82f, 0.04f), 0.08f, 0.25f),
        "DoorGlass" => Clear(new Color(0.02f, 0.024f, 0.028f, 0.16f), 0.03f, 0.4f),
        "Display" => Tinted("PlasticGloss", "05080c", 0),
        "GlowStrato" => Tinted("GlowTeal", "6fe8cf", 0),
        "GlowColossum" => Tinted("GlowOrange", "ff5232", 0),
        "GlowBusy1" or "GlowBusy2" => Tinted("GlowGreen", "58e060", 0),
        "GlowBusy3" => Tinted("GlowOrange", "ffae3a", 0),
        "GlowRing" => Tinted("GlowWhite", "bfe4ff", 0),
        _ => null,
    };

    /// <summary>A material of the PC parts in another colour.</summary>
    private static StandardMaterial3D Tinted(string source, string colour, float metallic)
    {
        var material = (StandardMaterial3D)PartMaterials.Get(source).Duplicate();
        material.AlbedoColor = new Color(colour);
        material.Metallic = metallic;
        if (material.EmissionEnabled)
        {
            material.Emission = new Color(colour);
        }

        return material;
    }

    private static StandardMaterial3D Stickers()
    {
        var material = (StandardMaterial3D)PartMaterials.Get("DecalSheet").Duplicate();
        material.AlbedoTexture = GD.Load<Texture2D>($"{TextureFolder}server_decals.png");
        return material;
    }

    private static StandardMaterial3D Clear(Color colour, float roughness, float specular)
    {
        var material = (StandardMaterial3D)PartMaterials.Get("Glass").Duplicate();
        material.AlbedoColor = colour;
        material.Roughness = roughness;
        material.MetallicSpecular = specular;
        material.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        return material;
    }

    private static string GetName(Mesh mesh, int surface) => mesh.SurfaceGetMaterial(surface)?.ResourceName ?? "";

    /// <summary>The own glowing materials of a model, made at the first call.</summary>
    private static IEnumerable<BaseMaterial3D> GetLights(Node3D model)
    {
        if (!model.HasMeta(LightMark))
        {
            var copies = new Godot.Collections.Dictionary<string, BaseMaterial3D>();
            GiveOwnLights(model, copies);
            model.SetMeta(LightMark, copies);
        }

        return model.GetMeta(LightMark).AsGodotDictionary<string, BaseMaterial3D>().Values;
    }

    private static void GiveOwnLights(Node node, Godot.Collections.Dictionary<string, BaseMaterial3D> copies)
    {
        if (node is MeshInstance3D { Mesh: { } mesh } instance)
        {
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
            {
                string name = GetName(mesh, surface);
                if (!name.StartsWith("Glow", StringComparison.Ordinal))
                {
                    continue;
                }

                if (!copies.TryGetValue(name, out BaseMaterial3D? copy))
                {
                    copy = (BaseMaterial3D)Get(name).Duplicate();
                    copies[name] = copy;
                }

                instance.SetSurfaceOverrideMaterial(surface, copy);
            }
        }

        foreach (Node child in node.GetChildren())
        {
            GiveOwnLights(child, copies);
        }
    }

    /// <summary>Irregular flicker without a memory: every group of lights has its own steps.</summary>
    private static bool IsBlinkedOut(int group, float busy, double time)
    {
        long step = (long)(time * (7 + 3 * group));
        uint mixed = (uint)(step * 2654435761 + group * 40503) ^ 0x5bd1e995;
        mixed ^= mixed >> 13;
        mixed *= 1274126177;
        return (mixed >> 8) % 100 < busy * 65;
    }
}
