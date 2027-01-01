using Godot;
using TrainYourAI.Game.Garage;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Online;
using TrainYourAI.Simulation.Training;

namespace TrainYourAI.Game.Online;

/// <summary>Four games in one garage: figures, outlines, package, open machines, cursors and the shared sorting.</summary>
public partial class OnlineTest
{
    private const string PartyRole = "party";

    private static readonly string[] PartyNames = ["Mika", "Toni", "Kim", "Pat"];

    private int Number => int.Parse(_role[PartyRole.Length..]);

    private static PlayersInRoom Players => Garage.Players;

    private async Task RunParty()
    {
        if (Number > 0)
        {
            // One after the other, so the order is known.
            await WaitFor(() => File.Exists(GetStep(Number - 1, "in")), "it is this player's turn");
        }

        await OpenMultiplayer(PartyNames[Number]);
        if (Number == 0)
        {
            await Press("Create lobby");
            await Press("Create lobby");
            await WaitFor(() => Hub.Mode == OnlineMode.Host && Hub.Garage is { IsPaused: false }, "the lobby is open");
            await Wait(1);
            Rules.State.Money = 50_000;
            if (!Rules.State.Pcs[0].IsOn)
            {
                Check(Rules.SwitchPc(Rules.State.Pcs[0], true), "the PC runs");
            }
        }
        else
        {
            await Press("Join");
            await WaitFor(() => Hub.Mode == OnlineMode.Guest && Hub.Garage is { IsPaused: false }, "the guest is in the lobby");
        }

        Tell("in");
        await WaitFor(() => Hub.Players.Count == 4, "four players are here");
        await TestFigures();
        await TestPackage();
        await TestOpenMachine();
        await TestCursors();
        await TestPlan();
        await TestSorting();
        await MeetAt("end");
        await Wait(Number == 0 ? 2 : 0);
    }

    /// <summary>All look at the PC, so it gets a ring for each.</summary>
    private async Task TestFigures()
    {
        Transform3D pc = GaragePlaces.GetPc(0);
        Vector3 front = pc.Basis.Rotated(Vector3.Up, GaragePlaces.GetOpenYaw(0)) * Vector3.Left;
        Vector3 side = front.Cross(Vector3.Up);
        Vector3 place = pc.Origin + front * (Number == 0 ? 2.1f : 1.25f) + side * (Number - 2) * 0.75f * (Number == 0 ? 0 : 1);
        Stand(place, pc.Origin + Vector3.Up * 0.15f);
        await Wait(1);
        await MeetAt("figures");
        await WaitFor(() => Players.Beans.Count == 3, "the three others have a figure");
        if (Number != 0)
        {
            Check(Garage.Player.Target is PcBody, "the PC is under the crosshair");
        }

        foreach (Bean bean in Players.Beans.Where(bean => bean.Player.Number != 0))
        {
            await WaitFor(() => bean.Presence?.LooksAt == "pc|0", $"{bean.Player.Name} looks at the PC");
        }

        await TakePicture("figures");
        await MeetAt("figures_done");

        // From far away, and one in the menu.
        if (Number == 0)
        {
            Stand(place + front * 0.9f, pc.Origin + Vector3.Up * 0.9f);
        }
        else if (Number == 3)
        {
            PressMenu();
        }
        else
        {
            // Towards the host.
            Stand(place, place + front * 2 + Vector3.Up * 1.4f);
        }

        await Wait(1);
        await MeetAt("menu");
        await WaitFor(() => Players.Beans.Count(bean => bean.Presence?.Activity == Activity.InMenu) == (Number == 3 ? 0 : 1), "one is in the menu");
        await TakePicture("menu");
        await MeetAt("menu_done");
        if (Number == 3)
        {
            PressMenu();
        }
    }

