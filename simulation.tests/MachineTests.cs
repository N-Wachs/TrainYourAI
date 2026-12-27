using TrainYourAI.Simulation.Data;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Language;
using TrainYourAI.Simulation.Training;

namespace TrainYourAI.Simulation.Tests;

/// <summary>Machines with their jobs, power without an end, garages and servers.</summary>
public class MachineTests
{
    private readonly Game _game = TestGames.Create();

    private Pc First => _game.State.Pcs[0];

    // ---------- one model, one machine ----------

    [Fact]
    public void ModelHasToFitIntoOneMachine()
    {
        TestGames.AddMachine(_game, 0);
        // Two PCs with 20K each do not hold 30K together.
        Assert.Equal(20_000, _game.GetMemoryLimit());
        Assert.NotNull(_game.GetStartProblem(30_000, TestGames.FirstMix(_game)));
        Assert.Equal(0, _game.GetTokensPerSecond(30_000, _game.RunningPcs));

        Pc big = TestGames.AddMachine(_game, 2);
        Assert.False(_game.GetFit(200_000, big).Fits);
        Assert.True(_game.GetFit(145_000, big) is { Fits: true, NeedsRam: true });
        Assert.True(_game.GetFit(30_000, big) is { Fits: true, NeedsRam: false, RamShare: 0 });
        Assert.NotNull(_game.GetStartProblem(18_000, TestGames.FirstMix(_game), new Pc()));
    }

    [Fact]
    public void TrainingTakesTheBestFreeMachineOrTheChosenOne()
    {
        Pc big = TestGames.AddMachine(_game, 2);
        TestGames.Start(_game, 20_000);
        Assert.Same(big, _game.TrainingMachine);
        Assert.Equal([big], _game.TrainingPcs(_game.State.Run));
        Assert.Equal(MachineJobType.Training, big.Job.Type);
        _game.FinishTraining();
        Assert.Equal(MachineJobType.Free, big.Job.Type);
        _game.DiscardFinishedModel();

        Assert.True(_game.StartTraining(8000, TestGames.FirstMix(_game), _game.State.Tokenizers[0], First));
        Assert.Same(First, _game.TrainingMachine);
        Assert.False(_game.StartTraining(8000, TestGames.FirstMix(_game), _game.State.Tokenizers[0], big));
    }

    [Fact]
    public void BusyMachineCannotTrain()
    {
        AiModel model = TestGames.Train(_game, 5000);
        Assert.True(_game.StartRsi(model, First, []));
        Assert.Contains("job", _game.GetStartProblem(5000, TestGames.FirstMix(_game)));
        Assert.Contains("RSI", _game.GetStartProblem(5000, TestGames.FirstMix(_game), First));
        _game.StopJob(First);
        TestGames.Start(_game, 5000);
        _game.StopJob(First);
        Assert.Equal(MachineJobType.Training, First.Job.Type);
        Assert.Contains("training", _game.GetRsiProblem(model, First));
        Assert.Contains("training", _game.GetTokenSearchProblem(model, First, _game.State.Tokenizers[0]));
    }

    [Fact]
    public void SwitchedOffMachineKeepsItsTraining()
    {
        TestGames.Start(_game, 9000);
        TestGames.SendAnyPrompt(_game, new Random(1));
        TestGames.Wait(_game, 0.5);
        double written = _game.CurrentTask!.WrittenTokens;
        _game.SwitchPc(First, false);
        TestGames.Wait(_game, 5);
        Assert.Equal(written, _game.CurrentTask.WrittenTokens);
        Assert.Contains("switched off", _game.GetJobProblem(First));
        Assert.False(_game.StartTest());
        Assert.Contains("switch on", _game.GetNextGoal());

        _game.SwitchPc(First, true);
        TestGames.Wait(_game, 1);
        Assert.Null(_game.GetJobProblem(First));
        Assert.True(_game.CurrentTask.WrittenTokens > written);
    }

