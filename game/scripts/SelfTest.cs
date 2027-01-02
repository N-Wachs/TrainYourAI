using Godot;
using TrainYourAI.Game.Garage;
using TrainYourAI.Simulation;
using TrainYourAI.Simulation.Hardware;

namespace TrainYourAI.Game;

/// <summary>
/// Plays the most important way through the game with real key and mouse events and prints failures.
/// Start: --path game -- selftest [folder for pictures]
/// </summary>
public partial class SelfTest : Node
{
    /// <summary>Marks the events of the test. All real ones are ignored, so nobody disturbs it by accident.</summary>
    private const int TestDevice = 42;

    private static readonly PartId NewGpu = new(PartKinds.Gpu, 1, 0);

    private readonly GarageGame _game;
    private string? _pictureFolder;
    private int _pictureCount;
    private int _failureCount;

    /// <summary>The test itself starts again together with the garage.</summary>
    private static bool _wasRestarted;

    public SelfTest(GarageGame game)
    {
        _game = game;
    }

    public SelfTest() : this(null!)
    {
    }

    private Simulation.Game Rules => _game.Game;

    private Player Player => _game.Player;

    private Pc FirstPc => Rules.State.Pcs[0];

    public override async void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        string[] arguments = OS.GetCmdlineUserArgs();
        int folderIndex = Array.IndexOf(arguments, "selftest") + 1;
        _pictureFolder = folderIndex < arguments.Length ? arguments[folderIndex] : null;

        try
        {
            if (_wasRestarted)
            {
                await Wait(1);
                Check(Rules.State.Pcs.Count == 1 && !_game.IsPaused && Player.HasControl, "New game starts again from the beginning");
                await TakePicture("new_start");
            }
            else
            {
                await Run();
            }
        }
        catch (Exception exception)
        {
            Check(false, exception.ToString());
        }

        if (!_wasRestarted && _failureCount == 0)
        {
            _wasRestarted = true;
            await StartNewGame();
            return;
        }

