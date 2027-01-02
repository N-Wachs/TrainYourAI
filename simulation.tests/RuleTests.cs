using TrainYourAI.Simulation.Data;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Language;
using TrainYourAI.Simulation.Training;

namespace TrainYourAI.Simulation.Tests;

public class RuleTests(Xunit.Abstractions.ITestOutputHelper output)
{
    /// <summary>A result that is shown again after loading uses the same tests as the training before.</summary>
    [Theory]
    [InlineData("general", 9000, false)]
    [InlineData("code", 9000, false)]
    [InlineData("code", 1e9, true)]
    public void TestsBelongToFieldAndSize(string kind, double parameters, bool isSpecialist)
    {
        Game game = TestGames.Create();
        AiTest[] tests = [.. game.ChooseTests(kind, parameters).Select(TestGames.Data.GetTest)];
        Assert.Equal(Game.TestsPerRun, tests.Distinct().Count());
        Assert.Equal(tests.OrderBy(test => test.Difficulty), tests);
        // A small specialist cannot build sentences yet, so it gets the usual tests.
        AiTest[] own = [.. TestGames.Data.Balance.Tests.Where(test => TestGames.Data.GetModelKind(kind).Focuses.Contains(test.Focus))];
        Assert.Equal(isSpecialist ? own : [], own.Intersect(tests));
    }

    private readonly Game _game = TestGames.Create();
    private readonly Random _random = new(5);

    // ---------- training ----------

    [Fact]
    public void ModelOnlyLearnsFromRatings()
    {
        TestGames.Start(_game, 5000);
        for (int step = 0; step < 6000; step++)
        {
            _game.Step(0.1);
        }

        Assert.Equal(0, _game.State.Run!.General);
    }

    [Fact]
    public void FifteenGoodRatingsReachAlmostTheCeiling()
    {
        TestGames.Start(_game, 5000);
        TestGames.Rate(_game, 15, 1, _random);
        Assert.InRange(_game.GetQuality(_game.State.Run!), 0.78, 0.95);
        Assert.Equal(15, _game.State.Run!.Streak);
    }

    [Fact]
    public void BadRatingsLowerTheQualityAndCanBeMadeUp()
    {
        TestGames.Start(_game, 5000);
        TestGames.Rate(_game, 10, 1, _random);
        double before = _game.GetQuality(_game.State.Run!);
        TestGames.SendAnyPrompt(_game, _random);
        _game.CurrentTask!.WrittenTokens = 1e6;
        TestGames.Answer(_game, 0);
        Assert.True(_game.GetQuality(_game.State.Run!) < before);
        Assert.Equal(0, _game.State.Run!.Streak);
        TestGames.Rate(_game, 4, 1, _random);
        Assert.True(_game.GetQuality(_game.State.Run!) > before);
    }

    [Fact]
    public void AnswersAreWrittenInTheTokensOfTheTokenizer()
    {
        const string text = "the other weather is better than the weather there";
        List<string> without = TokenizerRules.SplitText(text, []);
        List<string> with = TokenizerRules.SplitText(text, ["th", "the", "er", "ther"]);
        Assert.Equal(text, string.Concat(with));
        Assert.Equal([" is", " b", "e", "t", "t", "er"], TokenizerRules.SplitText("x is better", ["is", "er"]).Skip(1));
        Assert.True(with.Count < without.Count * 0.7);

        _game.State.Tokenizers[0].Tokens.AddRange(["er", "in"]);
        TestGames.Start(_game, 10_000);
        TestGames.SendAnyPrompt(_game, _random);
        RatingTask task = _game.CurrentTask!;
        _game.Step(1);
        Assert.Equal(25, task.WrittenTokens, 1);
        Assert.Equal(string.Concat(task.AnswerTokens[0].Take(25)), task.GetWrittenText(0));
    }

