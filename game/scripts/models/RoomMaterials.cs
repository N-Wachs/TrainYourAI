using Godot;

namespace TrainYourAI.Game;

/// <summary>Loads the models of the garage and gives them their materials. The materials are found by the names used in Blender.</summary>
public static class RoomMaterials
{
    private const string ModelFolder = "res://models/room/";
    private const string TextureFolder = "res://textures/room/";

    private static readonly Dictionary<string, Material?> Materials = [];
    private static readonly Dictionary<string, PackedScene> Scenes = [];

    private static Shader? _wallShader;
    private static Shader? _surfaceShader;

    /// <summary>
    /// A surface: which texture, how large one repetition is in metres, and how old it looks.
    /// Wear = paint is gone at the edges, Rust and Dirt from 0 to 1.
    /// </summary>
    private sealed record Look(
        string Texture,
        float Size,
        string Tint = "ffffff",
        float Metal = 0,
        float Rough = 1,
        float Bump = 1,
        float Dirt = 0.2f,
        float Wear = 0,
        float Rust = 0,
        float Specular = 0.5f,
        string Worn = "a9a7a4",
        float WornMetal = 0.9f);

    private static readonly Dictionary<string, Look> Looks = new()
    {
        ["Concrete"] = new("concrete", 1.5f, "e8e4da", Dirt: 0.35f),
        ["WoodDesk"] = new("wood_desk", 1.0f, "ecebe4", Dirt: 0.06f, Rough: 1.05f),
        ["WoodRough"] = new("wood_rough", 1.0f, "e6ddd0", Dirt: 0.32f, Bump: 1.2f, Wear: 0.35f, Worn: "b99a6e", WornMetal: 0),
        ["WoodPly"] = new("wood_desk", 1.6f, "ffffff", Dirt: 0.22f, Rough: 1.5f, Bump: 0.4f),
        ["WoodHandle"] = new("wood_rough", 0.9f, "ffe9c0", Dirt: 0.18f, Rough: 1.1f),
        ["PaintBlack"] = new("metal_paint", 0.5f, "2b2c2f", Dirt: 0.10f, Wear: 0.25f),
        ["PaintGrey"] = new("metal_paint", 0.5f, "8d9192", Dirt: 0.18f, Wear: 0.40f, Rust: 0.01f),
        ["PaintGreen"] = new("metal_paint", 0.5f, "4d6b57", Dirt: 0.22f, Wear: 0.75f, Rust: 0.15f),
        ["PaintRed"] = new("metal_paint", 0.5f, "a3261f", Dirt: 0.20f, Wear: 0.75f, Rust: 0.12f),
        ["PaintBlue"] = new("metal_paint", 0.5f, "2c5284", Dirt: 0.20f, Wear: 0.70f, Rust: 0.08f),
        ["PaintOrange"] = new("metal_paint", 0.5f, "cf6824", Dirt: 0.22f, Wear: 0.75f, Rust: 0.10f),
        ["PaintYellow"] = new("metal_paint", 0.5f, "dba723", Dirt: 0.22f, Wear: 0.55f),
        ["PaintWhite"] = new("metal_paint", 0.5f, "e9e6dc", Dirt: 0.14f, Wear: 0.25f),
        ["PaintDoor"] = new("metal_paint", 0.7f, "c6c8c1", Dirt: 0.26f, Wear: 0.20f, Rust: 0.01f),
        ["PaintCream"] = new("metal_paint", 0.5f, "ddd2b0", Dirt: 0.22f, Wear: 0.30f),
        ["PaintBike"] = new("metal_paint", 0.5f, "23807a", Rough: 0.55f, Bump: 0.4f, Dirt: 0.15f, Wear: 0.45f),
        ["PaintBeam"] = new("metal_paint", 0.5f, "7d4a3e", Rough: 1.3f, Dirt: 0.30f, Wear: 0.75f, Rust: 0.35f),
        ["Steel"] = new("metal_bare", 0.5f, "ffffff", 0.8f, Dirt: 0.12f),
        ["SteelDark"] = new("metal_bare", 0.5f, "85878b", 0.7f, Dirt: 0.12f),
        ["Galvanised"] = new("metal_bare", 0.5f, "f2f6f8", 0.55f, 1.2f, Dirt: 0.16f, Rust: 0.03f),
        ["Copper"] = new("metal_bare", 0.5f, "f0925f", 0.8f, 1.05f, Dirt: 0.22f),
        ["Brass"] = new("metal_bare", 0.3f, "e0b866", 1, 0.9f, Dirt: 0.12f),
        ["Chrome"] = new("metal_bare", 0.3f, "ffffff", 0.9f, 0.45f, 0.4f, Dirt: 0.08f),
        ["RustySteel"] = new("rust", 0.6f, "ffffff", 0.2f, Dirt: 0.2f),
        ["PlasticBlack"] = new("plastic", 0.12f, "28292c", Dirt: 0.05f),
        ["PlasticGrey"] = new("plastic", 0.12f, "9ea1a4", Dirt: 0.12f),
        ["PlasticWhite"] = new("plastic", 0.12f, "efece2", Dirt: 0.10f, Bump: 0.5f),
        ["PlasticRed"] = new("plastic", 0.12f, "c02d22", Dirt: 0.10f, Rough: 0.85f),
        ["PlasticYellow"] = new("plastic", 0.12f, "e8b822", Dirt: 0.12f, Rough: 0.85f),
        ["PlasticBlue"] = new("plastic", 0.12f, "275fa3", Dirt: 0.10f, Rough: 0.85f),
        ["PlasticGreen"] = new("plastic", 0.12f, "3a8247", Dirt: 0.10f, Rough: 0.85f),
        ["PlasticSmooth"] = new("plastic", 0.12f, "1c1d20", Rough: 0.35f, Bump: 0.1f, Dirt: 0.04f),
        ["Pegboard"] = new("plastic", 0.5f, "ab8d68", Bump: 0.3f, Dirt: 0.20f, Rough: 1.2f),
        ["PvcGrey"] = new("plastic", 0.25f, "a6a8a7", Bump: 0.4f, Dirt: 0.28f),
        ["Rubber"] = new("rubber", 0.25f, "ffffff", Dirt: 0.14f, Specular: 0.35f),
        ["Cardboard"] = new("cardboard", 0.5f, "ece2d4", Dirt: 0.12f, Wear: 0.30f, Worn: "c7a680", WornMetal: 0, Specular: 0.25f),
        ["CardboardDark"] = new("cardboard", 0.5f, "cdb798", Dirt: 0.20f, Wear: 0.35f, Worn: "b5946c", WornMetal: 0, Specular: 0.25f),
        ["Tape"] = new("plastic", 0.4f, "b98b4c", Rough: 0.55f, Bump: 0.4f, Dirt: 0.10f),
        ["FabricDark"] = new("fabric", 0.10f, "3c3f46", Dirt: 0.10f, Specular: 0.2f),
        ["Paper"] = new("plastic", 0.5f, "f6f2e8", Rough: 1.6f, Bump: 0.15f, Dirt: 0.08f, Specular: 0.3f),
        ["Foam"] = new("plastic", 0.05f, "46484d", Rough: 1.8f, Bump: 1.4f, Dirt: 0.22f, Specular: 0.2f),
        ["Bristle"] = new("plastic", 0.05f, "c9a45c", Rough: 1.7f, Dirt: 0.35f, Specular: 0.2f),
        ["Ceramic"] = new("plastic", 0.4f, "ece6d6", Rough: 0.35f, Bump: 0.1f, Dirt: 0.05f),
    };

