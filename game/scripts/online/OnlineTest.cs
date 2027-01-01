using Godot;
using TrainYourAI.Game.Garage;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Online;

namespace TrainYourAI.Game.Online;

/// <summary>
/// Two games on one PC play together without Epic, through the real windows. Each needs its own APPDATA and both the same folder:
/// --path game -- onlinetest host folder, and the same with guest. Pictures are put into that folder.
/// With party0 (the host) to party3 instead, four games check what the players see of each other.
/// With epic instead of host one game alone opens and finds a real lobby, this needs the access data.
/// </summary>
public partial class OnlineTest : Node
{
    /// <summary>Apart from the real settings and saves, even if somebody forgets the other APPDATA.</summary>
    public const string UserFolder = "user://onlinetest/";

    private const string Argument = "onlinetest";
    private const string Password = "garage";
    private const double LongestWait = 25;

    /// <summary>So the other games do not wait for one that has given up.</summary>
    private const string FailedFile = "failed";

    private static OnlineTest? _instance;

    private readonly string _folder;
    private readonly string _role;
    private int _failureCount;
    private int _pictureCount;

    private OnlineTest(string folder, string role)
    {
        _folder = folder;
        _role = role;
    }

    public OnlineTest() : this("", "")
    {
    }

    /// <summary>Everything except for the check with Epic runs without it.</summary>
    public static bool UsesEpic => GetFolder() != null && GetRole() == "epic";

    private bool IsHost => _role != "guest";

    private static OnlineHub Hub => OnlineHub.Instance;

    private static GarageGame Garage => Hub.Garage!;

    private static OnlineWindow Window => Garage.Hud.Online;

    private static Simulation.Game Rules => Garage.Game;

    /// <summary>The folder for both games, null if this is no online test.</summary>
    public static string? GetFolder()
    {
        string[] arguments = OS.GetCmdlineUserArgs();
        int index = Array.IndexOf(arguments, Argument);
        return index >= 0 && index + 2 < arguments.Length ? arguments[index + 2] : null;
    }

    /// <summary>Only once, the test stays while the garage is built again.</summary>
    public static void Start(GarageGame garage)
    {
        if (_instance == null)
        {
            _instance = new OnlineTest(GetFolder()!, GetRole());
            garage.GetTree().Root.CallDeferred(Node.MethodName.AddChild, _instance);
        }
    }

    private static string GetRole()
    {
        string[] arguments = OS.GetCmdlineUserArgs();
        return arguments[Array.IndexOf(arguments, Argument) + 1];
    }

    public override async void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        try
        {
            await Wait(1);
            await (UsesEpic ? RunEpic() : _role.StartsWith(PartyRole) ? RunParty() : IsHost ? RunHost() : RunGuest());
        }
        catch (Exception exception)
        {
            Check(false, exception.ToString());
            File.WriteAllText(Path.Combine(_folder, FailedFile), _role);
        }

        GD.Print(_failureCount == 0 ? "ONLINETEST PASSED" : $"ONLINETEST FAILED: {_failureCount}");
        if (_role == "host")
        {
            // Like a crash, the guest has to notice it.
            OS.Kill(OS.GetProcessId());
            return;
        }