    [Theory]
    [InlineData(5_000)]
    [InlineData(1.2e9)]
    public void MeasuredSpeedFitsTheRealAnswers(double parameters)
    {
        string[] datasets = ["news", "internet"];
        Tokenizer tokenizer = _game.State.Tokenizers[0];
        tokenizer.DatasetIds = [.. datasets];
        _game.State.Pcs[0].Gpus[0] = new PartId(PartKinds.Gpu, 11, 0);
        _game.State.Pcs[0].Parts[PartKinds.Ssd] = new PartId(PartKinds.Ssd, 11, 0);
        _game.State.FuseLevel = 4;
        TokenPage page = _game.OpenTokenPage(tokenizer);
        while (tokenizer.Tokens.Count < 40)
        {
            FindBestPair(page);
            page.ShowNewText();
        }

        Assert.True(_game.StartTraining(parameters, datasets.ToDictionary(id => id, _ => 1.0), tokenizer));
        double letters = 0;
        double tokens = 0;
        for (int number = 0; number < 60; number++)
        {
            TestGames.SendAnyPrompt(_game, _random);
            letters += _game.CurrentTask!.Answers.Sum(answer => answer.Text.Count(letter => letter != ' '));
            tokens += _game.CurrentTask.AnswerTokens.Sum(answer => answer.Count);
            _game.CurrentTask.WrittenTokens = 1e6;
            TestGames.Answer(_game, 2);
        }

        output.WriteLine($"{parameters}: measured {_game.State.Run!.LettersPerToken:0.00}, real {letters / tokens:0.00}");
        Assert.InRange(letters / tokens / _game.State.Run.LettersPerToken, 0.8, 1.25);
    }

    [Fact]
    public void AnswerCannotBeRatedBeforeItIsWritten()
    {
        TestGames.Start(_game, 10_000);
        TestGames.SendAnyPrompt(_game, _random);
        TestGames.Answer(_game, 2);
        Assert.Equal(0, _game.State.Run!.RatingCount);
    }

    [Fact]
    public void ModelInRamIsFiveTimesSlower()
    {
        IReadOnlyList<Pc> pcs = _game.RunningPcs;
        Assert.Equal(1, _game.GetSlowness(10_000, pcs));
        Assert.Equal(3, _game.GetSlowness(20_000, pcs), 6);
        Assert.Equal(0, _game.GetTokensPerSecond(20_010, pcs));
    }

    [Fact]
    public void TaskTypesHaveOneClearSolution()
    {
        var tasks = new TaskMaker(TestGames.Data, _game.Speech, _random);
        foreach (var focus in TestGames.Data.Balance.Focuses)
        {
            for (int number = 0; number < 40; number++)
            {
                List<RatingTask> suggestions = tasks.CreateSuggestions(focus.Id, focus.FromStage, TestGames.FirstMix(_game));
                Assert.Equal(3, suggestions.Count);
                foreach (RatingTask task in suggestions)
                {
                    if (task.Type is TaskType.PickBest or TaskType.SortAnswers)
                    {
                        Assert.Equal([0, 1, 2], task.Answers.Select(answer => answer.Grade).Order());
                        Assert.Equal(3, task.Answers.Select(answer => answer.Text).Distinct().Count());
                    }
                    else if (task.Type == TaskType.FindMistake)
                    {
                        Assert.InRange(task.MistakeWord, 0, task.Answers[0].Text.Split(' ').Length - 1);
                    }
                }
            }
        }
    }

    [Fact]
    public void TestComparesWithTheOneBefore()
    {
        TestGames.Start(_game, 5000);
        TestGames.Rate(_game, 5, 1, _random);
        RunTest();
        TestGames.Rate(_game, 10, 1, _random);
        RunTest();
        Assert.True(_game.State.Run!.LastTest!.Index > _game.State.Run.PreviousTest!.Index);
        Assert.Equal(Game.TestsPerRun, _game.State.Run.LastTest.Scores.Count);
    }

