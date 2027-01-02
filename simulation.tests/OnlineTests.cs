using System.Reflection;
using System.Text;
using System.Text.Json.Serialization;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Language;
using TrainYourAI.Simulation.Online;
using TrainYourAI.Simulation.Training;

namespace TrainYourAI.Simulation.Tests;

/// <summary>Several players in one game, without a network: commands go to the host, updates come back.</summary>
public class OnlineTests
{
    private readonly Table _table = new(TestGames.Create());

    private Game Host => _table.Host;

    private Game Guest => _table.Guests[0];

    // ---------- commands ----------

    /// <summary>Every command once as a guest. A new kind of command has to be added here.</summary>
    [Fact]
    public void AGuestCanDoEverything()
    {
        MakeRich(Host);
        _table.Synchronize();
        var gpu = new PartId(PartKinds.Gpu, 0, 0);
        var ram = new PartId(PartKinds.Ram, 0, 0);

        // Shop, package and hardware.
        Assert.True(Guest.Buy(gpu));
        Assert.True(Guest.Buy(ram));
        string dataset = Guest.GetOfferedDatasets().First(offered => !Guest.OwnsDataset(offered.Id)).Id;
        Assert.True(Guest.BuyDataset(dataset));
        Assert.True(Guest.BuyFuse());
        Assert.True(Guest.BuyCooling());
        Assert.True(Guest.BuyPlace());
        Assert.True(Guest.BuyGarage());
        _table.Synchronize();
        Assert.Equal(5, Guest.State.Orders.Count);
        Assert.Equal(1, Guest.State.GarageLevel);
        _table.Wait(Host.Data.Balance.DeliverySeconds + Host.Data.Balance.DownloadSeconds + 1);
        Assert.Equal([gpu, ram], Guest.State.Package);
        Assert.True(Guest.OwnsDataset(dataset));
        Assert.Equal((1, 1), (Guest.State.FuseLevel, Guest.State.CoolingLevel));
        Guest.Unpack();
        _table.Synchronize();
        Assert.Equal([gpu, ram], Guest.State.Inventory);

        Pc pc = Guest.State.Pcs[0];
        Assert.True(Guest.SwitchPc(pc, false));
        _table.Synchronize();
        Assert.False(Host.State.Pcs[0].IsOn);
        Assert.True(Guest.Remove(pc, PartKinds.Gpu, 0));
        _table.Synchronize();
        Assert.Null(pc.Gpus[0]);
        Assert.True(Guest.Install(pc, gpu, 0));
        _table.Synchronize();
        Assert.Equal(gpu, pc.Gpus[0]);
        double money = Host.State.Money;
        Assert.True(Guest.Sell(gpu));
        _table.Synchronize();
        Assert.True(Host.State.Money > money);
        Assert.True(Guest.SwitchPc(pc, true));
        _table.Synchronize();
        Host.State.IsFuseTripped = true;
        _table.Synchronize();
        Guest.ResetFuse();
        _table.Synchronize();
        Assert.False(Guest.State.IsFuseTripped);
        Assert.True(Guest.IsRunning(pc), Guest.GetPowerProblem(pc));

        // Tokenizers.
        Guest.CreateTokenizer();
        _table.Synchronize();
        Guest.CopyTokenizer(Guest.State.Tokenizers[0]);
        _table.Synchronize();
        Assert.Equal(3, Guest.State.Tokenizers.Count);
        Assert.Equal(Host.State.Tokenizers.Select(tokenizer => tokenizer.Name), Guest.State.Tokenizers.Select(tokenizer => tokenizer.Name));
        Assert.True(Guest.DeleteTokenizer(Guest.State.Tokenizers[1]));
        _table.Synchronize();
        Tokenizer own = Guest.State.Tokenizers[1];
        Guest.ToggleTokenizerDataset(own, dataset);
        _table.Synchronize();
        Assert.Contains(dataset, own.DatasetIds);
        Host.State.Tokenizers[1].Tokens.Add("qq");
        _table.Synchronize();
        Guest.DeleteToken(own, "qq");
        _table.Synchronize();
        Assert.DoesNotContain("qq", own.Tokens);
        TokenPage page = Guest.OpenTokenPage(own);
        _table.Synchronize();
        ChooseAnyPair(Guest, page);
        _table.Synchronize();
        Assert.NotNull(page.Target);
        page.Cancel();
        _table.Synchronize();
        Assert.Null(page.Target);
        string text = Join(page);
        page.ShowNewText();
        _table.Synchronize();
        Assert.NotEqual(text, Join(page));
        ChooseAnyPair(Guest, page);
        _table.Synchronize();
        FindAll(page);
        Assert.True(Guest.CanMarkWords);
        int word = page.Words.FindIndex(parts => parts.Count is > 2 and < 6);
        Assert.True(Guest.ClickWord(new TokenPlace(word, 0)));
        _table.Synchronize();
        Assert.True(page.MarkedWord != null || page.LastCompleted != null);

        // Jobs, market and models.
        AiModel model = Guest.State.Models[0];
        pc = Guest.State.Pcs[0];
        Assert.True(Guest.StartRsi(model, pc, [], 5, 50));
        _table.Synchronize();
        Assert.Equal((MachineJobType.Rsi, 5, 50), (pc.Job.Type, pc.Job.TestEvery, pc.Job.TargetIndex));

        // The host changes something else before the guest has seen it, both changes stay.
        Assert.True(Host.ChangeRsi(Host.State.Pcs[0], testEvery: 20));
        Assert.True(Guest.ChangeRsi(pc, targetIndex: 70));
        _table.Synchronize();
        Assert.Equal((20, 70), (pc.Job.TestEvery, pc.Job.TargetIndex));

        // A start that comes too late does not replace the RSI of somebody else.
        Assert.False(Host.Execute(new StartRsi(model.Id, 0, [], 0, 0), 1));
        Assert.Equal((20, 70), (Host.State.Pcs[0].Job.TestEvery, Host.State.Pcs[0].Job.TargetIndex));
        Guest.StopJob(pc);
        _table.Synchronize();
        Assert.False(Host.ChangeRsi(Host.State.Pcs[0], testEvery: 5));
        _table.Synchronize();
        Assert.True(Guest.StartTokenSearch(model, pc));
        _table.Synchronize();
        Assert.Equal(MachineJobType.TokenSearch, pc.Job.Type);
        Guest.StopJob(pc);
        _table.Synchronize();
        Assert.True(Guest.StartTokenOptimize(pc), Guest.GetTokenOptimizeProblem(pc));
        _table.Synchronize();
        Assert.Equal(MachineJobType.TokenOptimize, pc.Job.Type);
        Guest.StopJob(pc);
        _table.Synchronize();
        Guest.SetLayerBits(model, 3, 8);
        _table.Synchronize();
        Assert.Equal(8, model.LayerBits[3]);
        Assert.True(Guest.ReleaseModel(model));
        _table.Synchronize();
        Assert.True(model.WasReleased);
        Host.State.Contracts.Add(new HostingContract { Id = 900, ModelId = model.Id, Duration = 300, Payout = 5, ExpiresIn = 500, MinTokensPerSecond = 1 });
        _table.Synchronize();
        Assert.True(Guest.StartContract(Guest.State.Contracts[0], pc), Guest.GetContractProblem(Guest.State.Contracts[0], pc));
        _table.Synchronize();
        Assert.Equal(MachineJobType.Contract, pc.Job.Type);
        Guest.StopJob(pc);
        Assert.True(Guest.DeleteModel(Guest.State.Models[1]));
        _table.Synchronize();
        Assert.Single(Guest.State.Models);

        // Training, with every kind of task.
        Assert.True(Guest.StartTraining(2000, TestGames.FirstMix(Guest), own));
        _table.Synchronize();
        var random = new Random(3);
        var seen = new HashSet<TaskType>();
        for (int number = 0; number < 40; number++)
        {
            if (number % 4 == 3 && Host.State.Run!.FocusId != null)
            {
                // Such a small model gets no tasks of this kind yet.
                Host.State.Run.Suggestions = [new RatingTask { Type = TaskType.FindMistake, Prompt = "?", Answers = [new("one two three", 0)], MistakeWord = 1 }];
                Host.State.Run.Turn++;
                _table.Synchronize();
            }

            SendPrompt(Guest, random);
            TaskType type = Host.CurrentTask!.Type;
            FinishWriting();
            if (type == TaskType.SortAnswers && seen.Contains(type))
            {
                Guest.PlaceAnswer(2);
                _table.Synchronize();
                Guest.TakeAnswerBack();
                _table.Synchronize();
                Assert.Empty(Guest.CurrentTask!.Order);
                foreach (int index in new[] { 1, 0, 2 })
                {
                    Guest.PlaceAnswer(index);
                    _table.Synchronize();
                }
            }
            else
            {
                TestGames.Answer(Guest, random.Next(3));
            }

            seen.Add(type);
            _table.Synchronize();
            Assert.Null(Guest.CurrentTask);
            Assert.Equal(number + 1, Guest.State.Run!.RatingCount);
        }

        Assert.Equal(4, seen.Count);
        Assert.True(Guest.StartTest());
        _table.Synchronize();
        _table.Wait(50);
        Assert.NotNull(Guest.State.Run!.LastTest);
        Assert.True(Guest.FinishTraining());
        _table.Synchronize();
        Guest.KeepModel();
        _table.Synchronize();
        Assert.Equal(2, Guest.State.Models.Count);
        Assert.True(Guest.StartTraining(1000, TestGames.FirstMix(Guest), own));
        _table.Synchronize();
        Assert.True(Guest.FinishTraining());
        _table.Synchronize();
        Guest.DiscardFinishedModel();
        _table.Synchronize();
        Assert.Null(Host.State.FinishedModel);

        Type[] all = [.. typeof(GameCommand).GetCustomAttributes<JsonDerivedTypeAttribute>().Select(attribute => attribute.DerivedType)];
        Type[] commands = [.. typeof(GameCommand).Assembly.GetTypes().Where(type => type.IsSubclassOf(typeof(GameCommand)) && !type.IsAbstract)];
        Assert.Equal(commands.Select(type => type.Name).Order(), all.Select(type => type.Name).Order());
        Assert.Empty(all.Except(_table.Done).Select(type => type.Name));
    }