    /// <summary>Two take it at the same moment, only one may have it.</summary>
    private async Task TestPackage()
    {
        if (Number == 1)
        {
            Check(Rules.Buy(new PartId(PartKinds.Ram, 1, 0)), "Toni orders memory");
        }

        await WaitFor(() => Rules.State.Orders.Count == 1, "everybody sees the order");
        await MeetAt("ordered");
        if (Number == 0)
        {
            Rules.State.Orders[0].SecondsLeft = 0.5;
        }

        await WaitFor(() => Garage.Package.IsLying, "the package comes");
        Vector3 box = Garage.Package.GlobalPosition;
        Stand(box + new Vector3((Number - 1.5f) * 0.8f, 0, -1.3f), box + Vector3.Up * 0.1f);
        await Wait(0.5);
        await MeetAt("grab");
        if (Number >= 2)
        {
            Garage.Package.Use();
        }

        await Wait(1.5);
        await WaitFor(() => (Hub.Host?.Package ?? Hub.Guest!.Package).Carrier != null, "somebody has it");
        await Wait(0.3);
        int? carrier = (Hub.Host?.Package ?? Hub.Guest!.Package).Carrier;
        Check(carrier is 2 or 3, $"one of the two has it: {carrier}");
        Check(Garage.Package.IsCarried == (carrier == Hub.Self!.Number), "only this one carries it");
        if (carrier != Hub.Self.Number && Players.Beans.FirstOrDefault(bean => bean.Player.Number == carrier) is { } bean)
        {
            Check(Garage.Package.GlobalPosition.DistanceTo(bean.GlobalPosition) < 1.5f, "the package is in the hands of the figure");
        }

        if (carrier == Hub.Self.Number)
        {
            Stand(box + new Vector3(0, 0, -1.9f), box + new Vector3(-1, 0.5f, 0));
        }

        await Wait(0.8);
        await TakePicture("carried");
        await MeetAt("carried");
        if (carrier == Hub.Self.Number)
        {
            Garage.Package.UseSecond();
        }

        await WaitFor(() => Garage.Package.IsLying, "it lies again");
        await Wait(0.8);
        await MeetAt("put");
        Vector3 shared = Garage.Package.GlobalPosition;
        File.WriteAllText(Path.Combine(_folder, $"place{Number}.txt"), FormattableString.Invariant($"{shared.X:0.00} {shared.Z:0.00}"));
        await MeetAt("placed");
        Check(File.ReadAllText(Path.Combine(_folder, "place0.txt")) == File.ReadAllText(Path.Combine(_folder, $"place{Number}.txt")), "it lies at the same place for everybody");
        if (Number == 3)
        {
            Garage.Package.UseSecond();
        }

        await WaitFor(() => Rules.State.Inventory.Count == 1 && !Garage.Package.IsLying, "it is unpacked for everybody");
        await MeetAt("unpacked");
    }

    /// <summary>A machine on which somebody works cannot start, and starts when the last one is gone.</summary>
    private async Task TestOpenMachine()
    {
        MachineView view = Garage.Machines[0];
        Transform3D pc = GaragePlaces.GetPc(0);
        Vector3 front = pc.Basis.Rotated(Vector3.Up, GaragePlaces.GetOpenYaw(0)) * Vector3.Left;
        Stand(pc.Origin + front * (Number is 1 or 2 ? 1.1f : 2) + front.Cross(Vector3.Up) * (Number == 3 ? 0.9f : Number == 2 ? 0.4f : 0), pc.Origin + Vector3.Up * 0.15f);
        await Wait(0.3);
        if (Number == 1)
        {
            // The first time asks whether the running PC may go off.
            view.RequestOpen();
            view.RequestOpen();
        }

        await WaitFor(() => !view.Pc.IsOn, "the PC goes off for the work");
        await MeetAt("off");
        if (Number == 2)
        {
            view.RequestOpen();
        }

        await WaitFor(() => Players.Beans.Count(bean => bean.Presence?.Activity == Activity.AtMachine) == (Number is 1 or 2 ? 1 : 2), "two work on it");
        await Wait(1.5);
        Check(view.IsOpen, "the PC is open for everybody");
        await TakePicture("open");
        await MeetAt("open");
        if (Number == 3)
        {
            Check(!Rules.State.Pcs[0].IsOn && !Rules.SwitchPc(Rules.State.Pcs[0], true), "nobody can switch it on");
            Check(Players.GetWorkers(view) == "Toni and Kim", $"the names are known: {Players.GetWorkers(view)}");
        }

        await MeetAt("locked");
        if (Number == 1)
        {
            Garage.InstallView.Leave(true);
            await WaitFor(() => !Garage.InstallView.IsActive, "Toni leaves and wants it on");
            await Wait(0.5);
            Check(!view.Pc.IsOn, "it stays off because of Kim");
            Check(Garage.Hud.LastToast == "PC 1 starts later", $"a message says so: {Garage.Hud.LastToast}");
            await TakePicture("starts_later");
        }

        await MeetAt("one_left");
        Check(view.IsOpen, "the PC is still open");
        if (Number == 2)
        {
            Garage.InstallView.Leave(false);
        }

        await WaitFor(() => view.Pc.IsOn && !view.IsOpen, "the PC closes and starts when Kim is gone");
        await Wait(1);
        await MeetAt("started");
    }