    /// <summary>The model from game/models/room with finished materials, for example Load("cooling_3").</summary>
    public static Node3D Load(string name)
    {
        if (!Scenes.TryGetValue(name, out PackedScene? scene))
        {
            scene = GD.Load<PackedScene>($"{ModelFolder}{name}.glb");
            Scenes[name] = scene;
        }

        var model = scene.Instantiate<Node3D>();
        Apply(model);
        return model;
    }

    /// <summary>Replaces the materials of all meshes below this node. Unknown names keep the material from Blender.</summary>
    public static void Apply(Node root)
    {
        if (root is MeshInstance3D { Mesh: { } mesh } instance)
        {
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
            {
                string? name = mesh.SurfaceGetMaterial(surface)?.ResourceName;
                if (!string.IsNullOrEmpty(name) && Get(name) is { } material)
                {
                    instance.SetSurfaceOverrideMaterial(surface, material);
                }
            }
        }

        foreach (Node child in root.GetChildren())
        {
            Apply(child);
        }
    }

    /// <summary>One shared material per name, null if the name is unknown.</summary>
    public static Material? Get(string name)
    {
        if (!Materials.TryGetValue(name, out Material? material))
        {
            material = Create(name);
            if (material != null)
            {
                material.ResourceName = name;
            }

            Materials[name] = material;
        }

        return material;
    }

