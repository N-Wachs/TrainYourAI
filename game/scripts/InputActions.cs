using Godot;

namespace TrainYourAI.Game;

/// <summary>All keys of the game. Movement uses physical keys, so it also fits other keyboard layouts.</summary>
public static class InputActions
{
    public const string Forward = "walk_forward";
    public const string Backward = "walk_backward";
    public const string Left = "walk_left";
    public const string Right = "walk_right";
    public const string Use = "use";
    public const string UseSecond = "use_second";
    public const string InstallAll = "install_all";
    public const string Phone = "phone";
    public const string Back = "back";

    /// <summary>Device number for "every device", otherwise only the first one works.</summary>
    private const int EveryDevice = -1;

    public static void Register()
    {
        // After "New game" the scene starts again, but the keys are still there.
        if (InputMap.HasAction(Forward))
        {
            return;
        }

        AddKey(Forward, Key.W);
        AddKey(Backward, Key.S);
        AddKey(Left, Key.A);
        AddKey(Right, Key.D);
        AddKey(Use, Key.E);
        AddKey(UseSecond, Key.F);
        AddKey(InstallAll, Key.R);
        AddKey(Phone, Key.Tab);
        AddKey(Back, Key.Escape);
        InputMap.ActionAddEvent(Back, new InputEventMouseButton { ButtonIndex = MouseButton.Right, Device = EveryDevice });
    }

    private static void AddKey(string action, Key key)
    {
        if (!InputMap.HasAction(action))
        {
            InputMap.AddAction(action);
        }

        if (InputMap.ActionGetEvents(action).Count == 0)
        {
            InputMap.ActionAddEvent(action, new InputEventKey { PhysicalKeycode = key, Device = EveryDevice });
        }
    }
}