    private async Task TestCursors()
    {
        Transform3D monitor = GaragePlaces.Monitor;
        Stand(monitor.Origin + monitor.Basis.Z * 0.8f + monitor.Basis.X * (Number - 1.5f) * 0.3f, monitor.Origin + Vector3.Up * 0.3f);
        await Wait(0.5);

        // Mika stays outside and watches. Toni and Kim see the same, Pat has another page.
        if (Number != 0)
        {
            Garage.Interface.OpenPage(Number == 3 ? InterfacePageId.Shop : InterfacePageId.Machines);
            Garage.Station.Use();
            await WaitFor(() => Garage.MonitorView.IsSeated, "the player sits at the monitor");
            Garage.Station.PushInput(new InputEventMouseMotion { Position = new Vector2(500 + Number * 150, 300 + Number * 60) });
        }

        await Wait(1);
        await MeetAt("cursors");
        static int CountCursors() => Garage.Interface.FindChildren("*", "", true, false).OfType<PlayerCursor>().Count();
        await WaitFor(() => Number == 0 || CountCursors() == (Number == 3 ? 0 : 1), "only cursors of the same page are visible");
        await TakePicture("cursors");
        await MeetAt("cursors_done");
        if (Number == 2)
        {
            Garage.Interface.OpenPage(InterfacePageId.Shop);
            Garage.Interface.OpenShop(PartKinds.Gpu);
        }
        else if (Number == 3)
        {
            Garage.Interface.OpenShop(PartKinds.Ram);
        }

        await Wait(1);
        await MeetAt("other_category");
        if (Number is 2 or 3)
        {
            await WaitFor(() => FindPlace($"category:{(Number == 2 ? PartKinds.Ram : PartKinds.Gpu)}").IsMarked && !FindPlace($"category:{PartKinds.Ssd}").IsMarked, "the category of the other one has a line");
        }

        await TakePicture("other_category");
        await MeetAt("other_category_done");

        // Toni has another tab than the others at the same places.
        foreach ((InterfacePageId page, string own, string other) in new[]
        {
            (InterfacePageId.Machines, $"job:{MachineJobType.TokenOptimize}", $"job:{MachineJobType.Contract}"),
            (InterfacePageId.Market, "view:releases", "view:contracts"),
            (InterfacePageId.Tokenizer, "tokenizer:", "tokenizer:"),
        })
        {
            Garage.Interface.OpenPage(page);
            await Wait(0.5);
            if (page == InterfacePageId.Tokenizer && Number == 0)
            {
                Check(Rules.CreateTokenizer() != null, "a second tokenizer");
            }

            await WaitFor(() => page != InterfacePageId.Tokenizer || FindPlaces(own).Count() == 2, "the page is ready");
            UiButton[] places = [.. FindPlaces(own).Concat(FindPlaces(other)).Distinct()];
            places[Number == 1 ? 0 : 1]._Pressed();
            await Wait(1);
            await MeetAt($"place_{page}");
            if (Number is 1 or 2)
            {
                string name = places[Number == 1 ? 1 : 0].PlaceName!;
                await WaitFor(() => FindPlace(name).IsMarked, $"{name} has a line");
                await WaitFor(() => page != InterfacePageId.Machines || FindPlace("pc:0").IsMarked, "the PC has one too");
            }

            await TakePicture($"place_{page}");
            await MeetAt($"place_{page}_done");
        }
    }

    private static IEnumerable<UiButton> FindPlaces(string start) => Garage.Interface.FindChildren("*", "", true, false).OfType<UiButton>()
        .Where(button => button.IsVisibleInTree() && button.PlaceName?.StartsWith(start, StringComparison.Ordinal) == true);

    private static UiButton FindPlace(string name) => FindPlaces(name).First(button => button.PlaceName == name);

    /// <summary>All have the same plan, and only one can move a slider.</summary>
    private async Task TestPlan()
    {
        string[] ids = [.. Rules.Data.Balance.Datasets.Where(dataset => dataset.Kind != "general").Take(1).Select(dataset => dataset.Id)];
        if (Number == 0)
        {
            Rules.State.DatasetIds.AddRange(ids.Where(id => !Rules.State.DatasetIds.Contains(id)));
        }

        Garage.Interface.OpenPage(InterfacePageId.Training);
        await WaitFor(() => Rules.State.DatasetIds.Contains(ids[0]), "everybody has the new texts");
        await Wait(0.5);
        await MeetAt("plan");
        TrainingPlan plan = Garage.Interface.Plan;
        if (Number == 2)
        {
            Check(Garage.Interface.EditPlan(new UseDataset(ids[0], true)), "Kim adds the texts");
        }

        await WaitFor(() => plan.Mix.Count == 2, "everybody sees them in the mix");
        await Wait(0.5);
        await MeetAt("plan_mix");
        UiSlider slider = GetSliders().Last();
        if (Number == 1)
        {
            Move(slider, 0.5f, true);
            for (int step = 0; step <= 30; step++)
            {
                Move(slider, 0.5f + step * 0.01f, null);
                await Wait(0.02);
            }
        }

        double wanted = ((0.8 * slider.Size.X) - slider.KnobSize / 2) / (slider.Size.X - slider.KnobSize) * 100;
        await WaitFor(() => Math.Abs(plan.Mix[1].Share - wanted) < 1, $"the share is {wanted:0} for everybody");
        await Wait(0.5);
        await MeetAt("plan_moved");
        Check(Math.Abs(slider.Value * 100 - wanted) < 1, "the slider stands there too");
        if (Number != 1)
        {
            await WaitFor(() => slider.IsBlocked && plan.GetHolder(ids[0]) == 1, "Toni holds it");
            Move(slider, 0.2f, true);
            Move(slider, 0.3f, null);
            Move(slider, 0.3f, false);
            await Wait(0.5);
            Check(!slider.IsDragged && Math.Abs(plan.Mix[1].Share - wanted) < 1, "nobody else can move it");
        }

        await TakePicture("plan");
        await MeetAt("plan_held");
        if (Number == 1)
        {
            Move(slider, 0.8f, false);
        }

        await WaitFor(() => plan.GetHolder(ids[0]) == null, "the slider is free again");
        await Wait(0.3);
        await MeetAt("plan_free");
        if (Number == 2)
        {
            Move(slider, 0.3f, true);
            Move(slider, 0.3f, false);
        }

        await WaitFor(() => plan.Mix[1].Share is > 20 and < 40, "now Kim has moved it");
        await MeetAt("plan_done");
    }

