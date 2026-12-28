using Godot;

namespace TrainYourAI.Game;

/// <summary>
/// Loads the PC parts and gives them their materials. The glb files only contain material names, all textures are shared.
/// The vertex colours of the parts contain baked soft shadows and are multiplied with the colour.
/// </summary>
public static class PartMaterials
{
    private const string ModelFolder = "res://models/parts/";
    private const string TextureFolder = "res://textures/parts/";

    private const string CableMark = "pc_cable";

    /// <summary>Tiles per metre, the UVs of the parts are in metres.</summary>
    private const float PlasticTiles = 22;
    private const float PaintTiles = 16;
    private const float BrushedTiles = 14;
    private const float SteelTiles = 13;
    private const float OldPlasticTiles = 3.2f;
    private const float HoleTiles = 32;
    private const float SleeveTiles = 80;

    private static readonly Dictionary<string, PackedScene> Scenes = new();
    private static readonly Dictionary<string, Material> Materials = new();

    /// <summary>Loads a part such as "gpu_voltara_2" with its finished materials.</summary>
    public static Node3D Load(string name)
    {
        if (!Scenes.TryGetValue(name, out PackedScene? scene))
        {
            scene = GD.Load<PackedScene>($"{ModelFolder}{name}.glb");
            Scenes[name] = scene;
        }

        Node3D part = scene.Instantiate<Node3D>();
        part.Name = name;
        Apply(part);
        return part;
    }

    /// <summary>Replaces the materials of all meshes below the node by name.</summary>
    public static void Apply(Node root)
    {
        if (root is MeshInstance3D { Mesh: { } mesh } instance)
        {
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
            {
                string name = mesh.SurfaceGetMaterial(surface)?.ResourceName ?? "";
                instance.SetSurfaceOverrideMaterial(surface, Get(name));
            }
        }

        foreach (Node child in root.GetChildren())
        {
            Apply(child);
        }
    }

    /// <summary>
    /// Adapts a case to its parts: opens the slot covers of the plugged in graphics cards and hides the rear fan where the
    /// radiator of the water cooling hangs. slotsInUse: numbers of the used slots (1 to 4).
    /// </summary>
    public static void FitCase(Node3D pcCase, IEnumerable<int> slotsInUse, string? coolerName)
    {
        HashSet<int> used = slotsInUse.ToHashSet();
        for (int slot = 1; slot <= 4; slot++)
        {
            if (pcCase.FindChild($"SlotCover_{slot}", true, false) is Node3D cover)
            {
                cover.Visible = !used.Contains(slot);
            }
        }

        if (pcCase.FindChild("RearFan", true, false) is Node3D fan)
        {
            fan.Visible = coolerName?.StartsWith("cooler_zephyrine", StringComparison.Ordinal) != true;
        }
    }

    /// <summary>
    /// Lays all cables of a finished PC and replaces the old ones. gpuNames: file name of the card in every slot, null for an empty slot.
    /// </summary>
    public static void ConnectCables(Node3D pcCase, string caseName, string boardName, string psuName, IReadOnlyList<string?> gpuNames)
    {
        RemoveCables(pcCase);
        bool old = caseName == "case_old";
        string ending = old ? "_old" : "";
        Node3D boardSlot = (Node3D)pcCase.FindChild("Slot_Board", true, false);

        Node3D board = LoadCable("cable_board" + ending, psuName, old);
        bool small = boardName.EndsWith('1') || boardName.EndsWith('2');
        ((Node3D)board.FindChild("Header_Small", true, false)).Visible = small;
        ((Node3D)board.FindChild("Header_Large", true, false)).Visible = !small;
        boardSlot.AddChild(board);

        if (gpuNames.Any(name => name != null))
        {
            Node3D cards = LoadCable("cable_gpu" + ending, psuName, old);
            foreach (Node child in cards.GetChildren())
            {
                // Name: Cable_<slot>_<length of the card>. The two longest generations share one cable.
                string[] pieces = child.Name.ToString().Split('_');
                int slot = pieces[1].ToInt();
                bool wanted = slot <= gpuNames.Count && gpuNames[slot - 1] is { } gpu && Math.Min(gpu[^1] - '0', 3) == pieces[2].ToInt();
                if (!wanted)
                {
                    cards.RemoveChild(child);
                    child.Free();
                }
            }

            boardSlot.AddChild(cards);
        }

        if (!old)
        {
            pcCase.FindChild("Slot_Psu", true, false).AddChild(LoadCable("cable_psu", psuName, false));
        }
    }