    /// <summary>A guest never changes anything alone, not even for a moment.</summary>
    [Fact]
    public void NothingChangesBeforeTheHostHasDoneIt()
    {
        MakeRich(Host);
        _table.Synchronize();
        while (Guest.TakeEvent() != null)
        {
        }

        ulong before = Guest.GetSharedChecksum();
        Guest.Buy(new PartId(PartKinds.Gpu, 0, 0));
        Guest.BuyPlace();
        Guest.BuyGarage();
        Guest.SwitchPc(Guest.State.Pcs[0], false);
        Guest.CreateTokenizer();
        Guest.ToggleTokenizerDataset(Guest.State.Tokenizers[0], Guest.State.DatasetIds[0]);
        Guest.DeleteModel(Guest.State.Models[0]);
        Guest.StartTraining(1000, TestGames.FirstMix(Guest), Guest.State.Tokenizers[0]);
        Guest.Step(10);
        Assert.Equal(before, Guest.GetSharedChecksum());
        Assert.Null(Guest.TakeEvent());
    }

    // ---------- several players at once ----------

    [Fact]
    public void TwoClicksDoNotBuyTwoLevels()
    {
        MakeRich(Host);
        _table.AddGuest();
        _table.Synchronize();
        int pcs = Host.State.Pcs.Count;
        double money = Host.State.Money;
        foreach (Game guest in _table.Guests)
        {
            Assert.True(guest.BuyPlace());
            Assert.True(guest.BuyFuse());
            Assert.True(guest.BuyGarage());
        }

        double price = Host.NextPlace!.Price + Host.NextFuse!.Price + Host.NextGarage!.Price;
        _table.Synchronize();
        Assert.Equal(1, Host.State.GarageLevel);
        Assert.Equal(pcs + 1, Host.State.Pcs.Count);
        Assert.Equal(money - price, Host.State.Money, 3);
        Assert.All(_table.Guests, guest => Assert.Single(guest.State.Orders));
    }