    [Fact]
    public void FinishedModelKeepsItsTokenizer()
    {
        Tokenizer tokenizer = _game.State.Tokenizers[0];
        tokenizer.Tokens.AddRange(["th", "the", "er", "in", "an"]);
        AiModel model = Train(5000);
        double letters = model.LettersPerToken;
        _game.DeleteToken(tokenizer, "th");
        tokenizer.Tokens.Clear();
        Assert.Equal(letters, _game.State.Models[0].LettersPerToken);
    }

    [Fact]
    public void MixDecidesTheKind()
    {
        var mix = new Dictionary<string, double> { ["library"] = 65, ["code1"] = 35 };
        Assert.Equal("general", _game.GetKindOfMix(mix));
        mix["code1"] = 60;
        Assert.Equal("code", _game.GetKindOfMix(mix));
        Assert.Equal(TestGames.Data.GetDataset("library").Supports / (65 / 125.0), _game.GetDataLimit(mix), 0);
        Assert.True(_game.GetMixQuality(new Dictionary<string, double> { ["code1"] = 1 }) < 1);
    }

    [Fact]
    public void KindValueReachesFullBonusAtSeventyPercent()
    {
        Assert.Equal(1.4, _game.GetKindValue("code", new Dictionary<string, double> { ["library"] = 60, ["code1"] = 40 }), 6);
        Assert.Equal(1.7, _game.GetKindValue("code", new Dictionary<string, double> { ["library"] = 30, ["code1"] = 70 }), 6);
        Assert.Equal(1.7, _game.GetKindValue("code", new Dictionary<string, double> { ["library"] = 20, ["code1"] = 80 }), 6);
    }

    // ---------- storage ----------

    [Fact]
    public void OnlyThreeFullModelsFitAtTheStart()
    {
        for (int number = 0; number < 3; number++)
        {
            Train(20_000);
        }

        Assert.NotNull(_game.GetStartProblem(20_000, TestGames.FirstMix(_game)));
        Assert.True(_game.ReleaseModel(_game.State.Models[0]));
        _game.DeleteModel(_game.State.Models[0]);
        Assert.Empty(_game.State.Releases);
        Assert.Null(_game.GetStartProblem(20_000, TestGames.FirstMix(_game)));
    }

    // ---------- tokenizer ----------

    [Theory]
    [InlineData(20_000, 8)]
    [InlineData(200_000, 15)]
    [InlineData(300e9, 817)]
    public void TokenLimitGrowsWithMemory(double memory, int expected)
    {
        Assert.Equal(expected, _game.TokenizerRules.GetTokenLimit(memory));
    }

    [Fact]
    public void PairBecomesATokenWhenMostPlacesAreFound()
    {
        Tokenizer tokenizer = _game.State.Tokenizers[0];
        TokenPage page = _game.OpenTokenPage(tokenizer);
        int letters = page.TokenCount;
        FindBestPair(page);
        Assert.Single(tokenizer.Tokens);
        Assert.True(page.TokenCount < letters);
        Assert.True(_game.GetTokenizerSpeed(tokenizer) >= 1);
        _game.DeleteToken(tokenizer, tokenizer.Tokens[0]);
        Assert.Equal(letters, page.TokenCount);
    }

    [Fact]
    public void FullTokenizerTakesNoMoreTokens()
    {
        Tokenizer tokenizer = _game.State.Tokenizers[0];
        TokenPage page = _game.OpenTokenPage(tokenizer);
        for (int number = 0; number < 15; number++)
        {
            FindBestPair(page);
        }

        Assert.InRange(_game.GetUsedSlots(tokenizer), _game.TokenLimit - 2, _game.TokenLimit);
        Assert.True(tokenizer.Tokens.Count > 0);
        Assert.InRange(_game.GetTokenizerSpeed(tokenizer), 1.02, 2);
    }

    [Fact]
    public void WrongTokenizerHelpsLess()
    {
        string[] codeTokens = ["function", "return", "();", "SELECT", "public", "print("];
        Assert.True(_game.TokenizerRules.MeasureGroup(codeTokens, "code") > _game.TokenizerRules.MeasureGroup(codeTokens, "general_cooking"));
    }

    // ---------- hardware ----------

