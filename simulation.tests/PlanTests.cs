using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Online;
using TrainYourAI.Simulation.Training;

namespace TrainYourAI.Simulation.Tests;

/// <summary>The plan for the next training, alone and with several players.</summary>
public class PlanTests
{
    private readonly Game _game = TestGames.Create();
    private readonly string _first;
    private readonly string _second;
    private readonly string _third;

    public PlanTests()
    {
        _first = _game.State.DatasetIds[0];
        string[] others = [.. _game.Data.Balance.Datasets.Select(dataset => dataset.Id).Where(id => id != _first).Take(2)];
        (_second, _third) = (others[0], others[1]);
        _game.State.DatasetIds.Clear();
        _game.State.DatasetIds.AddRange([_first, _second, _third]);
    }

    private static double Share(TrainingPlan plan, string id) => Math.Round(plan.Mix.First(entry => entry.Id == id).Share);

    private static void Prepare(TrainingPlan plan, params string[] ids)
    {
        foreach (string id in ids.Where(id => !plan.Contains(id)))
        {
            Assert.True(plan.Apply(new UseDataset(id, true), 0));
        }

        foreach (string id in plan.Mix.Select(entry => entry.Id).Where(id => !ids.Contains(id)).ToArray())
        {
            Assert.True(plan.Apply(new UseDataset(id, false), 0));
        }
    }

    [Fact]
    public void ANewPlanIsComplete()
    {
        var plan = new TrainingPlan(_game);
        Assert.Single(plan.Mix);
        Assert.Same(_game.State.Pcs[0], plan.Machine);
        Assert.InRange(plan.GetSize(), Game.SmallestModel, plan.GetLimit());
        Assert.True(_game.StartTraining(plan.GetSize(), plan.CreateMix(), _game.State.Tokenizers[0], plan.Machine));
    }

    [Fact]
    public void OnlyWhoeverHoldsASliderMovesIt()
    {
        var plan = new TrainingPlan(_game);
        Prepare(plan, _first, _second);
        Assert.False(plan.Apply(new MoveSlider(_first, 0.3), 1));
        Assert.True(plan.Apply(new GrabSlider(_first), 1));

        // The shares depend on each other, so the other slider is not free either. The size is.
        Assert.False(plan.Apply(new GrabSlider(_first), 2));
        Assert.False(plan.Apply(new GrabSlider(_second), 2));
        Assert.False(plan.Apply(new UseDataset(_third, true), 2));
        Assert.True(plan.Apply(new GrabSlider(TrainingPlan.SizeSlider), 2));
        Assert.True(plan.Apply(new MoveSlider(TrainingPlan.SizeSlider, 0.25), 2));
        Assert.True(plan.Apply(new MoveSlider(_first, 0.3), 1));
        Assert.Equal((0.25, 30, 70), (plan.SizeShare, Share(plan, _first), Share(plan, _second)));

        // Nobody can let go for somebody else.
        Assert.False(plan.Apply(new ReleaseSlider(_first), 2));
        Assert.True(plan.Apply(new ReleaseSlider(_first), 1));
        Assert.True(plan.Apply(new GrabSlider(_second), 3));
        Assert.Equal(3, plan.GetHolder(_second));
    }

    [Fact]
    public void SenselessChangesAreRefused()
    {
        var plan = new TrainingPlan(_game);
        string only = plan.Mix[0].Id;
        int changes = plan.Changes;
        Assert.True(plan.Apply(new GrabSlider(TrainingPlan.SizeSlider), 1));
        foreach (PlanEdit edit in new PlanEdit[]
        {
            new MoveSlider(TrainingPlan.SizeSlider, double.NaN), new GrabSlider("nothing"), new UseDataset("nothing", true), new UseDataset(only, false),
            new UseDataset(only, true), new UseMachine(-1), new UseMachine(99), new UseTokenizer(99),
        })
        {
            Assert.False(plan.Apply(edit, 1), $"{edit}");
        }

        Assert.True(plan.Apply(new MoveSlider(TrainingPlan.SizeSlider, 50), 1));
        Assert.Equal((1, changes + 2), (plan.SizeShare, plan.Changes));
    }

    [Fact]
    public void ABusyMachineIsReplacedAndATrainingEndsEveryMovement()
    {
        Pc second = TestGames.AddMachine(_game, 2);
        var plan = new TrainingPlan(_game);
        Assert.Same(second, plan.Machine);
        Assert.True(plan.Apply(new GrabSlider(TrainingPlan.SizeSlider), 1));
        Assert.True(_game.StartTraining(2000, plan.CreateMix(), _game.State.Tokenizers[0], second));
        plan.Update();
        Assert.Same(_game.State.Pcs[0], plan.Machine);
        Assert.Null(plan.GetHolder(TrainingPlan.SizeSlider));
    }

    // ---------- in a lobby ----------

