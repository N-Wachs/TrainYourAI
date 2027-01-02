using Godot;

namespace TrainYourAI.Game;

/// <summary>
/// All keys of the game. Movement uses physical keys, so it also fits other keyboard layouts.
/// The names are StringName and no texts, otherwise every question for a key would make a new one.
/// </summary>
public static class InputActions
{
    public static readonly StringName Forward = "walk_forward";
    public static readonly StringName Backward = "walk_backward";
    public static readonly StringName Left = "walk_left";
    public static readonly StringName Right = "walk_right";
    public static readonly StringName Use = "use";
    public static readonly StringName UseSecond = "use_second";
    public static readonly StringName InstallAll = "install_all";
    public static readonly StringName Phone = "phone";
    public static readonly StringName Back = "back";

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

    private static void AddKey(StringName action, Key key)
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