    [Fact]
    public void PartIsDeliveredUnpackedAndInstalled()
    {
        _game.State.Money = 1000;
        var part = new PartId(PartKinds.Gpu, 1, 0);
        Assert.True(_game.Buy(part));
        for (int step = 0; step < 301; step++)
        {
            _game.Step(0.1);
        }

        Assert.Single(_game.State.Package);
        _game.Unpack();
        Pc pc = _game.State.Pcs[0];
        Assert.False(_game.Install(pc, part));
        _game.SwitchPc(pc, false);
        Assert.True(_game.Install(pc, part));
        Assert.Equal(part, pc.Gpus[0]);
        Assert.Equal(new PartId(PartKinds.Gpu, 0, 0), _game.State.Inventory.Single());
        Assert.True(_game.SwitchPc(pc, true));
    }

    [Fact]
    public void FuseTripsAndCanBeReset()
    {
        _game.State.Pcs[0].Gpus[0] = new PartId(PartKinds.Gpu, 5, 0);
        _game.Step(0.1);
        Assert.True(_game.State.IsFuseTripped);
        Assert.Empty(_game.RunningPcs);
        _game.ResetFuse();
        _game.Step(0.1);
        Assert.False(_game.State.IsFuseTripped);
        Assert.False(_game.State.Pcs[0].IsOn);
    }

    [Fact]
    public void NewPcIsBuiltFromEightParts()
    {
        _game.State.BestParameters = 1e7;
        _game.State.Money = 1e5;
        Assert.True(_game.BuyPlace());
        Pc pc = _game.State.Pcs[1];
        Assert.Equal(8, pc.MissingKinds.Count());
        _game.State.Inventory.AddRange(PartKinds.All.Select(kind => new PartId(kind, 0, 1)));
        Assert.False(_game.Install(pc, new PartId(PartKinds.Cpu, 0, 1)));
        TestGames.InstallAll(_game, pc);
        Assert.True(pc.IsComplete && pc.IsOn);
    }

    // ---------- market and saving ----------

    [Fact]
    public void MoneyNeverFallsByItself()
    {
        ReleaseOne();
        double money = _game.State.Money;
        for (int step = 0; step < 20_000; step++)
        {
            _game.Step(0.1);
            Assert.True(_game.State.Money >= money);
            money = _game.State.Money;
        }

        Assert.InRange(_game.GetValueShare(1e6), 0.399, 0.401);
    }

    [Fact]
    public void QuantizingFindsMoreBuyers()
    {
        AiModel model = Train(10_000);
        double full = _game.GetOffer(model).StartValue;
        foreach (int layer in Enumerable.Range(0, 12))
        {
            _game.SetLayerBits(model, layer, 8);
        }

        Assert.True(_game.GetOffer(model).StartValue > full * 1.2);
    }

    [Fact]
    public void MixedPrecisionQuantizingBeatsUniformBits()
    {
        AiModel model = Train(10_000);
        int[] bySensitivity = [.. Enumerable.Range(0, Game.LayerCount).OrderBy(layer => model.LayerSensitivity[layer])];

        foreach (int layer in bySensitivity)
        {
            _game.SetLayerBits(model, layer, 8);
        }

        double all8 = _game.GetOffer(model).StartValue;

        // Mixed Laptop (50 % size): 2 tallest at 16 bit, 4 shortest at 4 bit, rest at 8 bit.
        foreach (int layer in bySensitivity[..4])
        {
            _game.SetLayerBits(model, layer, 4);
        }

        foreach (int layer in bySensitivity[^2..])
        {
            _game.SetLayerBits(model, layer, 16);
        }

        double mixedLaptop = _game.GetOffer(model).StartValue;
        Assert.True(mixedLaptop > all8 * 1.05, $"mixedLaptop {mixedLaptop} vs all8 {all8}");

        // Naive all 4 bit is worse than all 8 bit.
        foreach (int layer in bySensitivity)
        {
            _game.SetLayerBits(model, layer, 4);
        }

        double all4 = _game.GetOffer(model).StartValue;
        Assert.True(all4 < all8, $"all4 {all4} vs all8 {all8}");

        // Mixed Phone (<= 35 % size): 4 tallest at 8 bit, 8 shortest at 4 bit beats both all 8 bit and all 4 bit.
        foreach (int layer in bySensitivity[^4..])
        {
            _game.SetLayerBits(model, layer, 8);
        }

        double mixedPhone = _game.GetOffer(model).StartValue;
        Assert.True(mixedPhone > all8 * 1.15, $"mixedPhone {mixedPhone} vs all8 {all8}");
        Assert.True(mixedPhone > all4 * 1.5, $"mixedPhone {mixedPhone} vs all4 {all4}");
    }