    [Fact]
    public void EverybodyHasTheSamePlan()
    {
        var network = new SessionTests.Network(_game);
        TrainingPlan host = network.Host.Plan;
        Prepare(host, _first, _second);
        GuestSession toni = network.Join("Toni");
        GuestSession kim = network.Join("Kim");
        AssertSame(host, toni.Plan!, kim.Plan!);

        Assert.True(toni.EditPlan(new UseDataset(_third, true)));
        network.Run(0.2);
        Assert.Equal(3, host.Mix.Count);
        AssertSame(host, toni.Plan!, kim.Plan!);

        Assert.True(kim.EditPlan(new GrabSlider(_third)));
        Assert.True(kim.EditPlan(new MoveSlider(_third, 0.6)));
        network.Run(0.2);
        Assert.Equal(60, Share(toni.Plan!, _third));
        Assert.Equal(kim.Self!.Number, toni.Plan!.GetHolder(_third));
        AssertSame(host, toni.Plan!, kim.Plan!);

        Assert.True(host.Apply(new UseTokenizer(_game.State.Tokenizers[0].Id), HostSession.HostNumber));
        network.Run(0.2);
        AssertSame(host, toni.Plan!, kim.Plan!);

        // Without a change nothing is sent.
        int changes = toni.Plan!.Changes;
        network.Run(1);
        Assert.Equal(changes, toni.Plan.Changes);

        // Also somebody who comes in the middle.
        AssertSame(host, network.Join("Pat").Plan!);
    }

    [Fact]
    public void TheFirstOneGetsTheSlider()
    {
        var network = new SessionTests.Network(_game);
        Prepare(network.Host.Plan, _first, _second);
        GuestSession toni = network.Join("Toni");
        GuestSession kim = network.Join("Kim");
        Assert.True(toni.EditPlan(new GrabSlider(_first)));

        // Kim does not know it yet and sees the own movement for a moment.
        Assert.True(kim.EditPlan(new GrabSlider(_first)));
        Assert.True(kim.EditPlan(new MoveSlider(_first, 0.9)));
        Assert.True(toni.EditPlan(new MoveSlider(_first, 0.2)));
        network.Run(0.3);
        Assert.Equal(20, Share(network.Host.Plan, _first));
        AssertSame(network.Host.Plan, toni.Plan!, kim.Plan!);
        Assert.True(kim.Plan!.IsBlocked(_first, kim.Self!.Number));
        Assert.False(kim.EditPlan(new MoveSlider(_first, 0.9)));

        Assert.True(toni.EditPlan(new ReleaseSlider(_first)));
        network.Run(0.2);
        Assert.True(kim.EditPlan(new GrabSlider(_first)));
        Assert.True(kim.EditPlan(new MoveSlider(_first, 0.9)));
        network.Run(0.2);
        Assert.Equal(90, Share(toni.Plan!, _first));
    }

    [Fact]
    public void AFastMovementNeitherJumpsBackNorFloodsTheHost()
    {
        var network = new SessionTests.Network(_game);
        GuestSession toni = network.Join("Toni");
        Assert.True(toni.EditPlan(new GrabSlider(TrainingPlan.SizeSlider)));
        int before = network.Host.Plan.Changes;
        for (int frame = 1; frame <= 120; frame++)
        {
            for (int part = 0; part < 8; part++)
            {
                Assert.True(toni.EditPlan(new MoveSlider(TrainingPlan.SizeSlider, (frame + part / 8d) / 121)));
            }

            double own = toni.Plan!.SizeShare;
            network.Run(1 / 60d);
            Assert.Equal(own, toni.Plan.SizeShare);
        }

        Assert.InRange(network.Host.Plan.Changes - before, 20, 40);
        network.Run(0.2);
        AssertSame(network.Host.Plan, toni.Plan!);
    }

    [Fact]
    public void WhoeverLeavesLetsGo()
    {
        var network = new SessionTests.Network(_game);
        GuestSession toni = network.Join("Toni");
        GuestSession kim = network.Join("Kim");
        toni.SendPresence(new Presence { Page = Presence.TrainingPage });
        Assert.True(toni.EditPlan(new GrabSlider(TrainingPlan.SizeSlider)));
        toni.SendPresence(new Presence { Page = Presence.TrainingPage, CursorX = 5 });
        network.Run(0.2);
        Assert.Equal(toni.Self!.Number, kim.Plan!.GetHolder(TrainingPlan.SizeSlider));
        toni.SendPresence(new Presence { Page = "Shop" });
        network.Run(0.2);
        Assert.Null(kim.Plan.GetHolder(TrainingPlan.SizeSlider));

        Assert.True(toni.EditPlan(new GrabSlider(TrainingPlan.SizeSlider)));
        network.Run(0.2);
        Assert.NotNull(kim.Plan.GetHolder(TrainingPlan.SizeSlider));
        network.Leave(toni);
        network.Run(0.2);
        Assert.Null(kim.Plan.GetHolder(TrainingPlan.SizeSlider));
    }

    [Theory]
    [InlineData("pc:1 job:Rsi ~preset:fast", "pc:1 job:Rsi ~preset:quality", true)]
    [InlineData("pc:1 job:Rsi", "pc:1 job:Contract", false)]
    [InlineData("pc:1", "pc:2", false)]
    [InlineData("~kind:code", "", true)]
    public void OnlyImportantChoicesChangeThePage(string first, string second, bool isSame) => Assert.Equal(isSame, Choices.ShowTheSame(first, second));

    private static void AssertSame(TrainingPlan host, params TrainingPlan[] guests)
    {
        PlanState wanted = host.CreateState();
        foreach (PlanState plan in guests.Select(guest => guest.CreateState()))
        {
            Assert.Equal((wanted.Machine, wanted.Size, wanted.Tokenizer), (plan.Machine, plan.Size, plan.Tokenizer));
            Assert.Equal(wanted.Mix, plan.Mix);
            Assert.Equal(wanted.Holds, plan.Holds);
        }
    }
}
