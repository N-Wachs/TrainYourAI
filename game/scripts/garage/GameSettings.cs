using System.Text.Json;
using Godot;
using TrainYourAI.Simulation.Online;

namespace TrainYourAI.Game.Garage;

/// <summary>What the player chose in the pause menu. Saved apart from the game.</summary>
public sealed class GameSettings
{
    private string? _path;

    /// <summary>0 to 1.</summary>
    public double Volume { get; set; } = 0.8;

    public double MusicVolume { get; set; } = 0.5;

    public double MouseSpeed { get; set; } = 1;

    /// <summary>In degrees, vertical.</summary>
    public double FieldOfView { get; set; } = 75;

    public bool IsFullScreen { get; set; }

    /// <summary>Share of the full resolution of the 3D picture, 0.5 to 1.</summary>
    public double ResolutionScale { get; set; } = 1;

    public bool HasVsync { get; set; } = true;

    public bool HasHeadMovement { get; set; } = true;

    public bool ShowsGoal { get; set; } = true;

    /// <summary>Where the solo game and the online saves are. Empty for the standard folder, in which these settings always stay.</summary>
    public string SaveFolder { get; set; } = "";

    /// <summary>The name for the other players. Empty until the player has chosen one.</summary>
    public string UserName { get; set; } = "";

    /// <summary>The player knows what Epic receives and agrees. Before that nothing is sent there.</summary>
    public bool HasAcceptedOnline { get; set; }

    public static GameSettings Load(string path)
    {
        string realPath = ProjectSettings.GlobalizePath(path);
        GameSettings settings = new();
        try
        {
            if (File.Exists(realPath))
            {
                settings = JsonSerializer.Deserialize<GameSettings>(File.ReadAllText(realPath)) ?? settings;
            }
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"Settings cannot be read: {exception.Message}");
        }

        settings._path = realPath;
        settings.LimitValues();
        return settings;
    }

    public string GetSaveFolder(string standard) => SaveFolder == "" ? standard : SaveFolder;

    public bool Save()
    {
        try
        {
            // Written completely before the old one is replaced. Without its settings the game would not find the save folder.
            string newPath = _path! + ".new";
            File.WriteAllText(newPath, JsonSerializer.Serialize(this));
            File.Move(newPath, _path!, true);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"Settings cannot be saved: {exception.Message}");
            return false;
        }
    }

    public void Apply(Viewport viewport, Player player, bool mayChangeWindow)
    {
        player.MouseSpeed = (float)MouseSpeed;
        player.HasHeadMovement = HasHeadMovement;
        player.Camera.Fov = (float)FieldOfView;
        viewport.Scaling3DScale = (float)ResolutionScale;
        Sound.Instance?.SetVolume("Master", (float)Volume);
        Sound.Instance?.SetVolume(Sound.MusicBus, (float)MusicVolume);
        if (!mayChangeWindow)
        {
            return;
        }

        DisplayServer.VSyncMode wantedVsync = HasVsync ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled;
        if (DisplayServer.WindowGetVsyncMode() != wantedVsync)
        {
            DisplayServer.WindowSetVsyncMode(wantedVsync);
        }

        DisplayServer.WindowMode wanted = IsFullScreen ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed;
        DisplayServer.WindowMode current = DisplayServer.WindowGetMode();
        bool isFullScreen = current is DisplayServer.WindowMode.Fullscreen or DisplayServer.WindowMode.ExclusiveFullscreen;
        if (IsFullScreen != isFullScreen)
        {
            DisplayServer.WindowSetMode(wanted);
        }
    }

    private void LimitValues()
    {
        Volume = Math.Clamp(Volume, 0, 1);
        MusicVolume = Math.Clamp(MusicVolume, 0, 1);
        MouseSpeed = Math.Clamp(MouseSpeed, 0.2, 3);
        FieldOfView = Math.Clamp(FieldOfView, 60, 100);
        ResolutionScale = Math.Clamp(ResolutionScale, 0.5, 1);
        SaveFolder ??= "";
        UserName = OnlineRules.Clean(UserName ?? "", OnlineRules.LongestName);
    }
}
