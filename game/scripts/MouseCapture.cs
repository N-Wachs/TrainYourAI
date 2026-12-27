using Godot;

namespace TrainYourAI.Game;

/// <summary>Holds the mouse while walking. The self test switches this off, so it does not take the mouse away.</summary>
public static class MouseCapture
{
    public static bool IsAllowed { get; set; } = true;

    public static void Set(bool isCaptured)
    {
        Input.MouseMode = isCaptured && IsAllowed ? Input.MouseModeEnum.Captured : Input.MouseModeEnum.Visible;
    }
}
