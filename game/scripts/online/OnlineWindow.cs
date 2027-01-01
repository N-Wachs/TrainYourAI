using System.Globalization;
using Godot;
using TrainYourAI.Game.Garage;
using TrainYourAI.Simulation.Online;
using TrainYourAI.Simulation.Texts;

namespace TrainYourAI.Game.Online;

/// <summary>What the player has chosen in "Create lobby".</summary>
public sealed class LobbyChoice
{
    public IReadOnlyList<OnlineSave> Saves { get; set; } = [];

    /// <summary>Number of a save. After them come the new game and the copy of the solo game.</summary>
    public int Selected { get; set; }

    public string Name { get; set; } = "";

    public bool IsLocked { get; set; }

    public string Password { get; set; } = "";

    public OnlineSave? Save => Selected < Saves.Count ? Saves[Selected] : null;

    public bool IsCopy => Selected == Saves.Count + 1;
}

/// <summary>All windows for playing together. They only show and ask, what happens then is decided by <see cref="OnlineFlow"/>.</summary>
public partial class OnlineWindow : ColorRect
{
    private const float ListWidth = 980;
    private const float MessageWidth = 560;
    private const float FormWidth = 480;
    private const float HostColumn = 170;
    private const float PlayersColumn = 90;
    private const float ButtonColumn = 108;
    private const float LongestNameWidth = 250;
    private const float TableHeight = 424;
    private const float SavesHeight = 314;
    private const int Gap = 16;

    private Control? _page;
    private Action? _goBack;

    /// <summary>Another page is shown, so an answer for the old one comes too late.</summary>
    public int PageNumber { get; private set; }

    public override void _Ready()
    {
        Color = HudParts.Shade;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Visible = false;
    }

    public void GoBack() => _goBack?.Invoke();

    /// <summary>For a question that needs an answer.</summary>
    public void BlockGoingBack() => _goBack = null;

    public void Close()
    {
        ClearPage();
        Visible = false;
    }

    /// <summary>For the tests: middle of a button with this text.</summary>
    public Button? FindButton(string text) => FindChildren("*", "Button", true, false).OfType<Button>()
        .FirstOrDefault(button => button.IsVisibleInTree() && button.Text == text && !button.Disabled);

    /// <summary>For the tests: everything that can be typed into.</summary>
    public IReadOnlyList<LineEdit> Fields => [.. FindChildren("*", "LineEdit", true, false).OfType<LineEdit>().Where(input => input.IsVisibleInTree())];

    /// <summary>For the tests.</summary>
    public bool HasText(string text) => FindChildren("*", "Label", true, false).OfType<Label>()
        .Any(label => label.IsVisibleInTree() && label.Text.Contains(text, StringComparison.Ordinal));

    // ---------- small windows ----------

    /// <param name="buttons">The first one is the main button. Esc does the same as the one with goesBack.</param>
    public void ShowMessage(string title, string text, (string Text, Action Pressed)[] buttons, int back = 0, float width = MessageWidth)
    {
        VBoxContainer column = OpenPage(title, width, buttons[back].Pressed);
        column.AddChild(OnlineParts.CreateWrappedText(text));
        AddSpace(column);
        for (int index = 0; index < buttons.Length; index++)
        {
            column.AddChild(HudParts.CreateButton(buttons[index].Text, buttons[index].Pressed, index == 0));
        }
    }

    /// <param name="cancel">Null if there is no way back any more.</param>
    public void ShowWaiting(string title, Action? cancel)
    {
        VBoxContainer column = OpenPage(title, FormWidth, cancel);
        column.AddChild(new Spinner());
        if (cancel != null)
        {
            AddSpace(column);
            column.AddChild(HudParts.CreateButton("Cancel", cancel));
        }
    }

    /// <summary>One question with one field: username, password or a new name for a save.</summary>
    public void ShowQuestion(string title, string text, string field, string value, int longest, string button, Action goBack, Action<string> answer,
        string? problem = null, bool isSecret = false)
    {
        VBoxContainer column = OpenPage(title, FormWidth, goBack);
        column.AddChild(OnlineParts.CreateWrappedText(text));
        AddSpace(column);
        LineEdit input = null!;
        input = OnlineParts.AddField(column, field, value, longest, () => answer(input.Text), isSecret);
        if (problem != null)
        {
            column.AddChild(OnlineParts.CreateWrappedText(problem, 18, HudParts.Bad));
        }

        AddSpace(column);
        AddRow(column, ("Back", goBack), (button, () => answer(input.Text)));
        input.GrabFocus();
        input.CaretColumn = value.Length;
    }

