using Godot;
using TrainYourAI.Game.Garage;
using TrainYourAI.Simulation.Updates;

namespace TrainYourAI.Game.Updates;

/// <summary>The windows after the start: what is new, and the way of an update. Looks like ui_drafts/update_2.</summary>
public partial class UpdateWindow : ColorRect
{
    private const float Width = 560;
    private const int MostFeatures = 6;
    private const double BytesPerMegabyte = 1e6;

    private Control? _page;
    private ProgressBar? _bar;
    private Label? _loadedText;
    private Label? _shareText;

    /// <summary>What Esc does, null if there is no way back.</summary>
    private Action? _goBack;

    /// <summary>The garage stands still while a window is open.</summary>
    public event Action<bool>? OpenChanged;

    public override void _Ready()
    {
        Color = HudParts.Shade;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Visible = false;
    }

    public void GoBack() => _goBack?.Invoke();

    public void Close()
    {
        ClearPage();
        if (Visible)
        {
            Visible = false;
            OpenChanged?.Invoke(false);
        }
    }

    public Task ShowNews(IReadOnlyList<UpdateEntry> entries, DateOnly lastVisit)
    {
        VBoxContainer column = OpenPage("What's new", UpdateLogView.WindowWidth);
        AddText(column, $"Since your last visit on {UpdateLogView.ToText(lastVisit)}");
        column.AddChild(new UpdateLogView(entries));
        return AddButtons(column, "Continue", null);
    }

    /// <returns>True for "Update now".</returns>
    public Task<bool> ShowAvailable(ReleaseInfo release, Version installed)
    {
        VBoxContainer column = OpenPage("Update available", Width);
        AddText(column, $"Version {release.Version}, {UpdateLogView.ToText(release.Date)}. You have {installed}.");
        if (release.FeatureNames.Count > 0)
        {
            PanelContainer box = HudParts.CreatePanel(UiStyle.CreateBox(UiStyle.Field, 14, 20, 16));
            VBoxContainer names = HudParts.WithSeparation(new VBoxContainer(), 6);
            box.AddChild(names);
            foreach (string name in release.FeatureNames.Take(MostFeatures))
            {
                names.AddChild(CreateWrappedText("• " + name, 20, UiStyle.Text));
            }

            if (release.FeatureNames.Count > MostFeatures)
            {
                names.AddChild(CreateWrappedText($"and {release.FeatureNames.Count - MostFeatures} more", 18, UiStyle.SoftText));
            }

            column.AddChild(box);
        }

        AddText(column, $"The download has {ToMegabytes(release.Bytes)} MB. The game restarts afterwards and keeps your save game.");
        return AddButtons(column, "Update now", "Later");
    }

    public void ShowLoading(ReleaseInfo release, Action cancel)
    {
        VBoxContainer column = OpenPage($"Downloading version {release.Version}", Width);
        _bar = new ProgressBar { MaxValue = release.Bytes, ShowPercentage = false, CustomMinimumSize = new Vector2(0, 10), MouseFilter = MouseFilterEnum.Ignore };
        _bar.AddThemeStyleboxOverride("background", UiStyle.CreateBox(UiStyle.Raised, 5));
        _bar.AddThemeStyleboxOverride("fill", UiStyle.CreateBox(UiStyle.Accent, 5));
        column.AddChild(_bar);
        HBoxContainer row = HudParts.WithSeparation(new HBoxContainer(), 16);
        _loadedText = HudParts.CreateText("", 18, 400, UiStyle.SoftText);
        _loadedText.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _shareText = HudParts.CreateText("", 18, 400, UiStyle.SoftText);
        row.AddChild(_loadedText);
        row.AddChild(_shareText);
        column.AddChild(row);
        AddSpace(column);
        column.AddChild(HudParts.CreateButton("Cancel", cancel));
        _goBack = cancel;
        ShowProgress(0);
    }

    public void ShowProgress(long loadedBytes)
    {
        if (_bar == null)
        {
            return;
        }

        _bar.Value = loadedBytes;
        _loadedText!.Text = $"{ToMegabytes(loadedBytes)} of {ToMegabytes((long)_bar.MaxValue)} MB";
        _shareText!.Text = $"{Math.Floor(loadedBytes / _bar.MaxValue * 100):0} %";
    }

    public void ShowInstalling(ReleaseInfo release)
    {
        AddText(OpenPage($"Installing version {release.Version}", Width), "Your game is saved. It closes now and starts again on its own.");
    }

    /// <returns>True for the first button.</returns>
    public Task<bool> ShowProblem(string title, string text, string button)
    {
        VBoxContainer column = OpenPage(title, Width);
        AddText(column, text);
        return AddButtons(column, button, "Keep playing");
    }

    private VBoxContainer OpenPage(string title, float width)
    {
        ClearPage();
        _page = HudParts.CreateWindow(title, width, out VBoxContainer column);
        AddChild(_page);
        if (!Visible)
        {
            Visible = true;
            OpenChanged?.Invoke(true);
        }

        return column;
    }

    private void ClearPage()
    {
        _page?.QueueFree();
        if (_page != null)
        {
            _page.Visible = false;
        }

        _page = null;
        _bar = null;
        _goBack = null;
    }

    private Task<bool> AddButtons(VBoxContainer column, string mainText, string? secondText)
    {
        // The next page must not be built while the button of this one is still working.
        var answer = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        AddSpace(column);
        column.AddChild(HudParts.CreateButton(mainText, () => answer.TrySetResult(true), true));
        if (secondText != null)
        {
            column.AddChild(HudParts.CreateButton(secondText, () => answer.TrySetResult(false)));
        }

        _goBack = () => answer.TrySetResult(false);
        return answer.Task;
    }

    private static void AddText(VBoxContainer column, string text) => column.AddChild(CreateWrappedText(text, 18, UiStyle.SoftText));

    private static Label CreateWrappedText(string text, int size, Color color)
    {
        Label label = HudParts.CreateText(text, size, 400, color);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        return label;
    }

    private static void AddSpace(VBoxContainer column) => column.AddChild(new Control { CustomMinimumSize = new Vector2(0, 2), MouseFilter = MouseFilterEnum.Ignore });

    private static string ToMegabytes(long bytes) => Math.Round(bytes / BytesPerMegabyte).ToString("0");
}