        GarageGame.StopSounds(Garage);
        await Wait(0.2);
        GetTree().Quit(_failureCount == 0 ? 0 : 1);
    }

    /// <summary>Nobody disturbs it with the real mouse.</summary>
    public override void _Input(InputEvent inputEvent) => GetViewport().SetInputAsHandled();

    /// <summary>One PC is always the same player for Epic, so nobody can join here.</summary>
    private async Task RunEpic()
    {
        await OpenMultiplayer("Mika");
        await Press("Create lobby");
        await Press("With password");
        string name = $"Test {Random.Shared.Next(100_000, 999_999)}";
        Window.Fields[0].Text = name;
        Window.Fields[0].EmitSignal(LineEdit.SignalName.TextChanged, name);
        Window.Fields[1].Text = Password;
        Window.Fields[1].EmitSignal(LineEdit.SignalName.TextChanged, Password);
        await Press("Create lobby");
        await WaitFor(() => Hub.Mode == OnlineMode.Host && Hub.Garage is { IsPaused: false }, "the lobby is open at Epic");
        LobbyEntry? found = await Find(name, entry => true);
        Check(found is { Host: "Mika", Players: 1, Garage: "Garage", IsLocked: true }, $"the lobby is found with the right data: {(found == null ? "nothing" : found with { Id = "" })}");
        await Hub.Lobbies.ShowGarage("Workshop");
        Check(await Find(name, entry => entry.Garage == "Workshop") != null, "the list shows the new garage");
        await Hub.Leave();
        await WaitFor(() => Hub.Mode == OnlineMode.Solo && Hub.Garage != null, "the host is back in the own garage");

        // The search of Epic is a few seconds behind.
        ulong start = Time.GetTicksMsec();
        bool isGone = false;
        while (!isGone && Time.GetTicksMsec() < start + 40_000)
        {
            await Wait(1);
            isGone = (await Hub.Lobbies.Search())?.All(entry => entry.Name != name) == true;
        }

        Check(isGone, $"the closed lobby is not in the list any more, after {(Time.GetTicksMsec() - start) / 1000.0:0.0} s");
    }

    private async Task<LobbyEntry?> Find(string name, Func<LobbyEntry, bool> isRight)
    {
        for (int attempt = 0; attempt < 8; attempt++)
        {
            if ((await Hub.Lobbies.Search())?.FirstOrDefault(entry => entry.Name == name && isRight(entry)) is { } found)
            {
                return found;
            }

            await Wait(1);
        }

        return null;
    }

    private async Task RunHost()
    {
        TestSaves();
        await TestSaveFolder();
        Rules.State.Money = 1234;
        await OpenMultiplayer("Mika");
        Check(Window.HasText("No lobby found"), "the list is empty at the start");
        await TakePicture("list_empty");
        await Press("Create lobby");
        await TakePicture("create_open");
        await Press("With password");
        Window.Fields[0].Text = "Late night training";
        Window.Fields[0].EmitSignal(LineEdit.SignalName.TextChanged, "Late night training");
        await Press("Create lobby");
        Check(Window.HasText("at least 4 characters"), "a password is needed");
        Window.Fields[1].Text = Password;
        Window.Fields[1].EmitSignal(LineEdit.SignalName.TextChanged, Password);
        await TakePicture("create_locked");
        await Press("Create lobby");
        await WaitFor(() => Hub.Mode == OnlineMode.Host && Hub.Garage is { IsPaused: false }, "the lobby is open");
        await Wait(1);
        Check(Math.Abs(Rules.State.Money - 1234) > 1, "the lobby has its own game");
        Rules.State.Money = 50_000;
        Tell("open");

        await WaitFor(() => Hub.Players.Count == 2, "a guest joins");
        await Wait(0.3);
        Check(Garage.Hud.LastToast == "Toni joined", "a message says who joined");
        await TakePicture("toni_joined");
        await WaitFor(() => Rules.State.Orders.Count == 1, "the order of the guest arrives at the host");
        Rules.State.Orders[0].SecondsLeft = 0.5;
        await WaitFor(() => Garage.Package.IsLying, "the package comes at the host");
        Tell("package");
        await WaitFor(() => Rules.State.Package.Count == 0 && !Garage.Package.IsLying, "the package disappears when the guest unpacks it");

        // The menu does not stop the game.
        PressMenu();
        double before = Rules.State.PlaySeconds;
        await Wait(1);
        Check(Garage.IsPaused && !GetTree().Paused && Rules.State.PlaySeconds > before + 0.5, "the game continues behind the menu");
        await TakePicture("menu_host");
        await PressMenuButton("Players");
        await TakePicture("players_host");
        Tell("menu");
        await WaitFor(() => Hub.Players.Count == 1, "the guest leaves");
        await Wait(0.2);
        Check(Window.HasText("1 of 4"), "the open list of players changes at once");
        await Press("Back");
        PressMenu();
        Check(!Garage.IsPaused && Garage.Player.HasControl, "the menu closes again");
        await Wait(0.2);
        Check(Garage.Hud.LastToast == "Toni left", "a message says who left");

        await WaitFor(() => Hub.Players.Count == 2, "the guest comes back");
        Rules.State.Money = 10_000_000;
        Rules.State.BestParameters = 1e12;
        Check(Rules.BuyGarage(), "the host buys the next garage");
        foreach (Order order in Rules.State.Orders)
        {
            order.SecondsLeft = 0.5;
        }

        await WaitFor(() => Rules.State.GarageLevel == 1 && !Garage.IsMoving && Garage.Room.Plan.Number == RoomPlan.GetRoomNumber(1), "the host moves");
        await WaitForOther("moved");
        PressMenu();
        await PressMenuButton("Players");
        await Press("Remove");
        await TakePicture("remove");
        await Press("Remove");
        Check(Hub.Players.Count == 1, "the guest is removed");
        await Press("Back");

        await WaitFor(() => Hub.Players.Count == 2, "another guest joins");
        await WaitForOther("back");
        await PressMenuButton("Close lobby");
        await TakePicture("close_lobby");
        double money = Rules.State.Money;
        await Press("Close lobby");
        await WaitFor(() => Hub.Mode == OnlineMode.Solo && Hub.Garage != null, "the host is back in the own garage");
        await Wait(1);
        Check(Math.Abs(Rules.State.Money - 1234) < 1 && Rules.State.GarageLevel == 0, "the solo game of the host is unchanged");
        Check(Directory.GetDirectories(Path.Combine(ChosenFolder, "online")).Length == 1, "the online save is in the chosen folder");
        Check(!Directory.Exists(Path.Combine(StandardFolder, "online")), "and not in the standard folder");
        Tell("closed");

        await OpenMultiplayer(null);
        await Press("Create lobby");
        Check(Window.HasText("Late night training"), "the online save is in the list");
        await Press("Rename");
        Window.Fields[0].Text = "Garage with Toni";
        await Press("Rename");
        Check(Window.HasText("Garage with Toni"), "the save has its new name");
        await TakePicture("saves");
        await Press("Create lobby");
        await WaitFor(() => Hub.Mode == OnlineMode.Host && Hub.Garage is { IsPaused: false }, "the save is opened again");
        await Wait(1);
        Check(Rules.State.GarageLevel == 1 && Rules.State.Money >= money - 100, "the online save continues where it was");
        Check(Hub.Save!.BackupTime != null, "there is a backup from before");
        Tell("again");
        await WaitFor(() => Hub.Players.Count == 2, "the guest joins the open lobby");
        await WaitForOther("crash");
    }

    /// <summary>The files of the online saves, without a lobby.</summary>
    private void TestSaves()
    {
        var saves = new OnlineSaves(UserFolder + "saves/");
        var game = new Simulation.Game(Rules.Data);
        OnlineSave save = saves.Create("First");
        Check(saves.Load().Count == 0, "a save without a game is not in the list");
        game.State.Money = 10;
        save.Save(game);
        save.KeepBackup();
        game.State.Money = 20;
        save.Save(game);
        save.Save(game);
        save.Rename("Second");
        OnlineSave loaded = saves.Load().Single();
        Check(loaded.Info is { Name: "Second", Money: 20 } && loaded.BackupTime != null, "a save keeps its name and its description");
        loaded.RestoreBackup();
        loaded = saves.Load().Single();
        Check(loaded.Info is { Name: "Second", Money: 10 } && loaded.Store.LoadOrCreate(Rules.Data).State.Money == 10, "the backup brings the old game back");
        loaded.Delete();
        Check(saves.Load().Count == 0, "a deleted save is gone");
    }

    private string ChosenFolder => Path.Combine(_folder, "my saves");

    private static string StandardFolder => ProjectSettings.GlobalizePath(UserFolder);

    /// <summary>At the end the chosen folder is in use, so the lobbies are tested with it.</summary>
    private async Task TestSaveFolder()
    {
        Directory.CreateDirectory(ChosenFolder);
        Rules.State.Money = 4321;
        PressMenu();
        await PressMenuButton("Settings");
        await TakePicture("settings");
        await PressMenuButton("Change");
        Check(Window.HasText("all online games are saved here"), "the window shows where the saves are");
        Check(Window.FindButton("Use the standard folder") == null, "the standard folder is already in use");
        await TakePicture("save_folder");
        await ChangeSaveFolder(ChosenFolder, "Move the saves", 4321, "save_folder_move");
        Check(File.Exists(Path.Combine(ChosenFolder, "savegame.json")) && Directory.GetFiles(StandardFolder, "savegame*").Length == 0, "the save game has moved");
        Check(File.Exists(Path.Combine(StandardFolder, "settings.json")), "the settings stay");
        Check(Garage.Hud.LastToast == "Your saves have moved", "a message says so");

        // Like a drive that is not connected.
        string away = ChosenFolder + " away";
        Directory.Move(ChosenFolder, away);
        Garage.Rebuild();
        await WaitFor(() => Hub.Garage is { IsRebuilding: false } && Window.HasText("is not there"), "a missing folder is noticed");
        PressMenu();
        await TakePicture("save_folder_missing");
        Check(Window.HasText("is not there") && Garage.IsPaused, "the question needs an answer");
        Garage.Save();
        Check(!Directory.Exists(ChosenFolder) && Directory.GetFiles(StandardFolder, "savegame*").Length == 0, "nothing is saved meanwhile");
        Directory.Move(away, ChosenFolder);
        await Press("Try again");
        await WaitForMoney(4321);

        // Other saves are never overwritten.
        string other = Path.Combine(_folder, "other saves");
        Directory.CreateDirectory(other);
        var otherGame = new Simulation.Game(Rules.Data);
        otherGame.State.Money = 99;
        new SaveStore(other).Save(otherGame);
        await ChangeSaveFolder(other, "Use these saves", 99, "save_folder_used");
        Check(File.Exists(Path.Combine(ChosenFolder, "savegame.json")), "the other saves stay where they are");
        await ChangeSaveFolder(ChosenFolder, "Use these saves", 4321);

        // Back to the standard folder and here again.
        await ChangeSaveFolder(StandardFolder, "Move the saves", 4321);
        Check(Garage.Settings.SaveFolder == "" && Directory.GetFiles(ChosenFolder, "savegame*").Length == 0, "the standard folder is in use again");
        await ChangeSaveFolder(ChosenFolder, "Move the saves", 4321);
    }

    private async Task ChangeSaveFolder(string folder, string button, double money, string? picture = null)
    {
        if (!Garage.IsPaused)
        {
            PressMenu();
        }

        Garage.Hud.Pause.Visible = false;

        // The window of Windows for choosing a folder cannot be tested.
        Garage.SaveFolder.TryChange(folder);
        if (picture != null)
        {
            await TakePicture(picture);
        }

        await Press(button);
        await WaitForMoney(money);
    }

    private async Task WaitForMoney(double money)
    {
        await WaitFor(() => Hub.Garage is { IsRebuilding: false, IsPaused: false } && Math.Abs(Rules.State.Money - money) < 1, $"the game with ${money} is loaded");
        await Wait(0.5);
    }

    private async Task RunGuest()
    {
        Rules.State.Money = 777;

        // The host tests its saves before.
        await WaitForOther("open", 90);
        PressMenu();
        await TakePicture("menu_solo");
        await PressMenuButton("Multiplayer");
        await TakePicture("notice");
        await Press("Back");
        Check(!Window.Visible && Garage.IsPaused, "without agreement it goes back to the menu");
        PressMenu();
        await OpenMultiplayer("Toni");
        Check(Window.HasText("Late night training") && Window.HasText("1 of 4"), "the lobby is in the list");
        await TakePicture("list");
        await Press("Join");
        Window.Fields[0].Text = "workshop";
        await TakePicture("password");
        await Press("Join");
        await WaitFor(() => Window.HasText("2 attempts left"), "a wrong password is refused");
        await TakePicture("wrong_password");
        await JoinWithPassword();
        Check(Rules.IsCopy && Rules.State.Money is > 49_000 and < 51_000, "the guest sees the game of the host");
        Check(Hub.Players.Count == 2 && Hub.Self!.Name == "Toni" && Hub.Players[0].Name == "Mika", "the guest knows all players");
        Check(Hub.Players[0].Color != Hub.Players[1].Color, "both have another colour");
        await TakePicture("joined");

        ulong start = Time.GetTicksMsec();
        Check(Rules.Buy(new PartId(PartKinds.Ram, 1, 0)), "the guest can buy");
        await WaitFor(() => Rules.State.Orders.Count == 1, "the order comes back to the guest");
        GD.Print($"Answer after {Time.GetTicksMsec() - start} ms");
        await WaitFor(() => Garage.Package.IsLying, "the package comes at the guest");
        await WaitForOther("package");
        Garage.Package.UseSecond();
        await WaitFor(() => Rules.State.Inventory.Count == 1, "the guest unpacks it");

        await WaitForOther("menu");
        PressMenu();
        await TakePicture("menu_guest");
        await PressMenuButton("Players");
        await TakePicture("players_guest");
        Check(Window.FindButton("Remove") == null, "a guest cannot remove anybody");
        await Press("Back");
        await PressMenuButton("Leave lobby");
        await WaitForSolo();
        Check(!Garage.IsPaused, "leaving leads into the own garage");

        await OpenMultiplayer(null);
        await Press("Join");
        await JoinWithPassword();
        await WaitFor(() => Rules.State.GarageLevel == 1 && !Garage.IsMoving && Garage.Room.Plan.Number == RoomPlan.GetRoomNumber(1), "the guest moves with the host");
        await Wait(1);
        await TakePicture("moved");
        Tell("moved");

        await WaitFor(() => Hub.Mode == OnlineMode.Solo && Hub.Garage != null && Window.HasText("The host has removed you"), "a removed guest is told so");
        await TakePicture("removed");
        await Press("Other lobbies");
        await WaitFor(() => Window.FindButton("Join") != null, "the list appears again");
        await Press("Join");
        await JoinWithPassword();
        Tell("back");

        await WaitFor(() => Hub.Mode == OnlineMode.Solo && Hub.Garage != null && Window.HasText("The lobby is closed"), "a guest hears that the lobby is closed");
        Check(Window.HasText("Mika has ended the game"), "with the name of the host");
        await TakePicture("closed");
        await Press("Continue");
        PressMenu();
        await WaitForSolo();

        // The list is already open when the lobby comes.
        await OpenMultiplayer(null);
        Check(Window.FindButton("Join") == null, "there is no lobby yet");
        await WaitFor(() => Window.FindButton("Join") != null, "a new lobby appears in the open list without a click");
        await WaitForOther("again");
        await Press("Join");
        await WaitFor(() => Hub.Mode == OnlineMode.Guest && Hub.Garage is { IsPaused: false }, "an open lobby needs no password");
        await Wait(1);
        Tell("crash");
        start = Time.GetTicksMsec();
        await WaitFor(() => Hub.Mode == OnlineMode.Solo && Hub.Garage != null && Window.HasText("Connection lost"), "the crash of the host is noticed");
        GD.Print($"Noticed after {(Time.GetTicksMsec() - start) / 1000.0:0.0} s");
        await TakePicture("lost");
        await Press("Join again");
        await WaitFor(() => Window.HasText("cannot be reached"), "joining again fails when the lobby is gone");
        await Press("Back");
        await WaitForSolo();
    }

    // ---------- steps ----------

    /// <param name="name">For the first time, null later.</param>
    private async Task OpenMultiplayer(string? name)
    {
        PressMenu();
        await PressMenuButton("Multiplayer");
        if (name != null)
        {
            await Press("Agree and continue");
            Window.Fields[0].Text = "x";
            await Press("Continue");
            Check(Window.HasText("at least 2 characters"), "a short name is refused");
            Window.Fields[0].Text = name;
            await TakePicture("username");
            await Press("Continue");
        }

        await WaitFor(() => Window.HasText("Playing as"), "the list of lobbies opens");
    }

    private async Task JoinWithPassword()
    {
        Window.Fields[0].Text = Password;
        await Press("Join");
        await WaitFor(() => Hub.Mode == OnlineMode.Guest && Hub.Garage is { IsPaused: false }, "the guest is in the lobby");
        await Wait(1);
    }

    private async Task WaitForSolo()
    {
        await WaitFor(() => Hub.Mode == OnlineMode.Solo && Hub.Garage != null, "the guest is back in the own garage");
        await Wait(1);
        Check(!Rules.IsCopy && Math.Abs(Rules.State.Money - 777) < 1, "the solo game of the guest is unchanged");
    }

    private void PressMenu() => Garage._Input(new InputEventKey { Keycode = Key.Escape, PhysicalKeycode = Key.Escape, Pressed = true });

    private async Task Press(string text)
    {
        Button? button = Window.FindButton(text);
        Check(button != null, $"button \"{text}\" is there");
        button?.EmitSignal(BaseButton.SignalName.Pressed);
        await Wait(0.15);
    }

    private async Task PressMenuButton(string text)
    {
        Button? button = Garage.Hud.Pause.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(other => other.IsVisibleInTree() && other.Text == text);
        Check(button != null, $"menu has \"{text}\"");
        button?.EmitSignal(BaseButton.SignalName.Pressed);
        await Wait(0.15);
    }

    private void Tell(string step) => File.WriteAllText(Path.Combine(_folder, $"{_role}_{step}"), "");

    private Task WaitForOther(string step, double longest = LongestWait) => WaitFor(() => File.Exists(Path.Combine(_folder, $"{(IsHost ? "guest" : "host")}_{step}")), $"the other game is at \"{step}\"", longest);

    private async Task WaitFor(Func<bool> isDone, string what, double longest = LongestWait)
    {
        ulong end = Time.GetTicksMsec() + (ulong)(longest * 1000);
        while (!isDone())
        {
            if (Time.GetTicksMsec() > end || File.Exists(Path.Combine(_folder, FailedFile)))
            {
                throw new TimeoutException(what);
            }

            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        Check(true, what);
    }

    private async Task Wait(double seconds) => await ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);

    private void Check(bool isRight, string what)
    {
        GD.Print($"{(isRight ? "ok  " : "FAIL")} {what}");
        _failureCount += isRight ? 0 : 1;
    }

    private async Task TakePicture(string name)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        GetViewport().GetTexture().GetImage().SavePng(Path.Combine(_folder, $"{_role}_{++_pictureCount:00}_{name}.png"));
    }
}
