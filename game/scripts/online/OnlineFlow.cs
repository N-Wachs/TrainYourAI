using System.Globalization;
using Godot;
using TrainYourAI.Game.Garage;
using TrainYourAI.Simulation.Online;

namespace TrainYourAI.Game.Online;

/// <summary>The way through the online windows: agree, name, list, join or create, and what comes from a running lobby.</summary>
public sealed class OnlineFlow
{
    private readonly GarageGame _garage;
    private readonly OnlineHub _hub;
    private readonly OnlineWindow _window;
    private readonly GameSettings _settings;
    private const double FirstRefreshSeconds = 2;

    /// <summary>Half of what Epic allows, the rest is for the button.</summary>
    private const double RefreshSeconds = 4;

    private readonly OnlineSaves _saves;
    private readonly string _version;
    private readonly LobbyChoice _choice = new();

    public OnlineFlow(GarageGame garage, OnlineWindow window, GameSettings settings, OnlineSaves saves, string version)
    {
        _garage = garage;
        _hub = OnlineHub.Instance;
        _window = window;
        _settings = settings;
        _saves = saves;
        _version = version;
    }

    /// <summary>Back to the pause menu.</summary>
    public event Action? Closed;

    /// <summary>The settings have a new name.</summary>
    public event Action? SettingsChanged;

    // ---------- before the list ----------

    /// <summary>"Multiplayer" in the pause menu.</summary>
    public void Start()
    {
        if (!_hub.Lobbies.IsAvailable)
        {
            _window.ShowMessage("Multiplayer is not available", "This build of the game has no access to Epic Online Services. You can keep playing alone.", [("Back", Close)]);
        }
        else if (!_settings.HasAcceptedOnline)
        {
            AskAgreement();
        }
        else if (!OnlineRules.IsName(_settings.UserName))
        {
            AskName(Close);
        }
        else
        {
            ShowList();
        }
    }

    private void AskAgreement() => _window.ShowMessage(
        "Play online",
        "Multiplayer runs through Epic Online Services. Epic receives your IP address and an anonymous ID of this PC for it. You do not need an Epic account. Other players only see your username.",
        [("Agree and continue", () =>
        {
            _settings.HasAcceptedOnline = true;
            SettingsChanged?.Invoke();
            Start();
        }), ("Back", Close)],
        1);

    private void AskName(Action goBack, string? problem = null, string? typed = null) => _window.ShowQuestion(
        "Your username",
        "The other players see this name. Several players can have the same one.",
        $"Username, {OnlineRules.ShortestName} to {OnlineRules.LongestName} characters",
        typed ?? _settings.UserName,
        OnlineRules.LongestName,
        "Continue",
        goBack,
        text =>
        {
            string name = OnlineRules.Clean(text, OnlineRules.LongestName);
            if (!OnlineRules.IsName(name))
            {
                AskName(goBack, $"The name needs at least {OnlineRules.ShortestName} characters.", text);
                return;
            }

            _settings.UserName = name;
            SettingsChanged?.Invoke();
            ShowList();
        },
        problem);

    // ---------- list and joining ----------

    /// <param name="search">Text in the search field.</param>
    private async void ShowList(string search = "")
    {
        _window.ShowWaiting("Looking for lobbies", Close);
        int page = _window.PageNumber;
        bool isConnected = await _hub.Lobbies.Connect();
        IReadOnlyList<LobbyEntry>? lobbies = isConnected && IsShown(page) ? await _hub.Lobbies.Search() : null;
        if (!IsShown(page))
        {
            return;
        }

        if (lobbies == null)
        {
            _window.ShowMessage(
                "Multiplayer is not available",
                "Epic Online Services cannot be reached. Check your internet connection. You can keep playing alone.",
                [("Try again", () => ShowList(search)), ("Back", Close)],
                1);
            return;
        }

        Action<IReadOnlyList<LobbyEntry>> update = _window.ShowLobbies(_settings.UserName, lobbies, _version, search, new LobbyListActions(
            Close,
            () => AskName(() => ShowList()),
            text => ShowList(text),
            lobby =>
            {
                if (lobby.IsLocked)
                {
                    AskPassword(lobby);
                }
                else
                {
                    Join(lobby, null);
                }
            },
            StartCreating));
        KeepListFresh(update);
    }

    /// <summary>Epic shows a new lobby only after some seconds, so one search is not enough. Ends when another page is shown.</summary>
    private async void KeepListFresh(Action<IReadOnlyList<LobbyEntry>> update)
    {
        int page = _window.PageNumber;
        double wait = FirstRefreshSeconds;
        while (true)
        {
            await _window.ToSignal(_window.GetTree().CreateTimer(wait), SceneTreeTimer.SignalName.Timeout);
            wait = RefreshSeconds;
            if (!IsShown(page))
            {
                return;
            }

            IReadOnlyList<LobbyEntry>? lobbies = await _hub.Lobbies.Search();
            if (!IsShown(page))
            {
                return;
            }

            if (lobbies != null)
            {
                update(lobbies);
            }
        }
    }

