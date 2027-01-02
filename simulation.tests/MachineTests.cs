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
    public void TheShopOffersTheNextTierForEveryPc()
    {
        _game.State.BestParameters = _game.GetUnlockSize(new PartId(PartKinds.Gpu, 16, 0)) * 1.001;
        Assert.Equal(16, _game.GetHighestTier(PartKinds.Gpu));
        FillGpus(First, 12);
        Assert.Equal([13, 14, 15, 16, 17], _game.GetOfferedTiers(PartKinds.Gpu));

        // A PC that is further does not hide what the other one needs.
        Pc second = TestGames.AddMachine(_game, 13, 1);
        FillGpus(second, 13);
        Assert.Equal([13, 14, 15, 16, 17], _game.GetOfferedTiers(PartKinds.Gpu));

        // A very old card can be replaced step by step or at once, without all the tiers between.
        First.Gpus[0] = new PartId(PartKinds.Gpu, 3, 0);
        Assert.Equal([4, 12, 13, 14, 15, 16, 17], _game.GetOfferedTiers(PartKinds.Gpu).Union([12]).Order());
        FillGpus(First, 16);
        FillGpus(second, 16);
        Assert.Equal([17], _game.GetOfferedTiers(PartKinds.Gpu));
    }

    private void FillGpus(Pc pc, int tier)
    {
        for (int slot = 0; slot < _game.CountGpuSlots(pc); slot++)
        {
            pc.Gpus[slot] = new PartId(PartKinds.Gpu, tier, 0);
        }
    }

    [Fact]
    public void AJobGetsTheBestOrTheFastestModel()
    {
        Pc pc = TestGames.AddMachine(_game, 4);
        Assert.Null(_game.PickQualityModel(pc, true));
        Assert.Null(_game.PickSpeedModel(pc, true));

        double vram = _game.GetVram([pc]);
        // The speed for a whole VRAM is 25 tok/s and more, a tenth of it is ten times as fast.
        AiModel small = AddModel(vram / 20, 0.9);
        AiModel middle = AddModel(vram / 15, 0.6);
        AiModel big = AddModel(vram, 0.8);
        AddModel(vram * 1000, 1);
        Assert.True(_game.GetTokensPerSecond(middle.Parameters, pc) >= Game.FastSpeed);
        Assert.True(_game.GetTokensPerSecond(big.Parameters, pc) < Game.FastSpeed);

        // Quality counts for RSI, size for a token search.
        Assert.Equal(small, _game.PickQualityModel(pc, true));
        Assert.Equal(big, _game.PickQualityModel(pc, false));
        Assert.Equal(small, _game.PickSpeedModel(pc, true));
        Assert.Equal(middle, _game.PickSpeedModel(pc, false));

        // Without a fast one it is the fastest.
        _game.State.Models.RemoveAll(model => model == small || model == middle);
        AiModel half = AddModel(vram * 0.9, 0.1);
        Assert.Equal(half, _game.PickSpeedModel(pc, true));
        Assert.Equal(big, _game.PickQualityModel(pc, true));
    }

    private AiModel AddModel(double parameters, double quality)
    {
        var model = new AiModel { Id = 100 + _game.State.Models.Count, Parameters = parameters, Quality = quality };
        _game.State.Models.Add(model);
        return model;
    }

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
        Assert.Contains("training", _game.GetTokenSearchProblem(model, First));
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
    }

    [Fact]
    public void ThePlayerCanRateWhileRsiReads()
    {
        AiModel model = TestGames.Train(_game, 5000);
        Pc second = TestGames.AddMachine(_game, 0);
        TestGames.Start(_game, 9000);
        TrainingRun run = _game.State.Run!;
        _game.ChooseFocus(_game.GetFocuses(run)[0].Id);
        _game.SendPrompt(0);
        while (!run.Task!.IsWritten)
        {
            _game.Step(0.05);
        }

        Assert.True(_game.StartRsi(model, First.Job.Type == MachineJobType.Free ? First : second, []));
        TestGames.Answer(_game, 2);
        Assert.Equal(1, run.RatingCount);
        Assert.Equal(0, run.HelperReading);
        Assert.True(_game.IsRsiRating);
    }

    [Fact]
    public void RsiReadsOnlyWhenAllAnswersAreWritten()
    {
        AiModel model = TestGames.Train(_game, 5000);
        Pc second = TestGames.AddMachine(_game, 0);
        TestGames.Start(_game, 9000);
        TrainingRun run = _game.State.Run!;
        Assert.True(_game.StartRsi(model, First.Job.Type == MachineJobType.Free ? First : second, []));
        int writing = 0;
        for (int step = 0; step < 2000; step++)
        {
            _game.Step(0.05);
            if (run.Task is not { IsWritten: true })
            {
                writing++;
                Assert.Equal(0, run.HelperReading);
            }
        }

        Assert.True(writing > 100 && run.RatingCount > 2);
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

    [Fact]
    public void RsiAutoTestsAndPausesOnlyOnFinishedTestResult()
    {
        AiModel model = TestGames.Train(_game, 5000);
        Pc second = TestGames.AddMachine(_game, 3);
        Assert.True(_game.StartTraining(9000, TestGames.FirstMix(_game), _game.State.Tokenizers[0], First));

        // Very low target index (1): must NOT pause before an actual test finishes.
        Assert.True(_game.StartRsi(model, second, [], testEvery: 5, targetIndex: 1));
        Assert.False(_game.IsRsiGoalReached);

        // Drain any earlier events.
        while (_game.TakeEvent() != null)
        {
        }

        // Step until 3 ratings are done (before the 5-rating auto-test): must still be rating and not paused.
        while (_game.State.Run!.RatingCount < 3)
        {
            _game.Step(0.1);
        }

        Assert.Null(_game.State.Run.LastTest);
        Assert.False(_game.IsRsiGoalReached);
        Assert.True(_game.IsRsiRating);

        // Step until the auto-test at 5 ratings completes.
        for (int step = 0; step < 3000 && _game.State.Run.LastTest == null; step++)
        {
            _game.Step(0.1);
        }

        Assert.NotNull(_game.State.Run.LastTest);
        Assert.Equal(5, _game.State.Run.LastTest.RatingCount);
        Assert.True(_game.IsRsiGoalReached);
        Assert.False(_game.IsRsiRating);

        var events = new List<GameEvent>();
        while (_game.TakeEvent() is { } gameEvent)
        {
            events.Add(gameEvent);
        }

        Assert.Contains(events, gameEvent => gameEvent.Type == GameEventType.RsiGoalReached);

        // While paused, RSI does not do more ratings.
        int ratingsAtPause = _game.State.Run.RatingCount;
        TestGames.Wait(_game, 60);
        Assert.Equal(ratingsAtPause, _game.State.Run.RatingCount);

        // Raising the target index resumes RSI.
        Assert.True(_game.StartRsi(model, second, [], testEvery: 5, targetIndex: 99));
        Assert.False(_game.IsRsiGoalReached);
        Assert.True(_game.IsRsiRating);
        TestGames.Wait(_game, 60);
        Assert.True(_game.State.Run.RatingCount > ratingsAtPause);
    }

    // ---------- token search ----------

    [Fact]
    public void SeveralMachinesSearchForTokensAndKeepGoingWhenATokenizerIsDeleted()
    {
        AiModel model = TestGames.Train(_game, 5000);
        Pc second = TestGames.AddMachine(_game, 0);
        Tokenizer tokenizer = _game.CreateTokenizer()!;
        Assert.True(_game.StartTokenSearch(model, First));
        Assert.True(_game.StartTokenSearch(model, second));
        TestGames.Wait(_game, 1);
        Assert.Equal(MachineJobType.TokenSearch, second.Job.Type);
        Assert.NotNull(_game.GetRsiProblem(model, second));
        _game.StopJob(First);
        Assert.Equal(MachineJobType.Free, First.Job.Type);
        _game.DeleteTokenizer(tokenizer);
        _game.Step(0.1);
        Assert.Equal(MachineJobType.TokenSearch, second.Job.Type);
        Assert.Same(_game.State.Tokenizers[0], _game.GetSearchTokenizer(second));
    }

    [Fact]
    public void TokenSearchMovesAutomaticallyToNextTokenizerWithRoom()
    {
        AiModel model = TestGames.Train(_game, 5000);
        Pc second = TestGames.AddMachine(_game, 3);
        Tokenizer first = _game.State.Tokenizers[0];
        Tokenizer extra = _game.CreateTokenizer()!;
        // Fill the first tokenizer to its slot limit with used tokens so only the second one has room.
        foreach (TokenCandidate candidate in _game.TokenizerRules.FindCandidates([], first.DatasetIds, 200))
        {
            if (_game.GetFreeSlots(first) >= candidate.Cost)
            {
                first.Tokens.Add(candidate.Token);
            }
        }

        Assert.Equal(0, _game.GetFreeSlots(first));
        Assert.True(_game.StartTokenSearch(model, second));
        Assert.Same(extra, _game.GetSearchTokenizer(second));

        for (int step = 0; step < 5000 && _game.GetFreeSlots(extra) > 0; step++)
        {
            _game.Step(0.1);
            if (step % 100 == 0)
            {
                Thread.Sleep(1);
            }
        }

        Assert.Equal(0, _game.GetFreeSlots(extra));

        // Creating a new tokenizer automatically gives the running search new work.
        Tokenizer third = _game.CreateTokenizer()!;
        Assert.Same(third, _game.GetSearchTokenizer(second));
        for (int step = 0; step < 3000 && third.Tokens.Count == 0; step++)
        {
            _game.Step(0.1);
            if (step % 100 == 0)
            {
                Thread.Sleep(1);
            }
        }

        Assert.True(third.Tokens.Count > 0);
    }

    [Fact]
    public void MachineReallyFindsTokens()
    {
        AiModel model = TestGames.Train(_game, 5000);
        Tokenizer tokenizer = _game.State.Tokenizers[0];
        Pc second = TestGames.AddMachine(_game, 3);
        int before = tokenizer.Tokens.Count;
        Assert.True(_game.StartTokenSearch(model, second));
        for (int step = 0; step < 3000; step++)
        {
            _game.Step(0.1);
            // The texts are analysed on another thread, which has no time in this fast loop.
            if (step % 100 == 0)
            {
                Thread.Sleep(1);
            }
        }

        Assert.True(second.Job.Found > 0 && second.Job.Attempts >= second.Job.Found);
        Assert.Equal(before + second.Job.Found, tokenizer.Tokens.Count);
        Assert.Contains(second.Job.LastToken, tokenizer.Tokens);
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
    [InlineData(PartForms.Server, Pc.BayCount)]
    public void PowerIsEnoughForEveryGpu(string form, int slots)
    {
        for (int tier = 0; tier <= 30; tier++)
        {
            _game.State.BestParameters = _game.GetUnlockSize(new PartId(PartKinds.Gpu, tier, 0, form));
            Assert.True(_game.GetHighestTier(PartKinds.Gpu, form) >= tier);
            Pc pc = form == PartForms.Server ? Pc.CreateServer() : new Pc();
            foreach (string kind in pc.IsServer ? [PartKinds.Psu, PartKinds.Network] : PartKinds.All.Where(kind => kind != PartKinds.Gpu))
            {
                pc.Parts[kind] = new PartId(kind, _game.GetHighestTier(kind, form), 0, form);
            }

            int thirstiest = Enumerable.Range(0, TestGames.Data.GetKind(PartKinds.Gpu, form).Brands.Count)
                .MaxBy(brand => _game.Parts.Get(new PartId(PartKinds.Gpu, tier, brand, form)).Watts);
            for (int slot = 0; slot < slots; slot++)
            {
                (pc.IsServer ? pc.Bays : pc.Gpus)[slot] = new PartId(PartKinds.Gpu, tier, thirstiest, form);
            }

            Assert.Equal(slots, pc.GetParts(PartKinds.Gpu).Count());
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
        Assert.True(_game.BuyGarage());
        Assert.True(_game.BuyPlace() && _game.BuyPlace());
        Assert.False(_game.BuyPlace());
        Assert.True(_game.BuyGarage());
        Assert.Null(_game.NextPlace);
        Assert.Equal("Server 1", _game.GetMachineName(_game.State.Pcs[^1]));
        Assert.False(_game.BuyGarage());
        _game.State.BestParameters = 1e11;
        Assert.True(_game.BuyGarage());
        Assert.Equal("Server 2", _game.GetMachineName(_game.State.Pcs[^1]));
        Assert.Equal(6, _game.State.Pcs.Count);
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
    public void RackIsFilledWithModulesInAnyMix()
    {
        Pc server = Pc.CreateServer();
        _game.State.Pcs.Add(server);
        _game.State.FuseLevel = 8;
        static PartId Module(string kind, int tier = 0) => new(kind, tier, 0, PartForms.Server);
        Assert.Equal([PartKinds.Psu, PartKinds.Network, PartKinds.Gpu], server.MissingKinds);
        Assert.Contains("Power unit, Network unit, GPU module", _game.GetPowerProblem(server));

        PartId[] parts = [Module(PartKinds.Psu, 3), Module(PartKinds.Network), Module(PartKinds.Gpu), Module(PartKinds.Gpu, 1), Module(PartKinds.Ram), Module(PartKinds.Ssd), Module(PartKinds.Cpu)];
        double storage = _game.StorageTotal;
        _game.State.Inventory.AddRange(parts);
        foreach (PartId part in parts)
        {
            Assert.True(_game.Install(server, part));
        }

        Assert.True(server.IsComplete && !server.Bays.Contains(null) && _game.SwitchPc(server, true));
        Assert.Equal(8.8e9 + 33e9, _game.GetVram([server]), 0);
        Assert.Equal(17.6e9, _game.GetRam([server]), 0);
        Assert.Equal(storage + 132e9, _game.StorageTotal, 0);
        Assert.True(_game.GetTokensPerSecond(1e10, server) > 0);

        // A full rack replaces the weakest module of the same kind.
        _game.SwitchPc(server, false);
        PartId better = Module(PartKinds.Gpu, 2);
        _game.State.Inventory.Add(better);
        Assert.True(_game.IsImprovement(server, better));
        Assert.True(_game.Install(server, better));
        Assert.Equal([1, 2], server.GetParts(PartKinds.Gpu).Select(gpu => gpu.Tier).Order());
        Assert.Equal([Module(PartKinds.Gpu)], _game.State.Inventory);

        // Modules can be taken out, and another kind only fits into an empty bay.
        int bay = server.Bays.IndexOf(Module(PartKinds.Cpu));
        Assert.False(_game.Remove(server, PartKinds.Ram, bay));
        Assert.True(_game.Remove(server, PartKinds.Cpu, bay));
        Assert.True(_game.Install(server, Module(PartKinds.Gpu)));
        Assert.Contains("full", _game.GetInstallProblem(server, Module(PartKinds.Cpu)));
        Assert.Equal(server.AllParts, Game.Load(TestGames.Data, _game.Save()).State.Pcs[1].AllParts);
    }

    [Fact]
    public void BetterNetworkLosesLessSpeed()
    {
        Pc server = TestGames.AddMachine(_game, 0, 1, PartForms.Server);
        Assert.Equal(1, _game.GetNetworkSpeed(server));
        Pc full = TestGames.AddMachine(_game, 0, Pc.BayCount, PartForms.Server);
        double before = _game.GetNetworkSpeed(full);
        Assert.InRange(before, 0.7, 0.8);
        full.Parts[PartKinds.Network] = new PartId(PartKinds.Network, 6, 0, PartForms.Server);
        Assert.InRange(_game.GetNetworkSpeed(full), 0.95, 1);
        Assert.Equal("Stratorack N7", _game.Parts.Get(full.Parts[PartKinds.Network]).Name);
    }

    [Fact]
    public void RsiReadsAsFastAsItsModel()
    {
        AiModel model = TestGames.Train(_game, 5000);
        Pc weak = TestGames.AddMachine(_game, 0);
        Pc strong = TestGames.AddMachine(_game, 4);
        double slow = _game.GetRsiReadingSeconds(model, weak);
        Assert.True(_game.GetRsiReadingSeconds(model, strong) < slow / 3);
        // A model that fills the VRAM of its machine needs about as long as before.
        model.Parameters = 10_000;
        Assert.InRange(_game.GetRsiReadingSeconds(model, First), 4, 10);

        int CountRatings(Pc pc)
        {
            TestGames.Start(_game, 9000);
            Assert.True(_game.StartRsi(model, pc, []));
            TestGames.Wait(_game, 120);
            int count = _game.State.Run!.RatingCount;
            _game.StopJob(pc);
            _game.FinishTraining();
            _game.DiscardFinishedModel();
            return count;
        }

        Pc third = TestGames.AddMachine(_game, 5);
        int slowly = CountRatings(weak);
        int quickly = CountRatings(strong);
        Assert.Equal(MachineJobType.Free, third.Job.Type);
        Assert.True(quickly > slowly * 1.5, $"{quickly} instead of {slowly}");
    }

    [Fact]
    public void ServerHoldsMoreThanAPcButNeedsMuchMorePower()
    {
        _game.State.BestParameters = 1e10;
        Pc pc = TestGames.AddMachine(_game, _game.GetHighestTier(PartKinds.Gpu), 4);
        Pc server = TestGames.AddMachine(_game, _game.GetHighestTier(PartKinds.Gpu, PartForms.Server), Pc.BayCount, PartForms.Server);
        Assert.True(_game.GetVram([server]) > 1.5 * _game.GetVram([pc]));
        Assert.True(_game.GetPcWatts(server) > 2.5 * _game.GetPcWatts(pc));
    }

    [Theory]
    [InlineData(PartForms.Pc)]
    [InlineData(PartForms.Server)]
    public void EveryBrandIsReallyDifferent(string form)
    {
        foreach (string kind in form == PartForms.Server ? PartKinds.OfServers : PartKinds.All)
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
        Pc server = TestGames.AddMachine(_game, 0, Pc.BayCount, PartForms.Server);
        Assert.True(_game.StartTraining(9000, TestGames.FirstMix(_game), _game.State.Tokenizers[0], First));
        Assert.True(_game.StartRsi(model, second, ["letters"]));
        Assert.True(_game.StartTokenSearch(model, server));
        string saved = _game.Save();
        Game loaded = Game.Load(TestGames.Data, saved);
        Assert.Equal(saved, loaded.Save());
        Assert.Equal([MachineJobType.Training, MachineJobType.Rsi, MachineJobType.TokenSearch], loaded.State.Pcs.Select(pc => pc.Job.Type));
        Assert.Same(loaded.State.Pcs[1], loaded.RsiMachine);
        Assert.Equal(Pc.BayCount, loaded.State.Pcs[2].Bays.Count);
        TestGames.Wait(loaded, 60);
        Assert.True(loaded.State.Run!.RatingCount > 0);
        Assert.Equal(["letters"], loaded.State.Run.Skills.Keys);
    }
}