    [Fact]
    public void TheFirstRatingCounts()
    {
        _table.AddGuest();
        TestGames.Start(Host, 2000);
        _table.Synchronize();
        SendPrompt(Guest, new Random(1));
        FinishWriting();
        TestGames.Answer(_table.Guests[0], 2);
        TestGames.Answer(_table.Guests[1], 0);
        _table.Synchronize();
        Assert.Equal((1, 1), (Host.State.Run!.RatingCount, Host.State.Run.Streak));

        // Also with the next prompts already open, a late click must not choose one of them.
        Guest.SendPrompt(0);
        _table.Guests[1].SendPrompt(1);
        RatingTask first = Host.SuggestedPrompts[0];
        _table.Synchronize();
        Assert.Same(first, Host.CurrentTask);
    }

    [Fact]
    public void TwoPlayersCannotGiveTheSamePlace()
    {
        _table.AddGuest();
        TestGames.Start(Host, 2000);
        Host.ChooseFocus(Host.GetFocuses(Host.State.Run!)[0].Id);
        Host.State.Run!.Suggestions = [new RatingTask { Type = TaskType.SortAnswers, Prompt = "?", Answers = [new("a", 0), new("b", 2), new("c", 1)] }];
        Host.SendPrompt(0);
        FinishWriting();
        _table.Guests[0].PlaceAnswer(1);
        _table.Guests[1].PlaceAnswer(0);
        _table.Synchronize();
        Assert.All(_table.Guests, guest => Assert.Equal([1], guest.CurrentTask!.Order));
    }