    [Fact]
    public void TrainingPausesWhenTheModelNoLongerFits()
    {
        Pc big = TestGames.AddMachine(_game, 2, 2);
        TestGames.Start(_game, 20_000);
        _game.State.Run!.Parameters = 250_000;
        Assert.Null(_game.GetJobProblem(big));
        _game.SwitchPc(big, false);
        Assert.True(_game.Remove(big, PartKinds.Gpu, 1));
        _game.SwitchPc(big, true);
        TestGames.Wait(_game, 1);
        Assert.Contains("does not fit", _game.GetJobProblem(big));
        _game.State.Inventory.Clear();
        Assert.Contains("does not fit", _game.GetNextGoal());
        Assert.False(_game.StartTest());
        Assert.Equal(MachineJobType.Training, big.Job.Type);
    }

    // ---------- RSI ----------

    [Fact]
    public void RsiOnlyPractisesTheChosenFocuses()
    {
        AiModel model = TestGames.Train(_game, 5000);
        Pc second = TestGames.AddMachine(_game, 0);
        TestGames.Start(_game, 9000);
        Pc free = First.Job.Type == MachineJobType.Free ? First : second;
        string chosen = _game.GetFocuses(_game.State.Run!)[1].Id;
        // The player has something else open.
        _game.ChooseFocus(_game.GetFocuses(_game.State.Run!)[0].Id);
        _game.SendPrompt(0);
        Assert.True(_game.StartRsi(model, free, [chosen, "hypotheses"]));
        TestGames.Wait(_game, 200);
        TrainingRun run = _game.State.Run!;
        Assert.True(run.RatingCount > 5);
        Assert.Equal([chosen], run.Skills.Keys);
        Assert.True(_game.IsRsiRating);
        Assert.Equal(model.Id, run.HelperModelId);
    }

    [Fact]
    public void RsiWithoutSuitableFocusesDoesNothing()
    {
        AiModel model = TestGames.Train(_game, 5000);
        Pc second = TestGames.AddMachine(_game, 0);
        Assert.True(_game.StartTraining(9000, TestGames.FirstMix(_game), _game.State.Tokenizers[0], First));
        Assert.True(_game.StartRsi(model, second, ["hypotheses"]));
        TestGames.Wait(_game, 60);
        Assert.Equal(0, _game.State.Run!.RatingCount);
        Assert.Contains("focuses", _game.GetJobProblem(second));
        // The player can rate then.
        TestGames.Rate(_game, 1, 1, new Random(1));
        Assert.Equal(1, _game.State.Run.RatingCount);
    }

    [Fact]
    public void RsiGoesOnWithTheNextTraining()
    {
        AiModel model = TestGames.Train(_game, 5000);
        Pc second = TestGames.AddMachine(_game, 0);
        Assert.True(_game.StartRsi(model, second, []));
        Assert.Contains("next training", _game.GetJobProblem(second));
        for (int number = 0; number < 2; number++)
        {
            TestGames.Start(_game, 9000);
            Assert.Same(First, _game.TrainingMachine);
            TestGames.Wait(_game, 120);
            Assert.True(_game.State.Run!.RatingCount > 3);
            _game.FinishTraining();
            _game.DiscardFinishedModel();
            Assert.Equal(MachineJobType.Rsi, second.Job.Type);
        }
    }

    [Fact]
    public void PlayerCannotRateWhileRsiRates()
    {
        AiModel model = TestGames.Train(_game, 5000);
        Pc second = TestGames.AddMachine(_game, 0);
        Assert.True(_game.StartTraining(9000, TestGames.FirstMix(_game), _game.State.Tokenizers[0], First));
        TestGames.SendAnyPrompt(_game, new Random(1));
        _game.CurrentTask!.WrittenTokens = 1e6;
        Assert.True(_game.StartRsi(model, second, []));
        TestGames.Answer(_game, 2);
        Assert.Equal(0, _game.State.Run!.RatingCount);

        _game.SwitchPc(second, false);
        TestGames.Answer(_game, 2);
        Assert.Equal(1, _game.State.Run.RatingCount);
    }