    private static Material? Create(string name)
    {
        if (Looks.TryGetValue(name, out Look? look))
        {
            return CreateSurface(look);
        }

        return name switch
        {
            "Wall_Back" => CreateWall("mask_back", new Vector2(GarageRoom.Width, GarageRoom.Height)),
            "Wall_Door" => CreateWall("mask_door", new Vector2(GarageRoom.Width, GarageRoom.Height)),
            "Wall_Left" => CreateWall("mask_left", new Vector2(GarageRoom.Depth, GarageRoom.Height)),
            "Wall_Right" => CreateWall("mask_right", new Vector2(GarageRoom.Depth, GarageRoom.Height)),
            "Floor" => CreateFloor(),
            "Ceiling" => CreateCeiling(),
            "Labels" => CreatePrint("labels", 0.62f),
            "LabelsBox" => CreatePrint("labels", 0.88f),
            "Keycaps" => CreateKeycaps(),
            "Glass" => CreateGlass(),
            "Screen" => CreatePlain("060708", 0.22f),
            "LedField" => CreatePlain("08090a", 0.75f, 0.3f),
            "Void" => CreatePlain("030303", 1, 0),
            "Oil" => CreatePlain("150d07", 0.06f),
            "FluidRed" => CreatePlain("c01a10", 0.15f),
            "GlowLamp" => CreateGlow("ffe2b8", 3.2f),
            "GlowDesk" => CreateGlow("ffc987", 3.0f),
            "GlowEmergency" => CreateGlow("ff8646", 0.25f),
            "GlowWindow" => CreateGlow("2c4468", 0.8f),
            "GlowGreen" => CreateGlow("35e070", 1.4f),
            "GlowRed" => CreateGlow("ff3322", 1.4f),
            "GlowCyan" => CreateGlow("3fd8e6", 1.4f),
            _ => null,
        };
    }

    private static Texture2D LoadTexture(string name) => GD.Load<Texture2D>($"{TextureFolder}{name}.png");

    private static ShaderMaterial CreateSurface(Look look)
    {
        _surfaceShader ??= GD.Load<Shader>(TextureFolder + "room_surface.gdshader");
        var material = new ShaderMaterial { Shader = _surfaceShader };
        SetTextures(material, "base", look.Texture);
        material.SetShaderParameter("grime", LoadTexture("grime"));
        material.SetShaderParameter("tint", new Color(look.Tint));
        material.SetShaderParameter("base_size", look.Size);
        material.SetShaderParameter("metal", look.Metal);
        material.SetShaderParameter("rough_scale", look.Rough);
        material.SetShaderParameter("normal_strength", look.Bump);
        material.SetShaderParameter("specular", look.Specular);
        material.SetShaderParameter("dirt", look.Dirt);
        material.SetShaderParameter("wear", look.Wear);
        material.SetShaderParameter("rust", look.Rust);
        material.SetShaderParameter("worn_color", new Color(look.Worn));
        material.SetShaderParameter("worn_metal", look.WornMetal);
        return material;
    }