    [Fact]
    public void PartsAreNotReplacedByAccident()
    {
        _table.AddGuest();
        var better = new PartId(PartKinds.Gpu, 1, 0);
        var best = new PartId(PartKinds.Gpu, 1, 1);
        Host.SwitchPc(Host.State.Pcs[0], false);
        Host.State.Inventory.AddRange([better, best]);
        _table.Synchronize();
        Assert.True(_table.Guests[0].Install(_table.Guests[0].State.Pcs[0], better, 0));
        Assert.True(_table.Guests[1].Install(_table.Guests[1].State.Pcs[0], best, 0));
        _table.Synchronize();
        Assert.Equal(better, Host.State.Pcs[0].Gpus[0]);
        Assert.Contains(best, Host.State.Inventory);

        // The other one still sees the old card and takes it out.
        Assert.False(Host.Execute(new RemovePart(0, 0, new PartId(PartKinds.Gpu, 0, 0)), 1));
        Assert.Equal(better, Host.State.Pcs[0].Gpus[0]);
    }

    [Fact]
    public void AStoppedJobIsTheOneThePlayerSaw()
    {
        MakeRich(Host);
        Pc pc = Host.State.Pcs[0];
        Assert.True(Host.StartTokenSearch(Host.State.Models[0], pc));
        _table.Synchronize();
        Guest.StopJob(Guest.State.Pcs[0]);
        Host.StopJob(pc);
        Assert.True(Host.StartRsi(Host.State.Models[0], pc, []));
        _table.Synchronize();
        Assert.Equal(MachineJobType.Rsi, Guest.State.Pcs[0].Job.Type);
    }

    // ---------- pages of the tokenizer ----------