    [Fact]
    public void OnlyOneMachineDoesRsi()
    {
        AiModel model = TestGames.Train(_game, 5000);
        Pc second = TestGames.AddMachine(_game, 0);
        Assert.True(_game.StartRsi(model, First, []));
        Assert.Contains("already", _game.GetRsiProblem(model, second));
        Assert.True(_game.StartRsi(model, First, ["letters"]));
        Assert.Equal(["letters"], First.Job.FocusIds);
        _game.DeleteModel(model);
        Assert.Equal(MachineJobType.Free, First.Job.Type);
    }

    // ---------- token search ----------

    [Fact]
    public void SeveralMachinesSearchForTokensUntilTheTokenizerIsDeleted()
    {
        AiModel model = TestGames.Train(_game, 5000);
        Pc second = TestGames.AddMachine(_game, 0);
        Tokenizer tokenizer = _game.CreateTokenizer()!;
        Assert.True(_game.StartTokenSearch(model, First, tokenizer));
        Assert.True(_game.StartTokenSearch(model, second, tokenizer));
        Assert.Equal(tokenizer.Id, second.Job.TokenizerId);
        TestGames.Wait(_game, 1);
        Assert.Equal(MachineJobType.TokenSearch, second.Job.Type);
        Assert.NotNull(_game.GetRsiProblem(model, second));
        _game.StopJob(First);
        Assert.Equal(MachineJobType.Free, First.Job.Type);
        _game.DeleteTokenizer(tokenizer);
        _game.Step(0.1);
        Assert.Equal(MachineJobType.Free, second.Job.Type);
        Assert.False(_game.StartTokenSearch(model, First, tokenizer));
    }

    // ---------- power ----------

    [Fact]
    public void FuseAndCoolingNeverEnd()
    {
        _game.State.Money = 1e30;
        double watts = 0;
        for (int level = 0; level < 20; level++)
        {
            Assert.True(_game.FuseWatts > watts);
            watts = _game.FuseWatts;
            Assert.True(_game.BuyFuse());
            Assert.True(_game.BuyCooling());
            _game.Step(31);
        }

        Assert.Equal(20, _game.State.FuseLevel);
        Assert.Equal(20, _game.State.CoolingLevel);
        Assert.True(_game.CoolingWatts > 1e6);
        Assert.Equal("Own transformer 18", _game.NextFuse!.Name);
        Game loaded = Game.Load(TestGames.Data, _game.Save());
        Assert.Equal(_game.FuseWatts, loaded.FuseWatts);
        Assert.Equal(_game.Temperature, loaded.Temperature);
    }

    [Theory]
    [InlineData(PartForms.Pc, 4)]
    [InlineData(PartForms.Server, 8)]
    public void PowerIsEnoughForEveryGpu(string form, int slots)
    {
        for (int tier = 0; tier <= 30; tier++)
        {
            _game.State.BestParameters = _game.GetUnlockSize(new PartId(PartKinds.Gpu, tier, 0, form));
            Assert.True(_game.GetHighestTier(PartKinds.Gpu, form) >= tier);
            Pc pc = form == PartForms.Server ? Pc.CreateServer() : new Pc();
            foreach (string kind in PartKinds.All.Where(kind => kind != PartKinds.Gpu))
            {
                pc.Parts[kind] = new PartId(kind, _game.GetHighestTier(kind, form), 0, form);
            }

            int thirstiest = Enumerable.Range(0, TestGames.Data.GetKind(PartKinds.Gpu, form).Brands.Count)
                .MaxBy(brand => _game.Parts.Get(new PartId(PartKinds.Gpu, tier, brand, form)).Watts);
            for (int slot = 0; slot < slots; slot++)
            {
                pc.Gpus[slot] = new PartId(PartKinds.Gpu, tier, thirstiest, form);
            }

            Assert.Equal(slots, _game.CountGpuSlots(pc));
            Assert.Null(_game.GetPowerProblem(pc));
        }
    }