    private static List<UiSlider> GetSliders() => [.. Garage.Interface.FindChildren("*", "", true, false).OfType<UiSlider>().Where(slider => slider.IsVisibleInTree())];

    /// <param name="isPressed">Null if the mouse only moves.</param>
    private static void Move(UiSlider slider, float share, bool? isPressed)
    {
        var place = new Vector2(slider.Size.X * share, slider.Size.Y / 2);
        slider._GuiInput(isPressed is { } pressed
            ? new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = pressed, Position = place }
            : new InputEventMouseMotion { Position = place });
    }

    /// <summary>Each of the guests places one answer.</summary>
    private async Task TestSorting()
    {
        Garage.Interface.OpenPage(InterfacePageId.Training);
        if (Number == 0)
        {
            var mix = new Dictionary<string, double> { [Rules.State.DatasetIds[0]] = 1 };
            double size = 0.5 * new[] { Rules.GetDataLimit(mix), Rules.GetMemoryLimit(), Rules.StorageFree }.Min();
            Check(Rules.StartTraining(size, mix, Rules.State.Tokenizers[0]), "a training starts");
            for (int attempt = 0; attempt < 300 && Rules.CurrentTask?.Type != TaskType.SortAnswers; attempt++)
            {
                Rules.State.Run!.FocusId = null;
                Rules.State.Run.Task = null;
                Rules.ChooseFocus(Rules.GetFocuses(Rules.State.Run)[attempt % Rules.GetFocuses(Rules.State.Run).Count].Id);
                Rules.SendPrompt(0);
            }

            Rules.CurrentTask!.WrittenTokens = 1e6;
        }

        await WaitFor(() => Rules.CurrentTask is { Type: TaskType.SortAnswers, IsWritten: true }, "three answers have to be sorted");
        await Wait(0.8);
        await MeetAt("sort");
        for (int player = 1; player <= 2; player++)
        {
            if (Number == player)
            {
                ClickCard(player);
            }

            await WaitFor(() => Rules.CurrentTask?.Order.Count == player, $"everybody sees answer {player}");
            await MeetAt($"sort{player}");
        }

        await Wait(0.3);
        await TakePicture("sorting");
        await MeetAt("sorting");
        int ratings = Rules.State.Run!.RatingCount;
        await MeetAt("sorting_done");
        if (Number == 3)
        {
            ClickCard(0);
        }

        await WaitFor(() => Rules.State.Run.RatingCount == ratings + 1, "the third answer rates it for everybody");
        await Wait(0.5);
        await TakePicture("sorted");
    }

    private static void ClickCard(int index)
    {
        AnswerCard card = Garage.Interface.FindChildren("*", "", true, false).OfType<AnswerCard>().Where(other => other.IsVisibleInTree()).ElementAt(index);
        card._GuiInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = card.Size / 2 });
    }

    private static void Stand(Vector3 place, Vector3 lookAt) => Garage.Player.PlaceAt(new Vector3(place.X, 0.02f, place.Z), lookAt);

    private string GetStep(int number, string step) => Path.Combine(_folder, $"{PartyRole}{number}_{step}");

    /// <summary>Waits until all four are here.</summary>
    private async Task MeetAt(string step)
    {
        Tell(step);
        await WaitFor(() => Enumerable.Range(0, 4).All(number => File.Exists(GetStep(number, step))), $"everybody is at {step}");
    }
}