    // ---------- list of lobbies ----------

    /// <returns>Shows a newer list without touching the search field.</returns>
    public Action<IReadOnlyList<LobbyEntry>> ShowLobbies(string userName, IReadOnlyList<LobbyEntry> lobbies, string version, string search, LobbyListActions actions)
    {
        VBoxContainer column = OpenPage(null, ListWidth, actions.GoBack);
        HBoxContainer top = HudParts.WithSeparation(new HBoxContainer(), 14);
        Label title = HudParts.CreateText("Multiplayer", 32, 600);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        top.AddChild(title);
        HBoxContainer playing = HudParts.WithSeparation(new HBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter }, 6);
        playing.AddChild(HudParts.CreateText("Playing as", 18, 400, UiStyle.SoftText));
        playing.AddChild(HudParts.CreateText(userName, 18, 600));
        top.AddChild(playing);
        top.AddChild(OnlineParts.CreateSmallButton("Change name", actions.ChangeName));
        column.AddChild(top);
        column.AddChild(new Control { CustomMinimumSize = new Vector2(0, 2) });

        HBoxContainer searchRow = HudParts.WithSeparation(new HBoxContainer(), 12);
        LineEdit field = OnlineParts.CreateField(search, OnlineRules.LongestLobbyName);
        field.PlaceholderText = "Search for a lobby";
        searchRow.AddChild(field);
        searchRow.AddChild(OnlineParts.CreateIconButton(OnlineParts.RefreshIcon, "Refresh the list", () => actions.Refresh(field.Text)));
        column.AddChild(searchRow);