    [Fact]
    public void PowerSuppliesHaveReadableNames()
    {
        Assert.Equal("Ohmage 4000 W", _game.Parts.Get(new PartId(PartKinds.Psu, 4, 0)).Name);
        PartInfo later = _game.Parts.Get(new PartId(PartKinds.Psu, 6, 0));
        Assert.Equal(("Ohmage 10 kW", 10_000), (later.Name, later.Provides));
    }

    // ---------- garage and servers ----------

    [Fact]
    public void MovingKeepsTheTrainingRunning()
    {
        TestGames.Start(_game, 9000);
        TestGames.SendAnyPrompt(_game, new Random(1));
        Assert.False(_game.BuyGarage());
        _game.State.BestParameters = 1e8;
        Assert.Contains("missing", _game.GetGarageProblem());
        _game.State.Money = 1e6;
        while (_game.TakeEvent() != null)
        {
        }

        Assert.True(_game.BuyGarage());
        Assert.Equal(1, _game.State.GarageLevel);
        var events = new List<GameEvent>();
        while (_game.TakeEvent() is { } gameEvent)
        {
            events.Add(gameEvent);
        }

        Assert.Contains(events, gameEvent => gameEvent is { Type: GameEventType.GarageMoved, Value: 1 });
        TestGames.Wait(_game, 1);
        Assert.True(First.IsOn && _game.CurrentTask!.WrittenTokens > 0);
        Assert.False(_game.BuyGarage());
    }

    [Fact]
    public void GarageLimitsThePlaces()
    {
        _game.State.Money = 1e9;
        Assert.False(_game.BuyPlace());
        _game.State.BestParameters = 1e5;
        Assert.Equal(250, _game.NextPlace!.Price);
        Assert.True(_game.BuyPlace());
        _game.State.BestParameters = 1e10;
        Assert.Null(_game.NextPlace);
        Assert.Null(_game.NextServerPlace);
        Assert.True(_game.BuyGarage());
        Assert.True(_game.BuyPlace() && _game.BuyPlace());
        Assert.False(_game.BuyPlace());
        Assert.True(_game.BuyGarage());
        Assert.Null(_game.NextPlace);
        Assert.True(_game.BuyServerPlace());
        Assert.False(_game.BuyServerPlace());
        _game.State.BestParameters = 1e13;
        Assert.True(_game.BuyServerPlace() && _game.BuyServerPlace() && _game.BuyServerPlace());
        Assert.False(_game.BuyServerPlace());
        Assert.Equal("Server 4", _game.GetMachineName(_game.State.Pcs[^1]));
        Assert.Contains("biggest", _game.GetGarageProblem());
    }

    [Fact]
    public void ServerPartsOnlyFitIntoServers()
    {
        var card = new PartId(PartKinds.Gpu, 0, 0, PartForms.Server);
        _game.State.Inventory.AddRange([card, new PartId(PartKinds.Gpu, 5, 0)]);
        _game.SwitchPc(First, false);
        Assert.Contains("server", _game.GetInstallProblem(First, card));
        Assert.False(_game.Install(First, card));
        Assert.False(_game.IsImprovement(First, card));
        Pc server = Pc.CreateServer();
        Assert.Contains("PC", _game.GetInstallProblem(server, new PartId(PartKinds.Case, 0, 0)));
        Assert.True(_game.Sell(card));
    }