    private static ShaderMaterial CreateWall(string mask, Vector2 size)
    {
        ShaderMaterial material = CreateLargeSurface("plaster", mask, size);
        material.SetShaderParameter("base_size", 2.4f);
        material.SetShaderParameter("tint", new Color("ece7da"));
        return material;
    }

    private static ShaderMaterial CreateFloor()
    {
        ShaderMaterial material = CreateLargeSurface("concrete", "mask_floor", new Vector2(GarageRoom.Width, GarageRoom.Depth));
        material.SetShaderParameter("base_size", 3.0f);
        material.SetShaderParameter("tint", new Color("ece8e0"));
        material.SetShaderParameter("is_floor", true);
        return material;
    }

    private static ShaderMaterial CreateCeiling()
    {
        // Same concrete as the floor but brighter, without the paint on the lower part of the walls.
        ShaderMaterial material = CreateLargeSurface("concrete", "mask_ceiling", new Vector2(GarageRoom.Width, GarageRoom.Depth));
        material.SetShaderParameter("base_size", 2.7f);
        material.SetShaderParameter("tint", new Color(1.45f, 1.42f, 1.34f));
        material.SetShaderParameter("band_height", -1.0f);
        return material;
    }

    private static ShaderMaterial CreateLargeSurface(string texture, string mask, Vector2 size)
    {
        _wallShader ??= GD.Load<Shader>(TextureFolder + "room_wall.gdshader");
        var material = new ShaderMaterial { Shader = _wallShader };
        SetTextures(material, "base", texture);
        material.SetShaderParameter("under_color", LoadTexture("brick_a"));
        material.SetShaderParameter("under_normal", LoadTexture("brick_n"));
        material.SetShaderParameter("mask", LoadTexture(mask));
        material.SetShaderParameter("grime", LoadTexture("grime"));
        material.SetShaderParameter("surface_size", size);
        return material;
    }

    private static void SetTextures(ShaderMaterial material, string prefix, string texture)
    {
        material.SetShaderParameter(prefix + "_color", LoadTexture(texture + "_a"));
        material.SetShaderParameter(prefix + "_normal", LoadTexture(texture + "_n"));
        material.SetShaderParameter(prefix + "_rough", LoadTexture(texture + "_r"));
    }

    private static StandardMaterial3D CreatePrint(string texture, float roughness) => new()
    {
        AlbedoTexture = LoadTexture(texture),
        AlbedoColor = new Color("f0ece4"),
        Roughness = roughness,
        MetallicSpecular = 0.35f,
        TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
    };

    private static StandardMaterial3D CreateKeycaps() => new()
    {
        // The letters are added to the dark plastic.
        AlbedoColor = new Color("202124"),
        DetailEnabled = false,
        Roughness = 0.52f,
        EmissionEnabled = true,
        Emission = Colors.Black,
        EmissionTexture = LoadTexture("keyboard"),
        EmissionOperator = BaseMaterial3D.EmissionOperatorEnum.Add,
        EmissionEnergyMultiplier = 0.22f,
        TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
    };

    private static StandardMaterial3D CreateGlass() => new()
    {
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        AlbedoColor = new Color(0.62f, 0.74f, 0.70f, 0.22f),
        Roughness = 0.06f,
        MetallicSpecular = 0.6f,
    };

    private static StandardMaterial3D CreatePlain(string color, float roughness, float specular = 0.5f) => new()
    {
        AlbedoColor = new Color(color),
        Roughness = roughness,
        MetallicSpecular = specular,
    };

    private static StandardMaterial3D CreateGlow(string color, float energy) => new()
    {
        AlbedoColor = new Color(color).Darkened(0.4f),
        Roughness = 0.35f,
        EmissionEnabled = true,
        Emission = new Color(color),
        EmissionEnergyMultiplier = energy,
    };
}