    public static void RemoveCables(Node3D pcCase)
    {
        foreach (string slot in new[] { "Slot_Board", "Slot_Psu" })
        {
            Node parent = pcCase.FindChild(slot, true, false);
            foreach (Node child in parent.GetChildren().Where(child => child.HasMeta(CableMark)))
            {
                parent.RemoveChild(child);
                child.QueueFree();
            }
        }
    }

    /// <summary>Coloured wires in the old PC, black ones from Ohmage, woven sleeves from Steadfast and from every high-end power supply.</summary>
    private static Node3D LoadCable(string name, string psuName, bool old)
    {
        Node3D cable = Load(name);
        cable.SetMeta(CableMark, true);
        bool sleeved = psuName.StartsWith("psu_steadfast") && !psuName.EndsWith('1') || psuName.EndsWith('3');
        if (!old || sleeved)
        {
            foreach (MeshInstance3D instance in cable.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>())
            {
                for (int surface = 0; surface < instance.Mesh.GetSurfaceCount(); surface++)
                {
                    string material = instance.GetSurfaceOverrideMaterial(surface).ResourceName;
                    if (material.StartsWith("Wire"))
                    {
                        string replacement = !sleeved ? "WireBlack" : material switch
                        {
                            "WireYellow" => "SleeveAccent",
                            "WireRed" or "WireOrange" => "SleeveWhite",
                            _ => "SleeveBlack",
                        };
                        instance.SetSurfaceOverrideMaterial(surface, Get(replacement));
                    }
                }
            }
        }

        return cable;
    }

    /// <summary>The shared material with this name.</summary>
    public static Material Get(string name)
    {
        if (!Materials.TryGetValue(name, out Material? material))
        {
            material = Create(name);
            material.ResourceName = name;
            Materials[name] = material;
        }

        return material;
    }