    [Fact]
    public void ServerIsBuiltFromEightKindsAndHoldsEightCards()
    {
        Pc server = Pc.CreateServer();
        _game.State.Pcs.Add(server);
        _game.State.FuseLevel = 6;
        foreach (string kind in PartKinds.All)
        {
            int tier = TestGames.Data.GetKind(kind, PartForms.Server).Tiers.Count - 1;
            _game.State.Inventory.AddRange(Enumerable.Repeat(new PartId(kind, tier, 0, PartForms.Server), kind == PartKinds.Gpu ? 8 : 1));
        }

        TestGames.InstallAll(_game, server);
        Assert.True(server.IsOn && server.IsComplete);
        Assert.Equal(8, server.Gpus.OfType<PartId>().Count());
        Assert.Empty(_game.State.Inventory);
        Assert.Equal(8 * _game.Parts.Get(server.Gpus[0]!).Memory, _game.GetVram([server]));
        Assert.True(_game.GetTokensPerSecond(1e10, server) > 0);
    }

    [Fact]
    public void ServerHoldsMoreThanAPcButNeedsMuchMorePower()
    {
        _game.State.BestParameters = 1e10;
        Pc pc = TestGames.AddMachine(_game, _game.GetHighestTier(PartKinds.Gpu), 4);
        Pc server = TestGames.AddMachine(_game, _game.GetHighestTier(PartKinds.Gpu, PartForms.Server), 8, PartForms.Server);
        Assert.True(_game.GetVram([server]) > 1.5 * _game.GetVram([pc]));
        Assert.True(_game.GetPcWatts(server) > 2.5 * _game.GetPcWatts(pc));
    }

    [Theory]
    [InlineData(PartForms.Pc)]
    [InlineData(PartForms.Server)]
    public void EveryBrandIsReallyDifferent(string form)
    {
        foreach (string kind in PartKinds.All)
        {
            PartKind info = TestGames.Data.GetKind(kind, form);
            var values = info.Brands.Select(brand => (brand.Watts, brand.Speed, brand.Memory, brand.Cools)).ToList();
            Assert.Equal(info.Brands.Count, values.Distinct().Count());
        }
    }

    // ---------- specialists and saving ----------

    [Fact]
    public void SmallSpecialistPractisesTheNormalFocuses()
    {
        var run = new TrainingRun { Kind = "code", Parameters = 5e6, Mix = new() { ["library"] = 0.4, ["code1"] = 0.6 } };
        Assert.DoesNotContain(_game.GetFocuses(run), focus => focus.Id == "syntax");
        Assert.NotEmpty(_game.GetFocuses(run));
        double before = _game.GetQuality(run);
        run.Skills[_game.GetFocuses(run)[0].Id] = 0.9;
        Assert.True(_game.GetQuality(run) > before);

        run.Parameters = 1e8;
        Assert.Contains(_game.GetFocuses(run), focus => focus.Id == "syntax");
        Assert.Equal(before, _game.GetQuality(run));
    }

    [Fact]
    public void JobsAreSaved()
    {
        AiModel model = TestGames.Train(_game, 5000);
        Pc second = TestGames.AddMachine(_game, 0);
        Pc server = TestGames.AddMachine(_game, 0, 8, PartForms.Server);
        Assert.True(_game.StartTraining(9000, TestGames.FirstMix(_game), _game.State.Tokenizers[0], First));
        Assert.True(_game.StartRsi(model, second, ["letters"]));
        Assert.True(_game.StartTokenSearch(model, server, _game.State.Tokenizers[0]));
        string saved = _game.Save();
        Game loaded = Game.Load(TestGames.Data, saved);
        Assert.Equal(saved, loaded.Save());
        Assert.Equal([MachineJobType.Training, MachineJobType.Rsi, MachineJobType.TokenSearch], loaded.State.Pcs.Select(pc => pc.Job.Type));
        Assert.Equal(1, loaded.State.Run!.HelperPc);
        Assert.Equal(8, loaded.State.Pcs[2].Gpus.Count);
        TestGames.Wait(loaded, 60);
        Assert.True(loaded.State.Run!.RatingCount > 0);
        Assert.Equal(["letters"], loaded.State.Run.Skills.Keys);
    }
}