    [Fact]
    public void PlayersWithTheSameTokenizerShareTheText()
    {
        _table.AddGuest();
        TokenPage own = Host.OpenTokenPage(Host.State.Tokenizers[0]);
        TokenPage first = _table.Guests[0].OpenTokenPage(_table.Guests[0].State.Tokenizers[0]);
        TokenPage second = _table.Guests[1].OpenTokenPage(_table.Guests[1].State.Tokenizers[0]);
        _table.Synchronize();
        Assert.Equal(Join(own), Join(first));

        // Everybody selects the first token alone.
        TokenPlace place = FindPair(first);
        _table.Guests[0].ClickToken(place);
        _table.Synchronize();
        Assert.Equal(place, first.Selected);
        Assert.Null(own.Selected);
        Assert.Null(second.Selected);

        int clicks = 0;
        own.Clicked += _ => clicks++;
        _table.Guests[0].ClickToken(place with { Index = place.Index + 1 });
        _table.Synchronize();
        Assert.NotNull(own.Target);
        Assert.Equal(own.Target, second.Target);
        Assert.Equal(0, clicks);

        // Both search, and everybody hears about the finished token once.
        var completed = new List<string>();
        first.Completed += completed.Add;
        second.Completed += completed.Add;
        string target = own.Target;
        for (int click = 0; own.Target != null; click++)
        {
            Assert.True(click < 200);
            TokenPlace found = second.FindPlaces()[^1];
            _table.Guests[click % 2].ClickToken(found);
            _table.Synchronize();
        }

        Assert.Equal([target, target], completed);
        Assert.Contains(target, second.Tokenizer.Tokens);
    }

    [Fact]
    public void ALateClickOnAFoundPlaceDoesNoHarm()
    {
        _table.AddGuest();
        Tokenizer tokenizer = Host.State.Tokenizers[0];
        TokenPage own = Host.OpenTokenPage(tokenizer);
        TokenPage[] pages = [.. _table.Guests.Select(guest => guest.OpenTokenPage(guest.State.Tokenizers[0]))];
        _table.Synchronize();
        ChooseAnyPair(Host, own);
        _table.Synchronize();
        TokenPlace place = pages[0].FindPlaces()[0];
        int hits = own.Hits;
        _table.Guests[0].ClickToken(place);
        _table.Guests[1].ClickToken(place);
        _table.Synchronize();
        Assert.InRange(own.Hits, hits + 1, hits + 2);
        Assert.True(own.Combo >= 1, "a late click must not end the combo");

        // A place that is really wrong does.
        TokenPlace wrong = FindWrong(pages[0]);
        _table.Guests[0].ClickToken(wrong);
        Assert.Equal(wrong, pages[0].Wrong);
        _table.Synchronize();
        Assert.Equal(0, own.Combo);
        Assert.Null(own.Wrong);
    }

    [Fact]
    public void EveryTokenizerHasItsOwnPageAsLongAsSomebodyLooksAtIt()
    {
        Host.CreateTokenizer();
        _table.Synchronize();
        TokenPage own = Host.OpenTokenPage(Host.State.Tokenizers[0]);
        Guest.OpenTokenPage(Guest.State.Tokenizers[1]);
        _table.Synchronize();
        Assert.Same(own, Host.OpenTokenPage(Host.State.Tokenizers[0]));
        Assert.NotNull(Host.GetTokenPage(Host.State.Tokenizers[1]));
        Guest.OpenTokenPage(Guest.State.Tokenizers[0]);
        _table.Synchronize();
        Assert.Null(Host.GetTokenPage(Host.State.Tokenizers[1]));
        Assert.Equal(Join(own), Join(Guest.GetTokenPage(Guest.State.Tokenizers[0])!));

        Host.OpenTokenPage(Host.State.Tokenizers[1]);
        Host.RemovePlayer(1);
        Assert.Null(Host.GetTokenPage(Host.State.Tokenizers[0]));
    }

    // ---------- the copy ----------