        PanelContainer table = HudParts.CreatePanel(UiStyle.CreateBox(UiStyle.Field, 14), new Vector2(0, TableHeight));
        column.AddChild(table);
        ShowTable(table, lobbies, version, search, actions.Join);
        field.TextChanged += text => ShowTable(table, lobbies, version, text, actions.Join);
        AddSpace(column);
        AddRow(column, ("Back", actions.GoBack), ("Create lobby", actions.Create));
        return newer =>
        {
            // Without a change nothing is built anew, so no click gets lost.
            if (!newer.ToHashSet().SetEquals(lobbies))
            {
                lobbies = newer;
                int place = FindScroll(table)?.ScrollVertical ?? 0;
                ShowTable(table, lobbies, version, field.Text, actions.Join);
                FindScroll(table)?.SetDeferred(ScrollContainer.PropertyName.ScrollVertical, place);
            }
        };
    }

    private static ScrollContainer? FindScroll(Node table) =>
        table.FindChildren("*", nameof(ScrollContainer), true, false).OfType<ScrollContainer>().FirstOrDefault(scroll => !scroll.IsQueuedForDeletion());

    private static void ShowTable(PanelContainer table, IReadOnlyList<LobbyEntry> lobbies, string version, string search, Action<LobbyEntry> join)
    {
        HudParts.Clear(table);
        LobbyEntry[] found = [.. lobbies.Where(lobby => lobby.Name.Contains(search.Trim(), StringComparison.CurrentCultureIgnoreCase))];
        if (found.Length == 0)
        {
            VBoxContainer empty = HudParts.WithSeparation(new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center }, 4);
            foreach (Label label in new[] { HudParts.CreateText("No lobby found", 22, 600), HudParts.CreateText("New lobbies appear here after a few seconds. You can also create your own.", 18, 400, UiStyle.SoftText) })
            {
                label.HorizontalAlignment = HorizontalAlignment.Center;
                empty.AddChild(label);
            }

            table.AddChild(empty);
            return;
        }

        VBoxContainer all = HudParts.WithSeparation(new VBoxContainer(), 0);
        table.AddChild(all);
        HBoxContainer head = CreateLine(all, 42, false);
        head.AddChild(CreateNameCell("Lobby", 16, 400));
        head.AddChild(OnlineParts.CreateCell("Host", HostColumn, 16));
        head.AddChild(OnlineParts.CreateCell("Players", PlayersColumn, 16));
        head.AddChild(OnlineParts.CreateCell("Garage", HostColumn, 16));
        head.AddChild(new Control { CustomMinimumSize = new Vector2(ButtonColumn, 0) });

        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        all.AddChild(scroll);
        VBoxContainer lines = HudParts.WithSeparation(new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill }, 0);
        scroll.AddChild(lines);

        // First those that can be joined.
        foreach (LobbyEntry lobby in found.OrderBy(lobby => lobby.Version != version).ThenBy(lobby => lobby.Players >= OnlineRules.MostPlayers).ThenBy(lobby => lobby.Name))
        {
            AddLobby(lines, lobby, version, join);
        }
    }

    private static void AddLobby(VBoxContainer lines, LobbyEntry lobby, string version, Action<LobbyEntry> join)
    {
        bool isOther = lobby.Version != version;
        HBoxContainer line = CreateLine(lines, 60, true);
        HBoxContainer name = HudParts.WithSeparation(new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill }, 10);
        // Only as wide as the text, so the lock stands directly behind it.
        float width = Math.Min(LongestNameWidth, UiStyle.GetFont(600).GetStringSize(lobby.Name, HorizontalAlignment.Left, -1, 20).X + 2);
        Label nameText = OnlineParts.CreateCell(lobby.Name, width, 20, 600, isOther ? UiStyle.SoftText : UiStyle.Text);
        name.AddChild(nameText);
        if (lobby.IsLocked)
        {
            name.AddChild(OnlineParts.CreateIcon(OnlineParts.LockIcon, 18, UiStyle.SoftText));
        }

        line.AddChild(name);
        line.AddChild(OnlineParts.CreateCell(lobby.Host, HostColumn));
        line.AddChild(OnlineParts.CreateCell($"{lobby.Players} of {OnlineRules.MostPlayers}", PlayersColumn));
        if (isOther)
        {
            Label other = OnlineParts.CreateCell($"Has version {lobby.Version}", HostColumn + Gap + ButtonColumn, 17, 400, HudParts.Warning);
            other.HorizontalAlignment = HorizontalAlignment.Right;
            line.AddChild(other);
            return;
        }

        line.AddChild(OnlineParts.CreateCell(lobby.Garage, HostColumn));
        bool isFull = lobby.Players >= OnlineRules.MostPlayers;
        Button button = OnlineParts.CreateSmallButton(isFull ? "Full" : "Join", () => join(lobby));
        button.CustomMinimumSize = new Vector2(ButtonColumn, 40);
        button.Disabled = isFull;
        line.AddChild(button);
    }

    private static Label CreateNameCell(string text, int size, int weight, Color? color = null)
    {
        Label label = OnlineParts.CreateCell(text, 0, size, weight, color);
        label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        return label;
    }

    private static HBoxContainer CreateLine(VBoxContainer parent, float height, bool hasBorder)
    {
        StyleBoxFlat box = UiStyle.CreateBox(Colors.Transparent, 0);
        box.ContentMarginLeft = 20;
        box.ContentMarginRight = 12;
        box.BorderColor = UiStyle.Line;
        box.BorderWidthTop = hasBorder ? 1 : 0;
        PanelContainer panel = HudParts.CreatePanel(box, new Vector2(0, height));
        HBoxContainer line = HudParts.WithSeparation(new HBoxContainer(), Gap);
        panel.AddChild(line);
        parent.AddChild(panel);
        return line;
    }

    // ---------- create a lobby ----------

    public void ShowCreate(LobbyChoice choice, CreateLobbyActions actions, string? problem = null)
    {
        VBoxContainer column = OpenPage("Create lobby", ListWidth, actions.GoBack);
        HBoxContainer columns = HudParts.WithSeparation(new HBoxContainer(), 32);
        column.AddChild(columns);

        VBoxContainer left = HudParts.WithSeparation(new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill }, 10);
        columns.AddChild(left);
        left.AddChild(HudParts.CreateText("Which save game?", 17, 400, UiStyle.SoftText));
        AddSaves(left, choice, actions);

        VBoxContainer right = HudParts.WithSeparation(new VBoxContainer { CustomMinimumSize = new Vector2(400, 0) }, 18);
        columns.AddChild(right);
        LineEdit name = OnlineParts.AddField(right, "Lobby name", choice.Name, OnlineRules.LongestLobbyName, actions.Create);
        name.TextChanged += text => choice.Name = text;
        AddAccess(right, choice, actions);
        if (problem != null)
        {
            right.AddChild(OnlineParts.CreateWrappedText(problem, 17, HudParts.Bad));
        }

        AddSpace(column);
        AddRow(column, ("Back", actions.GoBack), ("Create lobby", actions.Create));
    }

    private static void AddSaves(VBoxContainer left, LobbyChoice choice, CreateLobbyActions actions)
    {
        PanelContainer field = HudParts.CreatePanel(UiStyle.CreateBox(UiStyle.Field, 14, 8, 8), new Vector2(0, SavesHeight));
        left.AddChild(field);
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        field.AddChild(scroll);
        VBoxContainer list = HudParts.WithSeparation(new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill }, 6);
        scroll.AddChild(list);

        HBoxContainer tools = HudParts.WithSeparation(new HBoxContainer(), 8);
        left.AddChild(tools);
        Button rename = OnlineParts.CreateSmallButton("Rename", actions.Rename);
        Button restore = OnlineParts.CreateSmallButton("Restore backup", actions.Restore);
        Button delete = OnlineParts.CreateSmallButton("Delete", actions.Delete);
        tools.AddChild(rename);
        tools.AddChild(restore);
        tools.AddChild(delete);

        var buttons = new List<Button>();
        foreach (OnlineSave save in choice.Saves)
        {
            AddSave(save.Info.Name, DescribeSave(save.Info));
        }

        AddSave("New game", "Starts with an empty garage");
        AddSave("Copy of your solo game", "Your solo game stays as it is");
        ShowSelection();

        void AddSave(string name, string text)
        {
            int index = buttons.Count;
            Button button = HudParts.CreateButton("", () =>
            {
                choice.Selected = index;
                ShowSelection();
            });
            button.CustomMinimumSize = new Vector2(0, 68);
            VBoxContainer texts = HudParts.WithSeparation(new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center }, 0);
            texts.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, LayoutPresetMode.Minsize, 0);
            texts.OffsetLeft = 16;
            texts.OffsetRight = -16;
            texts.AddChild(OnlineParts.CreateCell(name, 0, 20, 600, UiStyle.Text));
            texts.AddChild(OnlineParts.CreateCell(text, 0, 16));
            button.AddChild(texts);
            list.AddChild(button);
            buttons.Add(button);
        }

        void ShowSelection()
        {
            for (int index = 0; index < buttons.Count; index++)
            {
                StyleBoxFlat normal = UiStyle.CreateBox(index == choice.Selected ? UiStyle.Raised : Colors.Transparent, 10);
                normal.SetBorderWidthAll(2);
                normal.BorderColor = index == choice.Selected ? UiStyle.Accent : Colors.Transparent;
                OnlineParts.SetBoxes(buttons[index], normal, index == choice.Selected ? normal : UiStyle.CreateBox(UiStyle.Raised, 10));
            }

            rename.Disabled = delete.Disabled = choice.Save == null;
            restore.Disabled = choice.Save?.BackupTime == null;
        }
    }

    /// <summary>Open or with a password.</summary>
    private static void AddAccess(VBoxContainer right, LobbyChoice choice, CreateLobbyActions actions)
    {
        PanelContainer frame = HudParts.CreatePanel(UiStyle.CreateBox(UiStyle.Field, 12, 4, 4));
        HBoxContainer row = HudParts.WithSeparation(new HBoxContainer(), 4);
        frame.AddChild(row);
        right.AddChild(frame);
        Button open = HudParts.CreateButton("Open", () => { });
        Button locked = HudParts.CreateButton("With password", () => { });
        foreach (Button button in new[] { open, locked })
        {
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            button.CustomMinimumSize = new Vector2(10, 46);
            row.AddChild(button);
        }

        StyleBoxFlat box = UiStyle.CreateBox(UiStyle.Field, 12, 16, 13);
        box.BorderWidthLeft = 4;
        box.BorderColor = HudParts.Warning;
        PanelContainer warning = HudParts.CreatePanel(box);
        warning.AddChild(OnlineParts.CreateWrappedText("Everyone can join an open lobby and buy, sell or delete everything in your garage.", 17, UiStyle.Text));
        right.AddChild(warning);
        LineEdit password = OnlineParts.AddField(right, "Password", choice.Password, OnlineRules.LongestPassword, actions.Create, true);
        password.TextChanged += text => choice.Password = text;
        var passwordBlock = (Control)password.GetParent();
        open.Pressed += () => Choose(false);
        locked.Pressed += () => Choose(true);
        ShowChoice();

        void Choose(bool isLocked)
        {
            choice.IsLocked = isLocked;
            ShowChoice();
            if (isLocked)
            {
                password.GrabFocus();
            }
        }

        void ShowChoice()
        {
            warning.Visible = !choice.IsLocked;
            passwordBlock.Visible = choice.IsLocked;
            foreach ((Button button, bool isOn) in new[] { (open, !choice.IsLocked), (locked, choice.IsLocked) })
            {
                StyleBoxFlat normal = UiStyle.CreateBox(isOn ? UiStyle.Raised : Colors.Transparent, 9, 10, 4);
                OnlineParts.SetBoxes(button, normal, isOn ? normal : UiStyle.CreateBox(new Color(UiStyle.Raised, 0.5f), 9, 10, 4));
                button.AddThemeColorOverride("font_color", isOn ? UiStyle.Text : UiStyle.SoftText);
            }
        }
    }

    private static string DescribeSave(SaveInfo info)
    {
        int days = (DateTime.Today - info.LastPlayed.Date).Days;
        string played = days switch
        {
            0 => "played today",
            1 => "played yesterday",
            _ => $"played on {info.LastPlayed.ToString(info.LastPlayed.Year == DateTime.Today.Year ? "d MMMM" : "d MMMM yyyy", CultureInfo.InvariantCulture)}",
        };
        return info.Garage.Length == 0 ? played : $"{info.Garage}, {NumberTexts.Money(info.Money)}, {played}";
    }

    // ---------- players ----------

    /// <param name="remove">Null for guests.</param>
    public void ShowPlayers(string lobbyName, IReadOnlyList<OnlinePlayer> players, OnlinePlayer? self, Action goBack, Action<OnlinePlayer>? remove)
    {
        VBoxContainer column = OpenPage("Players", MessageWidth, goBack);
        column.AddChild(OnlineParts.CreateWrappedText($"{lobbyName}, {players.Count} of {OnlineRules.MostPlayers}"));
        VBoxContainer list = HudParts.WithSeparation(new VBoxContainer(), 8);
        column.AddChild(list);
        foreach (OnlinePlayer player in players.OrderBy(player => player.Number != self?.Number))
        {
            HBoxContainer row = AddPlayerRow(list);
            row.AddChild(OnlineParts.CreateSwatch(player.Color));
            row.AddChild(HudParts.CreateText(player.Name, 20, 600));
            string notes = string.Join(", ", new[] { player.Number == self?.Number ? "You" : "", player.IsHost ? "Host" : "" }.Where(note => note.Length > 0));
            Label note = HudParts.CreateText(notes, 17, 400, UiStyle.SoftText);
            note.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            row.AddChild(note);
            if (remove != null && !player.IsHost)
            {
                row.AddChild(OnlineParts.CreateSmallButton("Remove", () => remove(player)));
            }
        }

        for (int place = players.Count; place < OnlineRules.MostPlayers; place++)
        {
            AddPlayerRow(list).AddChild(HudParts.CreateText("Free place", 20, 400, OnlineParts.Faint));
        }

        AddSpace(column);
        column.AddChild(HudParts.CreateButton("Back", goBack, true));
    }

    private static HBoxContainer AddPlayerRow(VBoxContainer list)
    {
        StyleBoxFlat box = UiStyle.CreateBox(UiStyle.Field, 12, 20, 0);
        box.ContentMarginRight = 12;
        PanelContainer panel = HudParts.CreatePanel(box, new Vector2(0, 62));
        HBoxContainer row = HudParts.WithSeparation(new HBoxContainer(), 14);
        panel.AddChild(row);
        list.AddChild(panel);
        return row;
    }

    // ---------- pages ----------

    private VBoxContainer OpenPage(string? title, float width, Action? goBack)
    {
        ClearPage();
        PageNumber++;
        _page = HudParts.CreateWindow(title ?? "", width, out VBoxContainer column);
        if (title == null)
        {
            HudParts.Clear(column);
        }

        AddChild(_page);
        _goBack = goBack;
        Visible = true;
        return column;
    }

    private void ClearPage()
    {
        if (_page != null)
        {
            // A button of this page may still be at work.
            _page.Visible = false;
            _page.QueueFree();
        }

        _page = null;
        _goBack = null;
        PageNumber++;
    }

    private static void AddRow(VBoxContainer column, (string Text, Action Pressed) second, (string Text, Action Pressed) main)
    {
        HBoxContainer row = HudParts.WithSeparation(new HBoxContainer(), 12);
        foreach (((string text, Action pressed), bool isMain) in new[] { (second, false), (main, true) })
        {
            Button button = HudParts.CreateButton(text, pressed, isMain);
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            row.AddChild(button);
        }

        column.AddChild(row);
    }

    private static void AddSpace(VBoxContainer column) => column.AddChild(new Control { CustomMinimumSize = new Vector2(0, 2), MouseFilter = MouseFilterEnum.Ignore });
}

/// <param name="Refresh">With the text in the search field, so it is still there afterwards.</param>
public sealed record LobbyListActions(Action GoBack, Action ChangeName, Action<string> Refresh, Action<LobbyEntry> Join, Action Create);

public sealed record CreateLobbyActions(Action GoBack, Action Create, Action Rename, Action Restore, Action Delete);