    private static Material Create(string name)
    {
        switch (name)
        {
            // Metals. Not completely metallic, otherwise they turn black in a dark garage.
            case "Steel":
                return Textured("d2d3d4", 0.72f, 0.85f, "steel_albedo", null, "steel_orm", SteelTiles);
            case "SteelDark":
                return Textured("5a5d62", 0.7f, 0.9f, "steel_albedo", null, "steel_orm", SteelTiles);
            case "Chrome":
                return Plain("d4d6da", 0.9f, 0.2f);
            case "Aluminium":
                return Textured("b9bbbf", 0.75f, 0.75f, null, "brushed_normal", "brushed_orm", BrushedTiles, 0.25f);
            case "AluminiumGrey":
                return Textured("5f646b", 0.7f, 0.85f, null, "brushed_normal", "brushed_orm", BrushedTiles, 0.45f);
            case "AluminiumBlack":
                return Textured("25272b", 0.6f, 0.9f, null, "brushed_normal", "brushed_orm", BrushedTiles, 0.35f);
            case "ShellSilver":
                return Textured("b4b8bb", 0.35f, 0.85f, null, "paint_normal", "paint_orm", PaintTiles, 0.2f);
            case "Nickel":
                return Textured("c6c0b6", 0.85f, 0.5f, null, null, "brushed_orm", BrushedTiles);
            case "Copper":
                return Textured("c47a50", 0.85f, 0.6f, null, null, "brushed_orm", BrushedTiles);
            case "Gold":
                return Plain("e0ab48", 0.8f, 0.3f);
            case "Screw":
                return Plain("a9abad", 0.8f, 0.35f);
            case "ScrewBlack":
                return Plain("26272a", 0.6f, 0.4f);
            case "NickelBlack":
                return Textured("34353b", 0.8f, 0.6f, null, null, "brushed_orm", BrushedTiles);
            case "GoldSatin":
                return Textured("d6a858", 0.8f, 0.6f, null, "brushed_normal", "brushed_orm", BrushedTiles, 0.15f);
            case "GoldTrim":
                return Plain("e6bd74", 0.7f, 0.3f);
            case "AluminiumSilver":
                return Textured("cfd1d4", 0.6f, 0.7f, null, "brushed_normal", "brushed_orm", BrushedTiles, 0.2f);
            case "AluminiumBlue":
                return Textured("2c5fae", 0.65f, 0.75f, null, "brushed_normal", "brushed_orm", BrushedTiles, 0.3f);
            case "CopperBrushed":
                return Textured("b8703f", 0.7f, 0.75f, null, "brushed_normal", "brushed_orm", BrushedTiles, 0.3f);
            case "CopperFoil":
                return Textured("9c4a72", 0.45f, 0.8f, null, "brushed_normal", "brushed_orm", BrushedTiles, 0.2f);

            // Paint and plastic
            case "PaintBlack":
                return Textured("2d2f34", 0.15f, 1, null, "paint_normal", "paint_orm", PaintTiles, 0.45f);
            case "PaintWhite":
                return Textured("cdcfcf", 0.02f, 0.9f, null, "paint_normal", "paint_orm", PaintTiles, 0.3f);
            case "PaintOld":
                return Textured("efece2", 0.05f, 1, "old_plastic_albedo", "old_plastic_normal", "old_plastic_orm", OldPlasticTiles, 0.2f);
            case "PlasticOld":
                return Textured("ffffff", 0, 1, "old_plastic_albedo", "old_plastic_normal", "old_plastic_orm", OldPlasticTiles, 0.5f);
            case "PlasticOldDark":
                return Textured("a39a86", 0, 1, "old_plastic_albedo", "old_plastic_normal", "old_plastic_orm", OldPlasticTiles, 0.5f);
            case "PlasticBlack":
                return Textured("1e1f22", 0, 0.95f, null, "plastic_normal", "plastic_orm", PlasticTiles, 0.22f);
            case "PlasticGrey":
                return Textured("5d6066", 0, 1, null, "plastic_normal", "plastic_orm", PlasticTiles, 0.4f);
            case "PlasticWhite":
                return Textured("cccecd", 0, 0.85f, null, "plastic_normal", "plastic_orm", PlasticTiles, 0.25f);
            case "PlasticFan":
                return Textured("2b2d31", 0, 0.8f, null, "plastic_normal", "plastic_orm", PlasticTiles, 0.12f);
            case "PlasticFanGrey":
                return Textured("8d8f8e", 0, 0.8f, null, "plastic_normal", "plastic_orm", PlasticTiles, 0.12f);
            case "PlasticGloss":
                return Plain("0a0b0c", 0, 0.12f);
            case "PlasticBlue":
                return Textured("274f86", 0, 0.9f, null, "plastic_normal", "plastic_orm", PlasticTiles, 0.3f);
            case "PaintGrey":
                return Textured("6e7278", 0.1f, 1, null, "paint_normal", "paint_orm", PaintTiles, 0.5f);
            case "PaintSteelBlue":
                return Textured("3d536f", 0.12f, 0.95f, null, "paint_normal", "paint_orm", PaintTiles, 0.45f);
            case "ShellWhite":
                return Textured("dcdfdf", 0.02f, 0.7f, null, "paint_normal", "paint_orm", PaintTiles, 0.12f);
            case "ShellGraphite":
                return Textured("3a3d43", 0.45f, 0.8f, null, "paint_normal", "paint_orm", PaintTiles, 0.25f);
            case "ShellObsidian":
                return Plain("1d1827", 0.3f, 0.16f);
            case "ShellObsidianMatt":
                return Textured("241f2e", 0.3f, 0.75f, null, "paint_normal", "paint_orm", PaintTiles, 0.2f);
            case "ShellObsidianLight":
                return Plain("4d3f69", 0.45f, 0.2f);
            case "Rubber":
                return Textured("1a1a1b", 0, 1.6f, null, "plastic_normal", "plastic_orm", PlasticTiles, 0.5f);
            case "AccentBlue":
                return Textured("2468c8", 0.3f, 0.7f, null, "plastic_normal", "plastic_orm", PlasticTiles, 0.1f);
            case "AccentOrange":
                return Textured("dc5218", 0.2f, 0.7f, null, "plastic_normal", "plastic_orm", PlasticTiles, 0.1f);
            case "AccentTeal":
                return Textured("2fa79c", 0.2f, 0.7f, null, "plastic_normal", "plastic_orm", PlasticTiles, 0.1f);
            case "AccentViolet":
                return Textured("7a4fc4", 0.3f, 0.6f, null, "plastic_normal", "plastic_orm", PlasticTiles, 0.1f);
            case "AccentPink":
                return Textured("b9447f", 0.3f, 0.6f, null, "plastic_normal", "plastic_orm", PlasticTiles, 0.1f);
            case "AccentAmber":
                return Textured("d8912e", 0.3f, 0.7f, null, "plastic_normal", "plastic_orm", PlasticTiles, 0.1f);
            case "AccentGreen":
                return Textured("3f9a5c", 0.2f, 0.7f, null, "plastic_normal", "plastic_orm", PlasticTiles, 0.1f);

            // Electronics
            case "PcbGreen":
                return Textured("ffffff", 1, 1.25f, "pcb_green_albedo", "pcb_normal", "pcb_orm", 1, 0.7f);
            case "PcbBlack":
                return Textured("ffffff", 1, 1.25f, "pcb_black_albedo", "pcb_normal", "pcb_orm", 1, 0.5f);
            case "PcbBlue":
                return Textured("ffffff", 1, 1.25f, "pcb_blue_albedo", "pcb_normal", "pcb_orm", 1, 0.7f);
            case "PcbRed":
                return Textured("ffffff", 1, 1.25f, "pcb_red_albedo", "pcb_normal", "pcb_orm", 1, 0.7f);
            case "Chip":
                return Textured("1d1e20", 0, 1.05f, null, "paint_normal", "paint_orm", 30, 0.25f);
            case "Ceramic":
                return Plain("a88d68", 0, 0.5f);
            case "Ferrite":
                return Textured("43464b", 0.25f, 1.1f, null, "paint_normal", "paint_orm", 40, 0.5f);
            case "CapMark":
                return Plain("1a1b1e", 0, 0.5f);
            case "CapGold":
                return Plain("c79a4a", 0.6f, 0.4f);
            case "ThermalPad":
                return Plain("6f7f94", 0, 0.8f);
            case "SlotDark":
                return Plain("060607", 0, 0.9f);
            case "Substrate":
                return Plain("1f5a38", 0, 0.45f);
            case "SubstrateBlue":
                return Plain("1f4a78", 0, 0.42f);
            case "SubstrateBlack":
                return Plain("1a1c20", 0, 0.4f);
            case "SubstrateViolet":
                return Plain("3f2c63", 0, 0.42f);
            case "CeramicViolet":
                return Textured("6d5a80", 0, 1.2f, null, "paint_normal", "paint_orm", 40, 0.35f);
            case "InkBlack":
                return Plain("1b1c20", 0.1f, 0.5f);
            case "PaperLight":
                return Plain("dcdcd6", 0, 0.55f);

            // Bare silicon, shines like a dark mirror
            case "DieBlue":
                return Plain("2f5f9e", 0.75f, 0.14f);
            case "DieBlueLight":
                return Plain("4a86c4", 0.75f, 0.14f);
            case "DieTeal":
                return Plain("3a8c94", 0.75f, 0.14f);
            case "DieViolet":
                return Plain("7348ad", 0.75f, 0.14f);
            case "DieVioletLight":
                return Plain("a06fd0", 0.75f, 0.16f);
            case "DieVioletDark":
                return Plain("40307e", 0.75f, 0.14f);

            // Perforated sheets, radiators
            case "HolesBlack":
                return Holes("holes_hex", "26282c", 0.2f);
            case "HolesBlackFine":
                return Holes("holes_round", "33353a", 0.2f);
            case "HolesWhite":
                return Holes("holes_round", "cfd1d1", 0.02f);
            case "HolesSteel":
                return Holes("holes_hex", "b9babb", 0.6f);
            case "RadiatorCore":
                return Textured("3a3c40", 0.5f, 0.5f, "radiator_albedo", "radiator_normal", null, HoleTiles, 1);

            // Wires. The game may swap them with LoadCable.
            case "WireBlack":
                return Plain("1b1b1d", 0, 0.5f);
            case "WireRed":
                return Plain("a02019", 0, 0.45f);
            case "WireYellow":
                return Plain("cf9f1c", 0, 0.45f);
            case "WireOrange":
                return Plain("cc5e18", 0, 0.45f);
            case "WireBlue":
                return Plain("234f9a", 0, 0.45f);
            case "WireGrey":
                return Plain("77797c", 0, 0.45f);
            case "SleeveBlack":
                return Textured("3a3b3f", 0, 1, "sleeve_albedo", "sleeve_normal", null, SleeveTiles, 0.8f);
            case "SleeveWhite":
                return Textured("dcdedf", 0, 1, "sleeve_albedo", "sleeve_normal", null, SleeveTiles, 0.8f);
            case "SleeveAccent":
                return Textured("3f86b8", 0, 1, "sleeve_albedo", "sleeve_normal", null, SleeveTiles, 0.8f);

            case "Glass":
                return Glass();
            case "GlassClear":
                return Glass("dfeeee", 0.16f);
            case "TubeClear":
                return Glass("4684c4", 0.55f);
            case "Frosted":
                return Plain("aab0b6", 0, 0.45f);
            case "DecalSheet":
                return Decals();
            case "DecalSheet2":
                return Decals("decals2");
            case "GlowSheet":
                return LitDecals();

            // Light
            case "GlowBlue":
                return Glow("3d8bff", 1.6f);
            case "GlowOrange":
                return Glow("ff6a1f", 1.6f);
            case "GlowTeal":
                return Glow("3fe0d0", 1.4f);
            case "GlowWhite":
                return Glow("dfeaff", 1.2f);
            case "GlowViolet":
                return Glow("9a6bff", 1.5f);
            case "GlowGreen":
                return Glow("58e060", 1.5f);
            case "GlowEmber":
                return Glow("ff4a0c", 0.8f);
            case "GlowAmber":
                return Glow("ff8a26", 0.9f);
            case "GlowPink":
                return Glow("e8469a", 1.0f);
            case "GlowVioletSoft":
                return Glow("7c48e6", 0.6f);
            case "GlowGreenSoft":
                return Glow("35c45a", 0.65f);
            case "GlowIce":
                return Glow("6fb4ff", 1.1f);
        }

        if (name.StartsWith("Glow"))
        {
            return Glow("dfeaff", 1.2f);
        }

        GD.PushWarning($"Part material '{name}' is unknown.");
        return Plain("808080", 0, 0.5f);
    }