    [Fact]
    public void RsiNeedsASecondPcAndRates()
    {
        AiModel helper = Train(5000);
        TestGames.Start(_game, 9000);
        Assert.NotNull(_game.GetRsiProblem(helper, _game.State.Pcs[0]));
        var second = new Pc { IsOn = true };
        foreach (string kind in PartKinds.All.Where(kind => kind != PartKinds.Gpu))
        {
            second.Parts[kind] = new PartId(kind, 0, 0);
        }

        second.Gpus[0] = new PartId(PartKinds.Gpu, 0, 0);
        _game.State.FuseLevel = 1;
        _game.State.Pcs.Add(second);
        Assert.True(_game.StartRsi(helper, second, []));
        for (int step = 0; step < 6000; step++)
        {
            _game.Step(0.1);
        }

        Assert.True(_game.State.Run!.RatingCount > 10);
        Assert.True(_game.GetQuality(_game.State.Run) > 0.4);
    }

    [Fact]
    public void SavingAndLoadingGivesTheSameState()
    {
        ReleaseOne();
        TestGames.Start(_game, 9000);
        TestGames.Rate(_game, 3, 1, _random);
        string saved = _game.Save();
        Game loaded = Game.Load(TestGames.Data, saved);
        Assert.Equal(saved, loaded.Save());
        loaded.Step(0.1);
        Assert.Equal(3, loaded.SuggestedPrompts.Count);
    }

    private void RunTest()
    {
        Assert.True(_game.StartTest());
        for (int step = 0; step < 500 && _game.State.Run!.IsTesting; step++)
        {
            _game.Step(0.1);
        }
    }

    private AiModel Train(double parameters)
    {
        TestGames.Start(_game, parameters);
        TestGames.Rate(_game, 15, 1, _random);
        _game.FinishTraining();
        return _game.KeepModel()!;
    }

    private void ReleaseOne() => Assert.True(_game.ReleaseModel(Train(10_000)));

    private void FindBestPair(TokenPage page)
    {
        int free = _game.GetFreeSlots(page.Tokenizer);
        var best = page.Words.SelectMany((word, w) => Enumerable.Range(0, word.Count - 1).Select(i => (Key: (word[i], word[i + 1]), Place: new TokenPlace(w, i))))
            .Where(entry => _game.GetTokenCost(page.Tokenizer, entry.Key.Item1 + entry.Key.Item2) <= free)
            .GroupBy(entry => entry.Key).MaxBy(group => group.Count());
        if (best == null)
        {
            return;
        }

        TokenPlace place = best.First().Place;
        _game.ClickToken(place);
        _game.ClickToken(place with { Index = place.Index + 1 });
        while (page.Pair != null)
        {
            _game.ClickToken(page.FindPlaces()[0]);
        }
    }

    [Fact]
    public void GoalIgnoresOldPartsInTheInventory()
    {
        Game game = TestGames.Create();
        PartId ram = game.State.Pcs[0].Parts[PartKinds.Ram];

        game.State.Inventory.Add(ram);
        Assert.DoesNotContain("install", game.GetNextGoal());

        game.State.Inventory.Add(ram with { Tier = ram.Tier + 1 });
        Assert.Contains("install", game.GetNextGoal());
    }
}