        GD.Print(_failureCount == 0 ? "SELFTEST PASSED" : $"SELFTEST FAILED: {_failureCount}");
        GarageGame.StopSounds(_game);
        await Wait(0.2);
        GetTree().Quit(_failureCount == 0 ? 0 : 1);
    }

    public override void _Input(InputEvent inputEvent)
    {
        if (inputEvent.Device != TestDevice)
        {
            GetViewport().SetInputAsHandled();
        }
    }

    private async Task Run()
    {
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        await Wait(1.2);
        await MeasureFrames("one PC");
        await TestPowerAndMonitor();
        await TestDelivery();
        await TestInstalling();
        await TestFuse();
        await TestPause();
        await TestSecondPc();
        await TestFullGarage();
        await TestInterface();
        await TestJobs();
        TestSaving();
    }

    private async Task TestPowerAndMonitor()
    {
        await TakePicture("start");
        Check(Player.IsOnFloor(), "player stands on the floor");
        Check(!FirstPc.IsOn, "PC 1 is switched off at the start");

        await GoTo(0.05f, -2.35f, new Vector3(0, 1.05f, -3.15f));
        Check(Player.Target is ComputerStation, "monitor can be reached from the desk");
        await PressKey(Key.E);
        Check(!_game.MonitorView.IsActive, "monitor is dark while no PC is running");

        await GoTo(0.6f, -2.35f, GetPowerButton(0));
        Check(Player.Target is PowerButton, "power button is under the crosshair");
        await TakePicture("power_button");
        await PressKey(Key.E);
        Check(FirstPc.IsOn, "power button switches PC 1 on");
        await Wait(1);

        await GoTo(0.05f, -2.35f, new Vector3(0, 1.05f, -3.15f));
        await TakePicture("desk");
        await PressKey(Key.E);
        await Wait(0.9);
        Check(_game.MonitorView.IsSeated, "player sits at the PC");
        await TakePicture("seated");
        await Click(_game.MonitorView.GetWindowPosition(new Vector2(67, 121 + 88 * (int)InterfacePageId.Shop)), MouseButton.Left);
        Check(_game.Interface.CurrentPage == InterfacePageId.Shop, "mouse hits the interface on the 3D screen");
        await Wait(0.3);
        await TakePicture("shop");
        await Click(new Vector2(200, 200), MouseButton.Right);
        await Wait(0.9);
        Check(!_game.MonitorView.IsActive && Player.HasControl, "right click leaves the PC");
        await PressKey(Key.E);
        await Wait(0.2);
        await PressKey(Key.Escape);
        await Wait(0.9);
        Check(!_game.MonitorView.IsActive && !_game.IsPaused, "Esc turns back on the way to the monitor");
    }

    private async Task TestDelivery()
    {
        Rules.State.Money = 200;
        Check(Rules.Buy(NewGpu), "GPU is ordered");
        await PressKey(Key.Tab);
        await Wait(0.5);
        Check(_game.Hud.IsPhoneShown, "Tab shows the phone");
        await TakePicture("phone");
        await PressKey(Key.Tab);

        await GoTo(-0.75f, 0.9f, GaragePlaces.Package);
        Rules.Step(Rules.Data.Balance.DeliverySeconds);
        await Wait(1.45);
        await TakePicture("package_comes");
        await Wait(2);
        await GoTo(-0.75f, 1.75f, GaragePlaces.Package + Vector3.Up * 0.12f);
        Check(Player.Target == _game.Package && _game.Package.IsLying, "package lies at the hatch");
        await TakePicture("package");
        await PressKey(Key.E);
        Check(_game.Package.IsCarried, "package is in the hands");
        await HoldKey(Key.S, 0.5);
        await TakePicture("carrying");

        await PressKey(Key.F);
        await Wait(0.5);
        Check(_game.Package.IsLying, "package can be put down");
        Player.LookAtPoint(_game.Package.GlobalPosition + Vector3.Up * 0.1f);
        await Wait(0.15);
        await PressKey(Key.E);
        Check(_game.Package.IsCarried, "package can be picked up again");
    }

    private async Task TestInstalling()
    {
        await GoTo(0.5f, -2.35f, GaragePlaces.GetPc(0).Origin + new Vector3(0, 0.15f, 0));
        await TakePicture("package_at_pc");
        await PressKey(Key.E);
        Check(Rules.State.Inventory.Contains(NewGpu) && Rules.State.Package.Count == 0, "package is unpacked at the PC");
        await Wait(0.45);
        await TakePicture("opening");
        await Wait(1);
        InstallView view = _game.InstallView;
        Check(view.IsReady && !FirstPc.IsOn, "PC 1 is switched off and open");
        await TakePicture("open_pc");

        PartId oldGpu = FirstPc.Gpus[0]!;
        await MoveMouse(view.FindOnWindow("gpu0")!.Value);
        await Wait(0.2);
        await TakePicture("hover");
        await Click(view.FindOnWindow("gpu0")!.Value, MouseButton.Left);
        Check(FirstPc.Gpus[0] == null && Rules.State.Inventory.Contains(oldGpu), "click takes the old GPU out");
        await Wait(0.65);
        await TakePicture("taking_out");
        await Wait(0.8);

        await Click(view.FindOnWindow("cpu")!.Value, MouseButton.Left);
        Check(FirstPc.Parts.ContainsKey(PartKinds.Cpu), "the CPU stays while the cooler is on it");
        if (!FirstPc.Parts.ContainsKey(PartKinds.Cooler))
        {
            // The click went to the cooler above the CPU: put it back.
            await InstallByClick(FindSpare(PartKinds.Cooler), "cooler");
        }

        await Click(view.FindCard(NewGpu)!.Value, MouseButton.Left);
        await Wait(0.3);
        Check(view.Chosen == NewGpu, "card is chosen");
        await TakePicture("place_glows");
        await Click(view.FindOnWindow("gpu0")!.Value, MouseButton.Left);
        Check(FirstPc.Gpus[0] == NewGpu, "click on the glowing place installs the new GPU");
        await Wait(0.75);
        await TakePicture("installing");
        await Wait(1.2);
        await TakePicture("installed");

        // The same once more by dragging, the old card replaces the new one and back.
        await Drag(view.FindCard(oldGpu)!.Value, view.FindOnWindow("gpu0")!.Value);
        Check(FirstPc.Gpus[0] == oldGpu, "dragging a card replaces the GPU");
        await Wait(2.6);
        await Drag(view.FindCard(NewGpu)!.Value, view.FindOnWindow("gpu0")!.Value);
        Check(FirstPc.Gpus[0] == NewGpu, "dragging back works as well");
        await Wait(2.6);

        await PressKey(Key.F);
        await Wait(1.3);
        Check(!view.IsActive && Player.HasControl && FirstPc.IsOn, "F closes the PC and switches it on");
        await TakePicture("running_again");

        Player.LookAtPoint(GaragePlaces.GetPc(0).Origin + new Vector3(0, 0.12f, 0));
        await Wait(0.15);
        await PressKey(Key.E);
        Check(!view.IsActive && FirstPc.IsOn, "a running PC asks before it is opened");
        await PressKey(Key.E);
        await Wait(0.3);
        Check(view.IsActive && !FirstPc.IsOn, "pressing again opens it");
        await PressKey(Key.Escape);
        await Wait(1.1);
        Check(!view.IsActive && Player.HasControl && !_game.IsPaused, "Esc closes it, also on the way");
        await PressKey(Key.F);
        Check(FirstPc.IsOn, "F in front of the PC switches it on");
    }

    private async Task TestFuse()
    {
        // A thirsty GPU is too much for the old fuse.
        FirstPc.Gpus[0] = new PartId(PartKinds.Gpu, 9, 1);
        await Wait(0.8);
        Check(Rules.State.IsFuseTripped && Rules.RunningPcs.Count == 0, "too many watts trip the fuse");
        await TakePicture("fuse_tripped");
        FirstPc.Gpus[0] = NewGpu;
        await GoTo(2.1f, 2.2f, GaragePlaces.FuseBox);
        Check(Player.Target is FuseBox, "fuse box can be reached");
        await TakePicture("fuse_box");
        await PressKey(Key.E);
        await Wait(0.4);
        Check(!Rules.State.IsFuseTripped && Rules.RunningPcs.Count == 1, "the switch brings the power back");
        await TakePicture("power_back");
    }

    private async Task TestPause()
    {
        await PressKey(Key.Escape);
        await Wait(0.2);
        Check(_game.IsPaused, "Esc pauses in the garage");
        await TakePicture("pause");
        double seconds = Rules.State.PlaySeconds;
        await Wait(0.3);
        Check(Rules.State.PlaySeconds == seconds, "nothing happens while paused");
        await Click(_game.Hud.Pause.FindButton("Settings")!.Value, MouseButton.Left);
        await Wait(0.2);
        await TakePicture("settings");
        await PressKey(Key.Escape);
        Check(_game.IsPaused, "Esc goes back to the menu first");
        await Click(_game.Hud.Pause.FindButton("What's new")!.Value, MouseButton.Left);
        await Wait(0.2);
        Check(_game.Hud.Pause.FindButton("Back") != null, "the pause menu shows the update log");
        await TakePicture("whats_new");
        await PressKey(Key.Escape);
        await Click(_game.Hud.Pause.FindButton("New game")!.Value, MouseButton.Left);
        await Wait(0.2);
        await TakePicture("new_game");
        await Click(_game.Hud.Pause.FindButton("Keep playing")!.Value, MouseButton.Left);
        await Click(_game.Hud.Pause.FindButton("Continue")!.Value, MouseButton.Left);
        Check(!_game.IsPaused, "Continue goes on");
    }

    /// <summary>Builds a complete second PC from its 8 parts.</summary>
    private async Task TestSecondPc()
    {
        Rules.State.BestParameters = 2e10;
        Rules.State.Money = 1e9;
        Rules.State.FuseLevel = 2;
        Check(Rules.BuyPlace(), "place for PC 2 is bought");
        await Wait(0.3);
        await GoTo(-1.55f, -1.5f, GaragePlaces.GetPc(1).Origin);
        await TakePicture("empty_place");
        PartId[] parts =
        [
            new(PartKinds.Case, 1, 1), new(PartKinds.Board, 3, 1), new(PartKinds.Cpu, 3, 1), new(PartKinds.Cooler, 2, 1),
            new(PartKinds.Ram, 5, 1), new(PartKinds.Ssd, 4, 1), new(PartKinds.Psu, 3, 1), new(PartKinds.Gpu, 8, 1),
        ];
        Rules.State.Inventory.AddRange(parts);
        Rules.State.Inventory.Add(new PartId(PartKinds.Gpu, 5, 2));
        Rules.State.Inventory.Add(new PartId(PartKinds.Gpu, 9, 0));
        await Wait(0.2);
        Check(Player.Target is PcBody, "the empty place can be used");
        await PressKey(Key.E);
        await Wait(1.3);
        InstallView view = _game.InstallView;
        Check(view.IsReady, "building starts at the empty place");
        await TakePicture("build_start");
        Pc pc = Rules.State.Pcs[1];
        foreach (PartId part in parts)
        {
            await InstallByClick(part, PartView.GetKey(part.Kind));
            if (part.Kind is PartKinds.Case or PartKinds.Board or PartKinds.Cooler or PartKinds.Psu)
            {
                await TakePicture("build_" + part.Kind);
            }
        }

        Check(pc.IsComplete, "PC 2 is complete");
        await InstallByClick(new PartId(PartKinds.Gpu, 5, 2), "gpu1");
        await InstallByClick(new PartId(PartKinds.Gpu, 9, 0), "gpu2");
        await MoveMouse(new Vector2(800, 30));
        await Wait(0.6);
        await TakePicture("build_done");
        await PressKey(Key.F);
        await Wait(2.5);
        Check(pc.IsOn && !view.IsActive, "PC 2 runs");
        await TakePicture("two_pcs");
        await GoTo(1.2f, 1.8f, new Vector3(-0.9f, 1.1f, -3));
        await TakePicture("overview");
    }

    /// <summary>Both moves, four PCs, two servers, the electric screwdriver and the moment of a new stage.</summary>
    private async Task TestFullGarage()
    {
        Rules.State.BestParameters = 1e12;
        Rules.State.Money = 1e12;
        Rules.State.FuseLevel = 14;
        Rules.State.CoolingLevel = 14;
        Rules.State.Inventory.Clear();
        await Move(2);
        Check(Rules.BuyPlace() && Rules.BuyPlace() && !Rules.BuyPlace(), "garage 2 has places for four PCs");
        BuildPc(Rules.State.Pcs[2]);
        foreach (string kind in PartKinds.All)
        {
            Rules.State.Inventory.Add(new PartId(kind, kind == PartKinds.Case ? 2 : 3, 0));
        }

        await Wait(0.6);
        await GoToPc(3);
        await TakePicture("garage_2_place");
        await PressKey(Key.E);
        await Wait(1.3);
        Check(_game.InstallView.IsReady && _game.InstallView.HasScrewdriver, "the fourth PC can be built with the electric screwdriver");
        await HoldKey(Key.R, 3.2);
        Check(Rules.State.Pcs[3].IsComplete, "holding R installs everything");
        await Wait(2);
        await TakePicture("screwdriver");
        await PressKey(Key.F);
        await Wait(3.5);
        Check(Rules.RunningPcs.Count == 4, "all four PCs run");

        await Move(3);
        Check(Rules.RunningPcs.Count == 4 && Rules.State.Pcs.Count == 5, "the PCs keep running while moving, an empty rack is there");
        await TestServer();
        await Move(4);
        Pc second = Rules.State.Pcs[5];
        second.Parts[PartKinds.Psu] = new PartId(PartKinds.Psu, 8, 1, PartForms.Server);
        second.Parts[PartKinds.Network] = new PartId(PartKinds.Network, 3, 1, PartForms.Server);
        for (int bay = 0; bay < Pc.BayCount; bay++)
        {
            second.Bays[bay] = new PartId(bay == 4 ? PartKinds.Ram : PartKinds.Gpu, 5, bay % 2, PartForms.Server);
        }

        Check(Rules.SwitchPc(second, true), "server 2 can be switched on");
        await Wait(1);
        Check(Rules.RunningPcs.Count == 6, "four PCs and two servers run");
        Vector3 rack = GaragePlaces.GetRack(0).Origin;
        await GoTo(rack.X, rack.Z + 2.6f, rack + new Vector3(0.45f, 1.1f, 0));
        await TakePicture("two_servers");
        await MeasureFrames("four PCs and two servers, close to the racks");
        await GoTo(0, 1.5f, rack + new Vector3(-2, 1, 0));
        await TakePicture("full_garage");
        await MeasureFrames("four PCs and two servers");

        Rules.State.BestParameters = 1e6;
        Rules.State.FinishedModel = new Simulation.Training.AiModel { Name = "General 1", Parameters = 2.5e12, Quality = 0.8, Mix = new() { [Rules.State.DatasetIds[0]] = 1 } };
        Rules.KeepModel();
        Player.LookAtPoint(GaragePlaces.Monitor.Origin);
        await Wait(1.45);
        Check(_game.Hud.LastToast == "Your AI reached a new stage", "a new stage is announced");
        await TakePicture("new_stage");
        await Wait(2);
        Vector3 board = GarageRoom.LedBoardPlace.Origin;
        await GoTo(board.X, board.Z + 2, board);
        await TakePicture("led_board");
        Check(_game.Board.Text == "2.5T", "the board shows the biggest model");
    }

    /// <summary>Sliders, tips and answers with the mouse on the 3D screen.</summary>
    private async Task TestInterface()
    {
        PcInterface screen = _game.Interface;
        Rules.State.Models.Clear();
        screen.OpenPage(InterfacePageId.Training);
        await GoToMonitor();
        await PressKey(Key.E);
        await Wait(1.2);
        UiSlider slider = FindOnScreen<UiSlider>().First(other => !other.IsLocked);
        Rect2 box = GetBoxOnScreen(slider);
        double before = slider.Value;
        Vector2 knob = new(box.Position.X + slider.KnobSize / 2 + (box.Size.X - slider.KnobSize) * (float)before, box.GetCenter().Y);
        Vector2 goal = new(box.Position.X + box.Size.X * (before > 0.5 ? 0.2f : 0.8f), knob.Y);
        await Drag(ToWindow(knob), ToWindow(goal));
        double wanted = (goal.X - box.Position.X - slider.KnobSize / 2) / (box.Size.X - slider.KnobSize);
        Check(Math.Abs(slider.Value - wanted) < 0.03, $"slider follows the mouse, {slider.Value:0.00} instead of {wanted:0.00}");

        await MoveMouse(ToWindow(GetBoxOnScreen(FindOnScreen<TipLabel>().First()).GetCenter()));
        await Wait(0.3);
        Check(screen.FindChildren("*", "", true, false).OfType<TipBox>().Any(tip => tip.GetChild<Control>(0).Visible), "tip appears below the mouse");
        await TakePicture("tip");

        string coding = Rules.Data.Balance.Datasets.First(set => set.Kind == "code").Id;
        string general = Rules.Data.Balance.Datasets.Last(set => set.Kind == "general").Id;
        Rules.State.DatasetIds.AddRange([coding, general]);
        Rules.State.Models.Clear();
        var mix = new Dictionary<string, double> { [general] = 0.5, [coding] = 0.5 };
        double size = 0.8 * new[] { 1e9, Rules.GetDataLimit(mix), Rules.GetMemoryLimit(), Rules.StorageFree }.Min();
        Check(Rules.StartTraining(size, mix, Rules.State.Tokenizers[0]), "coding model starts");
        await Wait(0.4);
        foreach (string focus in new[] { "syntax", "facts" })
        {
            Rules.State.Run!.FocusId = null;
            Rules.State.Run.Task = null;
            string wantedFocus = Rules.GetFocuses(Rules.State.Run).Any(other => other.Id == focus) ? focus : Rules.GetFocuses(Rules.State.Run)[^1].Id;
            for (int attempt = 0; attempt < 40 && Rules.CurrentTask?.Type != Simulation.Training.TaskType.PickBest; attempt++)
            {
                Rules.State.Run.FocusId = null;
                Rules.State.Run.Task = null;
                Rules.ChooseFocus(wantedFocus);
                Rules.SendPrompt(0);
            }

            await Wait(1);
            await TakePicture("writing_" + wantedFocus);
            Rules.CurrentTask!.WrittenTokens = 1e6;
            await Wait(0.8);
            await MoveMouse(ToWindow(GetBoxOnScreen(FindOnScreen<AnswerCard>().First()).GetCenter()));
            await Wait(0.2);
            await TakePicture("answers_" + wantedFocus);
            int ratings = Rules.State.Run.RatingCount;
            await Click(ToWindow(GetBoxOnScreen(FindOnScreen<AnswerCard>().First()).GetCenter()), MouseButton.Left);
            await Wait(0.4);
            Check(Rules.State.Run.RatingCount == ratings + 1, $"click on an answer rates it ({wantedFocus})");
            await Wait(1);
        }

        await PressKey(Key.Escape);
        await Wait(0.9);
        Check(!_game.MonitorView.IsActive, "Esc leaves the monitor");
        Rules.FinishTraining();
        Rules.DiscardFinishedModel();
    }

    /// <summary>Moves into the next garage and waits until the picture is back.</summary>
    private async Task Move(int level)
    {
        Check(Rules.BuyGarage(), $"garage {level} is bought");
        await Wait(0.3);
        Check(_game.IsMoving, "the picture fades out for the move");
        for (int step = 0; step < 100 && _game.IsMoving; step++)
        {
            await Wait(0.1);
        }

        await Wait(0.5);
        Check(!_game.IsMoving && Player.IsOnFloor() && Player.HasControl, $"player stands in garage {level}");
        await TakePicture($"garage_{level}");
    }

    private void BuildPc(Pc pc)
    {
        foreach (string kind in PartKinds.All.Where(kind => kind != PartKinds.Gpu))
        {
            pc.Parts[kind] = new PartId(kind, kind == PartKinds.Case ? 2 : 3, 1);
        }

        for (int slot = 0; slot < Rules.CountGpuSlots(pc); slot++)
        {
            pc.Gpus[slot] = new PartId(PartKinds.Gpu, 7, slot % 3);
        }

        pc.IsOn = true;
    }

    /// <summary>Fills the first rack by clicks, takes one module out again and switches it on.</summary>
    private async Task TestServer()
    {
        PartId gpu = new(PartKinds.Gpu, 4, 0, PartForms.Server);
        PartId ram = new(PartKinds.Ram, 4, 1, PartForms.Server);
        PartId power = new(PartKinds.Psu, 8, 0, PartForms.Server);
        PartId network = new(PartKinds.Network, 2, 1, PartForms.Server);
        Rules.State.Inventory.Clear();
        Rules.State.Inventory.AddRange([gpu, ram, power, network]);
        Vector3 rack = GaragePlaces.GetRack(0).Origin;
        await GoTo(rack.X, rack.Z + 1.5f, rack + Vector3.Up);
        await TakePicture("empty_rack");
        Check(Player.Target is PcBody, "the rack can be reached");
        await PressKey(Key.E);
        await Wait(1.3);
        InstallView view = _game.InstallView;
        Check(view.IsReady, "the rack can be built");
        await InstallByClick(gpu, "bay0");
        await InstallByClick(ram, "bay2");
        await TakePicture("rack_modules");
        await InstallByClick(power, "psu");
        await InstallByClick(network, "network");
        Pc server = Rules.State.Pcs[4];
        Check(server.IsComplete, "server 1 is complete");
        await Click(view.FindOnWindow("bay2")!.Value, MouseButton.Left);
        Check(server.Bays[2] == null && Rules.State.Inventory.Contains(ram), "click takes a module out");
        await Wait(1.7);
        await InstallByClick(ram, "bay2");
        await PressKey(Key.F);
        await Wait(2.5);
        Check(server.IsOn && !view.IsActive, "server 1 runs");
        await TakePicture("server_running");
    }

    /// <summary>Training on a server, RSI with chosen focuses and a token search at the same time.</summary>
    private async Task TestJobs()
    {
        var helper = new Simulation.Training.AiModel
        {
            Id = 9001, Name = "General 7", Kind = "general", Parameters = 1e6, Quality = 0.8, Mix = new() { [Rules.State.DatasetIds[0]] = 1 },
            LayerSensitivity = [.. Enumerable.Repeat(1.0, Simulation.Game.LayerCount)], LayerBits = [.. Enumerable.Repeat(16, Simulation.Game.LayerCount)],
        };
        Rules.State.Models.Add(helper);
        List<Pc> pcs = Rules.State.Pcs;
        Simulation.Language.Tokenizer tokenizer = Rules.State.Tokenizers[0];
        var mix = new Dictionary<string, double> { [Rules.State.DatasetIds[^1]] = 1 };
        Check(Rules.StartTraining(1e7, mix, tokenizer, pcs[4]), $"server 1 trains {Rules.GetStartProblem(1e7, mix, pcs[4])}");
        string focus = Rules.GetFocuses(Rules.State.Run!)[0].Id;
        Check(Rules.StartRsi(helper, pcs[2], [focus]), "PC 3 does RSI");
        Check(Rules.StartTokenSearch(helper, pcs[1]), "PC 2 searches for tokens");
        int tokens = tokenizer.Tokens.Count;
        await GoToPc(1);
        await TakePicture("line_token_search");
        for (int step = 0; step < 1800; step++)
        {
            Rules.Step(0.1);
        }

        Check(Rules.State.Run!.RatingCount > 0 && Rules.State.Run.Skills.Keys.Single() == focus, "RSI only practises the chosen focus");
        Check(tokenizer.Tokens.Count > tokens, "the model finds tokens");
        await GoToMonitor();
        _game.Interface.OpenMachine(pcs[2]);
        await PressKey(Key.E);
        await Wait(1.2);
        foreach (InterfacePageId page in Enum.GetValues<InterfacePageId>())
        {
            await Click(ToWindow(new Vector2(67, 121 + 88 * (int)page)), MouseButton.Left);
            await Wait(1);
            Check(_game.Interface.CurrentPage == page, $"page {page} opens by click");
            await TakePicture("page_" + page);
        }

        _game.Interface.OpenMachine(pcs[1]);
        await Wait(1);
        await TakePicture("page_Machines_search");
        Rules.StopJob(pcs[1]);
        tokenizer.Tokens.RemoveRange(0, tokenizer.Tokens.Count / 2);
        await Wait(1);
        Check(Rules.StartTokenOptimize(pcs[1]), $"PC 2 optimizes {Rules.GetTokenOptimizeProblem(pcs[1])}");
        for (int step = 0; step < 100 && pcs[1].Job.Found == 0; step++)
        {
            Rules.Step(5);
            await Wait(0.03);
        }

        Check(pcs[1].Job.SpeedGains.Count > 0, "the gain of the optimizer is known");
        await Wait(1);
        await TakePicture("page_Machines_optimize");
        Rules.StopJob(pcs[1]);
        await TestContractOffers(helper);
        await TestShopOffers();
        await TestResultOnlyInTraining();

        await PressKey(Key.Escape);
        await Wait(0.9);
        Rules.StopJob(pcs[2]);
        Rules.StopJob(pcs[1]);
        Check(Rules.IsFree(pcs[2]) && Rules.IsFree(pcs[1]), "both jobs can be stopped");
    }

    private async Task TestContractOffers(Simulation.Training.AiModel model)
    {
        bool wasReleased = model.WasReleased;
        model.WasReleased = true;
        Rules.State.Contracts.Clear();
        Rules.State.Contracts.Add(new HostingContract { Id = 9101, Company = "Vektor Logistics", Task = "Parcel questions", ModelId = model.Id, Duration = 300, Payout = 5400, ExpiresIn = 500, MinTokensPerSecond = 1 });
        Rules.State.Contracts.Add(new HostingContract { Id = 9102, Company = "Hafenbote", Task = "Summaries of the news", ModelId = model.Id, Duration = 600, Payout = 61.5, ExpiresIn = 500, MinTokensPerSecond = 1 });
        await Wait(0.5);
        string tab = JobChoice.GetPlaceName(MachineJobType.Contract);
        await Click(ToWindow(GetBoxOnScreen(FindOnScreen<UiButton>().First(button => button.PlaceName == tab)).GetCenter()), MouseButton.Left);
        await Wait(1);
        Check(FindOnScreen<Label>().Any(label => label.Text == "$1,080 /min"), "a contract offer shows the money per minute");
        await TakePicture("page_Machines_contracts");
        _game.Interface.OpenContracts();
        await Wait(1);
        await TakePicture("page_Market_contracts");
        Rules.State.Contracts.Clear();
        model.WasReleased = wasReleased;
    }

    /// <summary>One PC is a tier behind: its next GPU is offered, also while a better PC is chosen.</summary>
    private async Task TestShopOffers()
    {
        GameState state = Rules.State;
        (double best, int fuse) = (state.BestParameters, state.FuseLevel);
        List<Pc> pcs = state.Pcs.FindAll(pc => !pc.IsServer);
        PartId?[][] before = [.. pcs.Select(pc => pc.Gpus.ToArray())];
        state.BestParameters = Rules.GetUnlockSize(new PartId(PartKinds.Gpu, 16, 0)) * 1.001;
        state.FuseLevel = 60;
        for (int index = 0; index < pcs.Count; index++)
        {
            for (int slot = 0; slot < Rules.CountGpuSlots(pcs[index]); slot++)
            {
                pcs[index].Gpus[slot] = new PartId(PartKinds.Gpu, index == 1 ? 12 : 13, 0);
            }
        }

        _game.Interface.OpenShop(PartKinds.Gpu, pcs[0]);
        await Wait(1);
        string wanted = Rules.Parts.Get(new PartId(PartKinds.Gpu, 13, 0)).Name;
        Check(FindOnScreen<Label>().Any(label => label.Text == wanted), "the shop offers the next GPU of a PC that is not chosen");
        Check(FindOnScreen<Label>().Any(label => label.Text.Contains("PC 2", StringComparison.Ordinal) && label.Text != "PC 2"), "the shop tells which PC needs it");
        await TakePicture("page_Shop_next_tier");
        for (int index = 0; index < pcs.Count; index++)
        {
            for (int slot = 0; slot < before[index].Length; slot++)
            {
                pcs[index].Gpus[slot] = before[index][slot];
            }
        }

        (state.BestParameters, state.FuseLevel) = (best, fuse);
    }

    private async Task TestResultOnlyInTraining()
    {
        Rules.State.FinishedModel = new Simulation.Training.AiModel { Id = 9201, Name = "General 8", Parameters = 1e6, Quality = 0.8, Mix = new() { [Rules.State.DatasetIds[0]] = 1 } };
        await Wait(0.5);
        Check(!FindOnScreen<ResultDialog>().Any(), "the result of a training does not open on other pages");
        await TakePicture("result_other_page");
        _game.Interface.OpenPage(InterfacePageId.Training);
        await Wait(1);
        Check(FindOnScreen<ResultDialog>().Any(), "the result of a training opens on the training page");
        await TakePicture("result_training_page");
        await Click(ToWindow(new Vector2(67, 121 + 88 * (int)InterfacePageId.Machines)), MouseButton.Left);
        await Wait(0.5);
        Check(_game.Interface.CurrentPage == InterfacePageId.Machines, "the dock works while the result is open");
        Rules.DiscardFinishedModel();
    }

    private IEnumerable<T> FindOnScreen<T>() where T : Control =>
        _game.Interface.FindChildren("*", "", true, false).OfType<T>().Where(control => control.IsVisibleInTree());

    /// <summary>In the coordinates of the interface.</summary>
    private Rect2 GetBoxOnScreen(Control control) => _game.Interface.GetGlobalTransform().AffineInverse() * control.GetGlobalRect();

    private Vector2 ToWindow(Vector2 interfacePosition) => _game.MonitorView.GetWindowPosition(interfacePosition);

    private async Task MeasureFrames(string title)
    {
        ulong start = Time.GetTicksUsec();
        int frames = Engine.GetFramesDrawn();
        await Wait(2);
        double milliseconds = (Time.GetTicksUsec() - start) / 1000.0 / Math.Max(1, Engine.GetFramesDrawn() - frames);
        GD.Print($"       {milliseconds:0.0} ms per frame at {GetWindow().Size} with {title}, {Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame) / 1e6:0.0} M triangles");
    }

    private async Task StartNewGame()
    {
        await PressKey(Key.Escape);
        await Wait(0.2);
        await Click(_game.Hud.Pause.FindButton("New game")!.Value, MouseButton.Left);
        await Wait(0.1);
        await Click(_game.Hud.Pause.FindButton("Start new game")!.Value, MouseButton.Left);
    }

    private void TestSaving()
    {
        Check(_game.Save(), "saving works");
        GameState before = Rules.State;
        Simulation.Game loaded = _game.Store.LoadOrCreate(Rules.Data);
        Check(loaded.State.Money == before.Money && loaded.State.Pcs.Count == before.Pcs.Count
            && loaded.State.Pcs[1].Gpus[0] == before.Pcs[1].Gpus[0], "loading brings everything back");

        _game.Save();
        using (new FileStream(_game.Store.SavePath, FileMode.Open, System.IO.FileAccess.Read, FileShare.None))
        {
            _game.Store.LoadOrCreate(Rules.Data);
            Check(_game.Store.IsLocked, "a locked save game is noticed");
        }

        loaded = _game.Store.LoadOrCreate(Rules.Data);
        Check(!_game.Store.IsLocked && loaded.State.Money == before.Money, "and is still there afterwards");

        File.WriteAllText(_game.Store.SavePath, "{ broken");
        loaded = _game.Store.LoadOrCreate(Rules.Data);
        Check(loaded.State.Pcs.Count == before.Pcs.Count, "a broken save game is replaced by the backup");
        _game.Store.Delete();
        File.WriteAllText(_game.Store.SavePath, "{ broken");
        loaded = _game.Store.LoadOrCreate(Rules.Data);
        Check(loaded.State.Pcs.Count == 1 && loaded.State.Money == Rules.Data.Balance.StartMoney, "without a backup a new game starts");
        foreach (string file in Directory.GetFiles(Path.GetDirectoryName(_game.Store.SavePath)!, "*.broken_*"))
        {
            File.Delete(file);
        }
    }

    // ---------- helpers ----------

    private PartId FindSpare(string kind) => Rules.State.Inventory.First(part => part.Kind == kind);

    private async Task InstallByClick(PartId part, string key)
    {
        InstallView view = _game.InstallView;
        if (view.FindCard(part) is not { } card)
        {
            Check(false, $"card of {part} exists");
            return;
        }

        await Click(card, MouseButton.Left);
        await Wait(0.15);
        if (view.FindOnWindow(key) is not { } place)
        {
            Check(false, $"place {key} glows");
            return;
        }

        int count = Rules.State.Inventory.Count(other => other == part);
        await Click(place, MouseButton.Left);
        Check(Rules.State.Inventory.Count(other => other == part) < count, $"{Rules.Parts.Get(part).Name} installed by click");
        await Wait(1.7);
    }

    private Vector3 GetPowerButton(int index) => _game.PcViews[index].FindChildren("*", "", true, false).OfType<PowerButton>().First().GlobalPosition;

    /// <summary>Puts the player somewhere, the way there is not part of the test.</summary>
    private async Task GoTo(float x, float z, Vector3 lookAt)
    {
        Player.GlobalPosition = new Vector3(x, 0.02f, z);
        Player.Velocity = Vector3.Zero;
        Player.ResetPhysicsInterpolation();
        await Wait(0.1);
        Player.LookAtPoint(lookAt);
        await Wait(0.2);
    }

    private async Task GoToMonitor()
    {
        Transform3D monitor = GaragePlaces.Monitor;
        Vector3 place = monitor.Origin + monitor.Basis.Z * 0.8f;
        await GoTo(place.X, place.Z, monitor.Origin + Vector3.Up * 0.3f);
    }

    /// <summary>In front of the open side of a PC.</summary>
    private async Task GoToPc(int index)
    {
        Transform3D pc = GaragePlaces.GetPc(index);
        Vector3 place = pc.Origin + pc.Basis.Rotated(Vector3.Up, GaragePlaces.GetOpenYaw(index)) * Vector3.Left * 1.1f;
        await GoTo(place.X, place.Z, pc.Origin + Vector3.Up * 0.12f);
    }

    private void Check(bool isFine, string description)
    {
        GD.Print($"{(isFine ? "ok    " : "FAILED")} {description}");
        if (!isFine)
        {
            _failureCount++;
        }
    }

    private async Task Wait(double seconds)
    {
        await ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);
    }

    private async Task HoldKey(Key key, double seconds)
    {
        SendKey(key, true);
        await Wait(seconds);
        SendKey(key, false);
        await Wait(0.2);
    }

    private async Task PressKey(Key key)
    {
        SendKey(key, true);
        SendKey(key, false);
        await Wait(0.08);
    }

    private static void SendKey(Key key, bool isPressed)
    {
        Input.ParseInputEvent(new InputEventKey { Device = TestDevice, PhysicalKeycode = key, Keycode = key, Pressed = isPressed });
    }

    private async Task Drag(Vector2 from, Vector2 to)
    {
        await MoveMouse(from);
        SendButton(from, MouseButton.Left, true);
        await Wait(0.05);
        for (int step = 1; step <= 8; step++)
        {
            await MoveMouse(from.Lerp(to, step / 8f), MouseButtonMask.Left);
        }

        await TakePicture("dragging");
        SendButton(to, MouseButton.Left, false);
        await Wait(0.08);
    }

    private async Task MoveMouse(Vector2 position, MouseButtonMask mask = 0)
    {
        Vector2 windowPosition = GetViewport().GetScreenTransform() * position;
        Input.ParseInputEvent(new InputEventMouseMotion
        {
            Device = TestDevice,
            Position = windowPosition,
            GlobalPosition = windowPosition,
            ButtonMask = mask,
        });
        await Wait(0.04);
    }

    private async Task Click(Vector2 position, MouseButton button)
    {
        await MoveMouse(position);
        SendButton(position, button, true);
        await Wait(0.05);
        SendButton(position, button, false);
        await Wait(0.05);
    }

    /// <summary>The position is in the coordinates of the root viewport, the event needs those of the window.</summary>
    private void SendButton(Vector2 position, MouseButton button, bool isPressed)
    {
        Vector2 windowPosition = GetViewport().GetScreenTransform() * position;
        Input.ParseInputEvent(new InputEventMouseButton
        {
            Device = TestDevice,
            ButtonIndex = button,
            Pressed = isPressed,
            Position = windowPosition,
            GlobalPosition = windowPosition,
        });
    }

    private async Task TakePicture(string name)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        if (_pictureFolder != null)
        {
            GetViewport().GetTexture().GetImage().SavePng($"{_pictureFolder}/{++_pictureCount:00}_{name}.png");
        }
    }
}