    private static StandardMaterial3D Plain(string colour, float metallic, float roughness) => new()
    {
        AlbedoColor = new Color(colour),
        Metallic = metallic,
        Roughness = roughness,
        MetallicSpecular = 0.5f,
        VertexColorUseAsAlbedo = true,
        TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
    };

    /// <summary>
    /// The green channel of the "orm" picture is the roughness (multiplied with the given one, the pictures have a middle of 0.5),
    /// the blue one the metal of circuit boards.
    /// </summary>
    private static StandardMaterial3D Textured(
        string colour, float metallic, float roughness, string? albedo, string? normal, string? orm, float tiles, float normalScale = 1)
    {
        StandardMaterial3D material = Plain(colour, metallic, roughness);
        material.Uv1Scale = Vector3.One * tiles;
        if (albedo != null)
        {
            material.AlbedoTexture = Picture(albedo);
        }

        if (orm != null)
        {
            Texture2D picture = Picture(orm);
            material.RoughnessTexture = picture;
            material.RoughnessTextureChannel = BaseMaterial3D.TextureChannel.Green;
            if (orm == "pcb_orm")
            {
                material.MetallicTexture = picture;
                material.MetallicTextureChannel = BaseMaterial3D.TextureChannel.Blue;
            }
        }
        else
        {
            material.Roughness = Mathf.Min(1, roughness * 0.6f);
        }

        if (normal != null)
        {
            material.NormalEnabled = true;
            material.NormalTexture = Picture(normal);
            material.NormalScale = normalScale;
        }

        return material;
    }