    [Fact]
    public void ObjectsOfTheCopyStayTheSame()
    {
        MakeRich(Host);
        TestGames.Start(Host, 2000);
        Host.Buy(new PartId(PartKinds.Ram, 0, 0));
        _table.Synchronize();
        SendPrompt(Host, new Random(1));
        _table.Synchronize();
        (Pc pc, MachineJob job, Order order, AiModel model, TrainingRun run, RatingTask task) =
            (Guest.State.Pcs[0], Guest.State.Pcs[0].Job, Guest.State.Orders[0], Guest.State.Models[0], Guest.State.Run!, Guest.CurrentTask!);
        double left = order.SecondsLeft;
        Host.Step(1);
        _table.Synchronize();
        Assert.Same(pc, Guest.State.Pcs[0]);
        Assert.Same(job, pc.Job);
        Assert.Same(order, Guest.State.Orders[0]);
        Assert.Same(model, Guest.State.Models[0]);
        Assert.Same(run, Guest.State.Run);
        Assert.Same(task, Guest.CurrentTask);
        Assert.True(order.SecondsLeft < left && task.WrittenTokens > 0);

        FinishWriting();
        TestGames.Answer(Host, 2);
        _table.Synchronize();
        Assert.Null(run.Task);
        Assert.NotEmpty(run.Suggestions);
    }

    [Fact]
    public void AMissingUpdateIsNoticedAndRepaired()
    {
        Host.Step(1);
        _table.Sender.CreateUpdate();
        Host.State.Money += 5;
        Assert.False(Guest.Apply(_table.Sender.CreateUpdate()));
        Assert.True(Guest.Apply(_table.Sender.CreateFull()));
        _table.Synchronize();

        // Something changed the copy although nothing may do that.
        Guest.State.Tokenizers[0].Tokens.Add("wrong");
        Assert.False(Guest.Apply(_table.Sender.CreateUpdate(withChecksum: true)));
        Assert.True(Guest.Apply(_table.Sender.CreateFull()));
        _table.Synchronize();
    }

    /// <summary>Values that are null are not sent, also not in a full state. The copy must not keep what it had before.</summary>
    [Fact]
    public void AFullStateAlsoClearsValues()
    {
        Guest.State.Trend = new Trend { Kind = "story", SecondsLeft = 50 };
        Guest.State.Pcs[0].Job.ModelId = 7;
        Guest.State.Pcs[0].Job.LastToken = "old";
        Assert.False(Guest.Apply(_table.Sender.CreateUpdate(withChecksum: true)));
        Assert.True(Guest.Apply(_table.Sender.CreateFull()));
        Assert.Null(Guest.State.Trend);
        Assert.Null(Guest.State.Pcs[0].Job.ModelId);
        Assert.Null(Guest.State.Pcs[0].Job.LastToken);
        _table.Synchronize();
    }

    [Fact]
    public void GuestsHearWhatHappens()
    {
        Host.State.Money = 1e6;
        Host.Buy(new PartId(PartKinds.Ram, 0, 0));
        _table.Synchronize();
        Assert.Equal(GameEventType.Purchase, Guest.TakeEvent()?.Type);
        Assert.Equal(GameEventType.Purchase, Host.TakeEvent()?.Type);
        Assert.Null(Guest.TakeEvent());
    }

    /// <summary>What only the players of this moment need must not change the save games.</summary>
    [Fact]
    public void ASaveGameOfTheHostCanBeLoaded()
    {
        MakeRich(Host);
        TestGames.Start(Host, 2000);
        Host.Buy(new PartId(PartKinds.Ram, 0, 0));
        Game loaded = Game.Load(TestGames.Data, Host.Save());
        Assert.Equal(Host.Save(), loaded.Save());

        // Save games of older versions have no ids for orders and trainings.
        string old = Host.Save().Replace($"\"Id\":{Host.State.Run!.Id},\"Kind\"", "\"Kind\"").Replace($"\"Id\":{Host.State.Orders[0].Id},", "");
        loaded = Game.Load(TestGames.Data, old);
        Assert.True(loaded.State.Run!.Id > 0 && loaded.State.Orders[0].Id > 0 && loaded.State.Run.Id != loaded.State.Orders[0].Id);
    }