    private void AskPassword(LobbyEntry lobby, string? problem = null, string typed = "") => _window.ShowQuestion(
        lobby.Name,
        "This lobby needs a password.",
        "Password",
        typed,
        OnlineRules.LongestPassword,
        "Join",
        () => ShowList(),
        password => Join(lobby, password),
        problem,
        true);

    private async void Join(LobbyEntry lobby, string? password)
    {
        bool isCanceled = false;
        _window.ShowWaiting($"Joining {lobby.Name}", () =>
        {
            isCanceled = true;
            _hub.CancelJoining();
            ShowList();
        });
        bool isConnected = await _hub.Lobbies.Connect();
        JoinOutcome outcome = isConnected && !isCanceled
            ? await _hub.Join(_garage.Game.Data, lobby, _settings.UserName, password, _version)
            : new JoinOutcome(JoinResult.Unreachable);
        if (isCanceled || outcome.Result == JoinResult.Connected || !GodotObject.IsInstanceValid(_window))
        {
            return;
        }

        ShowRefusal(lobby, password, outcome);
    }

    private void ShowRefusal(LobbyEntry lobby, string? password, JoinOutcome outcome)
    {
        switch (outcome.Refusal?.Reason)
        {
            case RefusalReason.WrongPassword when outcome.Refusal.AttemptsLeft > 0:
                int left = outcome.Refusal.AttemptsLeft;
                AskPassword(lobby, $"Wrong password. {left} {(left == 1 ? "attempt" : "attempts")} left.", password ?? "");
                break;
            case RefusalReason.WrongPassword or RefusalReason.TooManyAttempts:
                ShowProblem("Wrong password", "You have no attempts left for this lobby.");
                break;
            case RefusalReason.Removed:
                ShowProblem("You cannot join", "The host has removed you from this lobby.");
                break;
            case RefusalReason.OtherVersion:
                ShowProblem("Another version", "The host plays another version of the game. Both need the same one.");
                break;
            case RefusalReason.BadName:
                AskName(() => ShowList(), "The host does not accept this name.");
                break;
            case RefusalReason.Full:
                ShowProblem("The lobby is full", "Somebody else took the last place.");
                break;
            default:
                if (outcome.Result == JoinResult.Full)
                {
                    ShowProblem("The lobby is full", "Somebody else took the last place.");
                }
                else
                {
                    ShowProblem("The lobby cannot be reached", "It was closed in the meantime, or the connection does not work.");
                }

                break;
        }

        void ShowProblem(string title, string text) => _window.ShowMessage(title, text, [("Other lobbies", () => ShowList()), ("Back", Close)]);
    }

    // ---------- create a lobby ----------

    private void StartCreating()
    {
        LoadSaves(0);
        if (_choice.Name.Length == 0)
        {
            _choice.Name = OnlineRules.Clean($"{_settings.UserName}'s garage", OnlineRules.LongestLobbyName);
        }

        ShowCreate();
    }

    private void LoadSaves(int selected)
    {
        _choice.Saves = _saves.Load();
        _choice.Selected = Math.Clamp(selected, 0, _choice.Saves.Count);
    }

    private void ShowCreate(string? problem = null) =>
        _window.ShowCreate(_choice, new CreateLobbyActions(() => ShowList(), OpenLobby, RenameSave, RestoreBackup, DeleteSave), problem);

    private async void OpenLobby()
    {
        string name = OnlineRules.Clean(_choice.Name, OnlineRules.LongestLobbyName);
        if (!OnlineRules.IsLobbyName(name))
        {
            ShowCreate($"The lobby name needs at least {OnlineRules.ShortestLobbyName} characters.");
            return;
        }

        if (_choice.IsLocked && !OnlineRules.IsPassword(_choice.Password))
        {
            ShowCreate($"The password needs at least {OnlineRules.ShortestPassword} characters.");
            return;
        }

        _window.ShowWaiting($"Opening {name}", null);
        int page = _window.PageNumber;
        OnlineSave save = _choice.Save ?? _saves.Create(name);
        Simulation.Game game = _choice.Save != null ? save.Store.LoadOrCreate(_garage.Game.Data)
            : _choice.IsCopy ? Simulation.Game.Load(_garage.Game.Data, _garage.Game.Save())
            : new Simulation.Game(_garage.Game.Data);
        if (save.Store.IsLocked)
        {
            _window.ShowMessage("The save game cannot be read", "Another program uses it or Windows does not allow it. Nothing was changed.", [("Try again", OpenLobby), ("Back", () => ShowCreate())], 1);
            return;
        }

        bool isOpen = await _hub.Lobbies.Connect()
            && await _hub.OpenLobby(save, game, name, _settings.UserName, _choice.IsLocked ? _choice.Password : null, _version);
        if (!isOpen && IsShown(page))
        {
            _window.ShowMessage("The lobby cannot be opened", "Epic Online Services cannot be reached. Check your internet connection.", [("Try again", OpenLobby), ("Back", () => ShowCreate())], 1);
        }
    }