    private static StandardMaterial3D Holes(string picture, string colour, float metallic)
    {
        StandardMaterial3D material = Textured(colour, metallic, 0.85f, $"{picture}_albedo", $"{picture}_normal", null, HoleTiles, 0.8f);
        material.Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor;
        material.AlphaScissorThreshold = 0.5f;
        material.AlphaAntialiasingMode = BaseMaterial3D.AlphaAntiAliasing.AlphaToCoverage;
        material.AlphaAntialiasingEdge = 0.3f;
        material.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        return material;
    }

    private static StandardMaterial3D Decals(string sheet = "decals")
    {
        StandardMaterial3D material = Plain("ffffff", 0, 0.42f);
        material.AlbedoTexture = Picture(sheet);
        material.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
        material.RenderPriority = -1;
        return material;
    }

    /// <summary>Displays and lit drawings of the second sticker sheet. Without power they are dark, but still visible.</summary>
    private static StandardMaterial3D LitDecals()
    {
        StandardMaterial3D material = Decals("decals2");
        material.AlbedoColor = new Color("5a5a5e");
        material.VertexColorUseAsAlbedo = false;
        material.Roughness = 0.15f;
        material.EmissionEnabled = true;
        material.EmissionOperator = BaseMaterial3D.EmissionOperatorEnum.Multiply;
        material.Emission = Colors.White;
        material.EmissionTexture = Picture("decals2");
        material.EmissionEnergyMultiplier = 1.4f;
        return material;
    }

    private static StandardMaterial3D Glass() => Glass(new Color(0.03f, 0.035f, 0.04f, 0.22f));

    private static StandardMaterial3D Glass(string colour, float cover) => Glass(new Color(colour) { A = cover });

    private static StandardMaterial3D Glass(Color colour)
    {
        StandardMaterial3D material = Plain("0c1014", 0, 0.04f);
        material.AlbedoColor = colour;
        material.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
        material.VertexColorUseAsAlbedo = false;
        material.RenderPriority = 1;
        return material;
    }

    private static StandardMaterial3D Glow(string colour, float energy)
    {
        StandardMaterial3D material = Plain(colour, 0, 0.4f);
        material.VertexColorUseAsAlbedo = false;
        material.EmissionEnabled = true;
        material.Emission = new Color(colour);
        material.EmissionEnergyMultiplier = energy;
        return material;
    }

    private static Texture2D Picture(string name) => GD.Load<Texture2D>($"{TextureFolder}{name}.png");
}
