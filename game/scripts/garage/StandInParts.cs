using Godot;
using TrainYourAI.Simulation.Hardware;

namespace TrainYourAI.Game.Garage;

/// <summary>Plain shapes with the right sizes and slots, only used if a model file is missing.</summary>
public static class StandInParts
{
    private static readonly Color Steel = new("6b6f76");
    private static readonly Color Dark = new("202226");

    public static Node3D Create(PartId part) => part.Kind switch
    {
        PartKinds.Case => CreateCase(part),
        PartKinds.Board => CreateBoard(part),
        PartKinds.Cpu => CreateSimple(new(0.004f, 0.04f, 0.04f), new(-0.002f, 0, 0), new Color("b8bcc4")),
        PartKinds.Cooler => CreateSimple(new(0.11f, 0.12f, 0.08f), new(-0.055f, 0, 0), new Color("9aa3af")),
        PartKinds.Ram => CreateSimple(new(0.035f, 0.13f, 0.02f), new(-0.018f, 0, 0), new Color("4e9a63")),
        PartKinds.Gpu => CreateSimple(
            new(0.11f, 0.036f, GetGpuLength(part)),
            new(-0.055f, -0.018f, GetGpuLength(part) / 2),
            new[] { new Color("5f86d9"), new Color("d9603f"), new Color("58b3a5"), new Color("8a7fb0") }[Math.Min(part.Brand, 3)]),
        PartKinds.Ssd => CreateSimple(new(0.008f, 0.07f, 0.1f), new(-0.004f, 0, 0), new Color("d9a441")),
        PartKinds.Psu => CreateSimple(new(0.15f, 0.086f, 0.14f), new(0, 0.043f, 0.07f), Dark),
        _ => throw new ArgumentException($"No shape is known for a {part.Kind}"),
    };

    private static float GetGpuLength(PartId part) => new[] { 0.176f, 0.248f, 0.308f, 0.32f }[PartModels.GetGeneration(part.Kind, part.Tier) - 1];

    private static Node3D CreateSimple(Vector3 size, Vector3 center, Color color)
    {
        var root = new Node3D();
        AddBox(root, "Body", size, center, color);
        return root;
    }

    private static Node3D CreateCase(PartId part)
    {
        (float width, float height, float depth) = part.Tier switch
        {
            0 => (0.20f, 0.42f, 0.42f),
            1 => (0.22f, 0.50f, 0.48f),
            _ => (0.25f, 0.58f, 0.55f),
        };
        Color color = part.Brand == 0 ? new Color("4a4e55") : new Color("d5d8dd");
        const float thickness = 0.004f;
        var root = new Node3D();
        AddBox(root, "Tray", new(thickness, height, depth), new(width / 2 - 0.01f, height / 2, 0), Steel);
        AddBox(root, "Bottom", new(width, thickness, depth), new(0, thickness / 2, 0), color);
        AddBox(root, "Top", new(width, thickness, depth), new(0, height - thickness / 2, 0), color);
        AddBox(root, "Back", new(width, height, thickness), new(0, height / 2, -depth / 2), Steel);
        AddBox(root, "Front", new(width, height, thickness), new(0, height / 2, depth / 2), color);
        AddBox(root, "Panel_Side", new(thickness, height, depth), new(-width / 2, height / 2, 0), color);
        AddSlot(root, "Slot_Board", new(width / 2 - 0.02f, height - 0.02f, -depth / 2 + 0.01f));
        AddSlot(root, "Slot_Psu", new(0, 0.01f, -depth / 2 + 0.01f));
        AddSlot(root, "Slot_Ssd", new(width / 2 - 0.013f, height * 0.6f, depth / 2 - 0.09f));
        return root;
    }

    private static Node3D CreateBoard(PartId part)
    {
        int slots = part.Tier + 1;
        float height = slots > 2 ? 0.305f : 0.244f;
        var root = new Node3D();
        AddBox(root, "Body", new(0.002f, height, 0.244f), new(-0.001f, -height / 2, 0.122f), part.Brand == 0 ? new Color("2f6b43") : Dark);
        AddSlot(root, "Slot_Cpu", new(-0.004f, -0.075f, 0.1f));
        AddSlot(root, "Slot_Cooler", new(-0.008f, -0.075f, 0.1f));
        AddSlot(root, "Slot_Ram", new(-0.004f, -0.075f, 0.2f));
        for (int slot = 0; slot < slots; slot++)
        {
            AddSlot(root, $"Slot_Gpu{slot + 1}", new(-0.012f, -0.165f - slot * 0.04f, 0));
        }

        return root;
    }

    private static void AddBox(Node3D root, string name, Vector3 size, Vector3 center, Color color)
    {
        root.AddChild(new MeshInstance3D
        {
            Name = name,
            Mesh = new BoxMesh { Size = size, Material = new StandardMaterial3D { AlbedoColor = color, Roughness = 0.7f } },
            Position = center,
        });
    }

    private static void AddSlot(Node3D root, string name, Vector3 position) => root.AddChild(new Node3D { Name = name, Position = position });
}
