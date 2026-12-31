using Godot;

namespace TrainYourAI.Game.Garage;

/// <summary>Layers of the graphics card. They only decide which lamp has to be calculated for what.</summary>
public static class DrawLayers
{
    public const uint Room = 1;

    /// <summary>The racks fill the whole picture from near and have many small parts, so lamps far away leave them out.</summary>
    public const uint Racks = 2;

    /// <summary>Pipes, rails and other fixtures of the room. They are also on the layer of the room.</summary>
    public const uint Fixtures = 4;

    public static void Set(Node root, uint layer)
    {
        if (root is VisualInstance3D shape)
        {
            shape.Layers = layer;
        }

        foreach (Node child in root.GetChildren())
        {
            Set(child, layer);
        }
    }
}