    // ---------- bad data ----------

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("{\"$\":\"hack\"}")]
    [InlineData("{\"$\":\"buy\"}")]
    [InlineData("{\"$\":\"buy\",\"Part\":null}")]
    [InlineData("{\"$\":\"buy\",\"Part\":{\"Kind\":null,\"Tier\":0,\"Brand\":0}}")]
    [InlineData("{\"$\":\"train\",\"Parameters\":\"many\",\"Mix\":{},\"Tokenizer\":1,\"Pc\":0}")]
    [InlineData("{\"$\":\"switch\",\"Pc\":99999999999,\"IsOn\":true}")]
    public void RubbishIsNoCommand(string text) =>
        Assert.Null(OnlineMessage.Read([0, .. Encoding.UTF8.GetBytes($"{{\"$\":\"command\",\"Command\":{text}}}")], OnlineMessage.LongestFromGuest));

    /// <summary>Commands with random values never throw and never leave a state that cannot be played on.</summary>
    [Fact]
    public void WrongValuesDoNoHarm()
    {
        MakeRich(Host);
        TestGames.Start(Host, 2000);
        Host.OpenTokenPage(Host.State.Tokenizers[0]);
        var random = new Random(5);
        Type[] types = [.. typeof(GameCommand).GetCustomAttributes<JsonDerivedTypeAttribute>().Select(attribute => attribute.DerivedType)];
        for (int round = 0; round < 400; round++)
        {
            foreach (Type type in types)
            {
                ParameterInfo[] parameters = type.GetConstructors()[0].GetParameters();
                var command = (GameCommand)Activator.CreateInstance(type, [.. parameters.Select(parameter => MakeValue(parameter, random))])!;
                Host.Execute(command, 1);
            }

            Host.Step(0.1);
        }

        _table.Synchronize();
        Assert.True(double.IsFinite(Host.State.Money) && Host.State.Money >= 0);
        Assert.NotEmpty(Host.State.Tokenizers);
        Game.Load(TestGames.Data, Host.Save()).Step(1);
    }

    private object? MakeValue(ParameterInfo parameter, Random random)
    {
        string[] words = ["", "gpu", "case", "psu", "network", "pc", "server", "general", "smalltalk", "a", "th", Host.State.DatasetIds[0], "\u0000"];
        int Number() => random.Next(4) switch { 0 => random.Next(-3, 15), 1 => int.MaxValue, 2 => int.MinValue, _ => random.Next(0, 3) };
        string Word() => words[random.Next(words.Length)];
        double Real() => random.Next(5) switch { 0 => double.NaN, 1 => double.PositiveInfinity, 2 => -1, 3 => 1e300, _ => 1500 };
        PartId Part() => new(Word(), Number(), Number(), Word());
        Type type = parameter.ParameterType;
        return type == typeof(int) ? parameter.Name switch
            {
                "Run" when random.Next(4) > 0 => Host.State.Run?.Id ?? 0,
                "Turn" when random.Next(4) > 0 => Host.State.Run?.Turn ?? 0,
                "Tokenizer" when random.Next(4) > 0 => 1,
                "Model" when random.Next(4) > 0 => Host.State.Models.FirstOrDefault()?.Id ?? 0,
                _ => Number(),
            }
            : type == typeof(int?) ? random.Next(2) == 0 ? null : Number()
            : type == typeof(double?) ? random.Next(2) == 0 ? null : Real()
            : type == typeof(bool) ? random.Next(2) == 0
            : type == typeof(double) ? Real()
            : type == typeof(string) ? Word()
            : type == typeof(PartId) ? parameter.Name == "Old" && random.Next(2) == 0 ? null : Part()
            : type == typeof(MachineJobType) ? (MachineJobType)random.Next(-1, 8)
            : type == typeof(TokenPlace) ? new TokenPlace(Number(), Number())
            : type == typeof(List<string>) ? new List<string> { Word(), Word() }
            : type == typeof(List<int>) ? Enumerable.Range(0, random.Next(5)).Select(_ => Number()).ToList()
            : type == typeof(Dictionary<string, double>) ? new Dictionary<string, double> { [Word()] = Real() }
            : throw new NotSupportedException($"no value for {type}");
    }

    // ---------- helpers ----------

    /// <summary>Enough of everything: money, two models, all sizes unlocked.</summary>
    private static void MakeRich(Game game)
    {
        game.State.Money = 1e12;
        game.State.BestParameters = 1e12;
        for (int number = 0; number < 2; number++)
        {
            TestGames.Start(game, 1000);
            game.State.Run!.General = 0.8;
            game.FinishTraining();
            game.KeepModel();
        }

        game.State.BestParameters = 1e12;
        Pc pc = game.State.Pcs[0];
        pc.Parts[PartKinds.Ram] = new PartId(PartKinds.Ram, 12, 0);
        pc.Parts[PartKinds.Ssd] = new PartId(PartKinds.Ssd, 6, 0);
    }

    private void SendPrompt(Game game, Random random)
    {
        if (game.State.Run!.FocusId == null)
        {
            var focuses = game.GetFocuses(game.State.Run);
            game.ChooseFocus(focuses[random.Next(focuses.Count)].Id);
            _table.Synchronize();
        }

        game.SendPrompt(random.Next(game.SuggestedPrompts.Count));
        _table.Synchronize();
    }

    private void FinishWriting()
    {
        Host.CurrentTask!.WrittenTokens = 1e6;
        _table.Synchronize();
    }

    private static string Join(TokenPage page) => string.Join(' ', page.Words.Select(word => string.Join('|', word)));

    private static TokenPlace FindPair(TokenPage page)
    {
        // A common pair, so it is not found completely by the first click.
        return page.Words.SelectMany((word, index) => Enumerable.Range(0, Math.Max(0, word.Count - 1)).Select(first => new TokenPlace(index, first)))
            .GroupBy(place => (page.Words[place.Word][place.Index], page.Words[place.Word][place.Index + 1]))
            .MaxBy(group => group.Count())!.First();
    }

    private static TokenPlace FindWrong(TokenPage page)
    {
        TokenPlace[] right = [.. page.FindPlaces().SelectMany(place => new[] { place, place with { Index = place.Index + 1 } })];
        return page.Words.SelectMany((word, index) => Enumerable.Range(0, word.Count).Select(part => new TokenPlace(index, part))).First(place => !right.Contains(place));
    }

    private static void ChooseAnyPair(Game game, TokenPage page)
    {
        TokenPlace place = FindPair(page);
        game.ClickToken(place);
        game.ClickToken(place with { Index = place.Index + 1 });
    }

    private void FindAll(TokenPage page)
    {
        for (int click = 0; page.Target != null; click++)
        {
            Assert.True(click < 200);
            Guest.ClickToken(page.FindPlaces()[0]);
            _table.Synchronize();
        }
    }

    /// <summary>A host and its guests. Commands and updates only arrive when the test says so, and as bytes as in a real network.</summary>
    private sealed class Table
    {
        private readonly Queue<(GameCommand Command, int Player)> _commands = new();

        public Table(Game host)
        {
            Host = host;
            Sender = new StateSender(host);
            AddGuest();
        }

        public Game Host { get; }

        public StateSender Sender { get; }

        public List<Game> Guests { get; } = [];

        /// <summary>The kinds of commands that have worked.</summary>
        public HashSet<Type> Done { get; } = [];

        public void AddGuest()
        {
            int player = Guests.Count + 1;
            Guests.Add(Game.CreateCopy(
                TestGames.Data, TestGames.Transfer(new StateMessage(Sender.CreateFull())).Update, command => _commands.Enqueue((command, player))));
        }

        public void Synchronize()
        {
            while (_commands.TryDequeue(out var next))
            {
                GameCommand command = TestGames.Transfer(new CommandMessage(next.Command)).Command;
                if (Host.Execute(command, next.Player))
                {
                    Done.Add(command.GetType());
                }
            }

            var update = new StateMessage(Sender.CreateUpdate(withChecksum: true));
            Assert.All(Guests, guest => Assert.True(guest.Apply(TestGames.Transfer(update).Update), "the copy is different"));
            Assert.All(Guests, guest => Assert.Equal(Host.GetSharedChecksum(), guest.GetSharedChecksum()));
        }

        public void Wait(double seconds)
        {
            for (double time = 0; time < seconds; time += 0.5)
            {
                Host.Step(0.5);
            }

            Synchronize();
        }
    }
}