    private void RenameSave()
    {
        if (_choice.Save is not { } save)
        {
            return;
        }

        int selected = _choice.Selected;
        _window.ShowQuestion("Rename", "Only you see this name.", "Name of the save game", save.Info.Name, OnlineRules.LongestLobbyName, "Rename", () => ShowCreate(), text =>
        {
            string name = OnlineRules.Clean(text, OnlineRules.LongestLobbyName);
            if (name.Length > 0)
            {
                save.Rename(name);
            }

            LoadSaves(selected);
            ShowCreate();
        });
    }

    private void RestoreBackup()
    {
        if (_choice.Save is not { BackupTime: { } time } save)
        {
            return;
        }

        string text = $"{save.Info.Name} returns to {time.ToString("d MMMM, HH:mm", CultureInfo.InvariantCulture)}, before the lobby was last opened. Everything after that is lost.";
        _window.ShowMessage("Go back to the backup?", text, [("Keep the current game", () => ShowCreate()), ("Go back", () =>
        {
            Try(save.RestoreBackup, "The backup cannot be used");
        })]);
    }

    private void DeleteSave()
    {
        if (_choice.Save is { } save)
        {
            _window.ShowMessage($"Delete {save.Info.Name}?", "The save game and its backup will be gone. This cannot be undone.",
                [("Keep", () => ShowCreate()), ("Delete", () => Try(save.Delete, "The save game cannot be deleted"))], 0, 480);
        }
    }

    /// <summary>Another program can block the files.</summary>
    private void Try(Action action, string problem)
    {
        string? text = null;
        try
        {
            action();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"{problem}: {exception.Message}");
            text = $"{problem}. Another program uses its files.";
        }

        LoadSaves(0);
        ShowCreate(text);
    }

    // ---------- in a lobby ----------

    public void ShowPlayers()
    {
        _window.ShowPlayers(_hub.LobbyName, _hub.Players, _hub.Self, Close, _hub.Mode != OnlineMode.Host ? null : player => _window.ShowMessage(
            $"Remove {player.Name}?",
            $"{player.Name} cannot come back into this lobby.",
            [("Keep", ShowPlayers), ("Remove", () =>
            {
                _hub.Host?.Remove(player.Number);
                ShowPlayers();
            })],
            0,
            460));
        _playersPage = _window.PageNumber;
    }

    private int _playersPage = -1;

    /// <summary>Somebody came or left while the list is open.</summary>
    public void RefreshPlayers()
    {
        if (_window.Visible && _window.PageNumber == _playersPage)
        {
            ShowPlayers();
        }
    }

    public void AskClosing() => _window.ShowMessage(
        "Close the lobby?",
        "The game is saved. The other players return to their own games.",
        [("Keep playing", Close), ("Close lobby", Leave)],
        0,
        460);

    public void Leave()
    {
        _window.ShowWaiting(_hub.Mode == OnlineMode.Host ? "Closing the lobby" : "Leaving the lobby", null);
        _ = _hub.Leave();
    }

    /// <summary>The first thing in the own garage after a lobby has ended without the player.</summary>
    public void ShowNotice(OnlineNotice notice)
    {
        switch (notice.End)
        {
            case OnlineEnd.Removed:
                _window.ShowMessage("The host has removed you", "You are back in your own garage.", [("Continue", Close), ("Other lobbies", Start)]);
                break;
            case OnlineEnd.Closed:
                _window.ShowMessage("The lobby is closed", $"{notice.HostName} has ended the game. You are back in your own garage.", [("Continue", Close), ("Other lobbies", Start)]);
                break;
            case OnlineEnd.LostAsHost:
                _window.ShowMessage("Connection lost", "Epic Online Services cannot be reached any more, so the lobby is closed. The game of the lobby is saved. You are back in your own garage.",
                    [("Continue", Close), ("Open a lobby again", StartCreating)]);
                break;
            default:
                _window.ShowMessage("Connection lost", "The lobby cannot be reached any more. You are back in your own garage.",
                    [("Join again", () =>
                    {
                        if (notice.Lobby != null)
                        {
                            Join(notice.Lobby, notice.Password);
                        }
                        else
                        {
                            Start();
                        }
                    }), ("Continue alone", Close)], 1);
                break;
        }
    }

    private bool IsShown(int page) => GodotObject.IsInstanceValid(_window) && _window.Visible && _window.PageNumber == page;

    private void Close()
    {
        _window.Close();
        Closed?.Invoke();
    }
}
