using TrainYourAI.Simulation.Data;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Language;
using TrainYourAI.Simulation.Training;

namespace TrainYourAI.Simulation.Tests;

/// <summary>Splitting texts, the token limit, models that search for tokens and marking whole words.</summary>
public class TokenTests(Xunit.Abstractions.ITestOutputHelper output)
{
    /// <summary>One dataset for every group of texts.</summary>
    internal static readonly string[] AllDatasets = [.. TestGames.Data.Balance.Datasets.DistinctBy(dataset => dataset.TextGroup).Select(dataset => dataset.Id)];

    private static readonly string[] AllWords = [.. TestGames.Data.DatasetTexts.Values.SelectMany(texts => texts).SelectMany(text => text.Split(' '))];

    private readonly Game _game = TestGames.Create();
    private readonly TokenizerRules _rules = new(TestGames.Data);

    private Tokenizer Tokenizer => _game.State.Tokenizers[0];

    // ---------- limit and splitting ----------

    [Theory]
    [InlineData(0, 8, 8)]
    [InlineData(20_000, 8, 8)]
    [InlineData(1e6, 23, 24)]
    [InlineData(1e8, 85, 87)]
    [InlineData(1.5e7 * 20_000, 790, 840)]
    [InlineData(1e30, 4000, 4000)]
    public void LimitComesFromTheData(double memory, int lowest, int highest)
    {
        Assert.InRange(_rules.GetTokenLimit(memory), lowest, highest);
    }

    [Fact]
    public void SplitsLikeTheSimpleMethod()
    {
        var random = new Random(3);
        string[] words = [.. AllWords.Distinct(), "", "x", "Straße", "STRASSE", "ſecret", "Secret", "İstanbul", "Kelvin", "😀😀a"];
        foreach (int count in new[] { 1, 10, 100, 1000, 3000 })
        {
            List<string> tokens = CreateTokens(random, count);
            tokens.AddRange(["", "e", "THE", "the", "ſe", "ß", "é", "😀", "ke"]);
            foreach (string word in words.Where(_ => count < 1000 || random.Next(6) == 0))
            {
                Assert.Equal(SplitSimply(word, tokens), TokenizerRules.Split(word, tokens));
                Assert.Equal(SplitSimply(word.ToUpperInvariant(), tokens), TokenizerRules.Split(word.ToUpperInvariant(), tokens));
            }
        }
    }

    [Fact]
    public void ChangedListIsNoticed()
    {
        List<string> tokens = ["th"];
        Assert.Equal(["th", "e"], TokenizerRules.Split("the", tokens));
        tokens[0] = "he";
        Assert.Equal(["t", "he"], TokenizerRules.Split("the", tokens));
        tokens.Add("the");
        Assert.Equal(["the"], TokenizerRules.Split("the", tokens));
        tokens.Clear();
        Assert.Equal(["t", "h", "e"], TokenizerRules.Split("the", tokens));
    }

    // ---------- candidates ----------

    [Fact]
    public void CandidatesSaveWhatTheyPromise()
    {
        List<string> tokens = ["th", "er", "in", "the", "an", "ing"];
        string[] ids = AllDatasets[..4];
        string[] words = [.. ids.SelectMany(id => TestGames.Data.DatasetTexts[TestGames.Data.GetDataset(id).TextGroup]).SelectMany(text => text.Split(' '))];
        int before = words.Sum(word => SplitSimply(word, tokens).Count);
        List<TokenCandidate> candidates = _rules.FindCandidates(tokens, ids, 5000);
        Assert.True(candidates.Count > 300);
        foreach (TokenCandidate candidate in candidates.Take(40).Concat(candidates.TakeLast(20)))
        {
            int after = words.Sum(word => SplitSimply(word, [.. tokens, candidate.Token]).Count);
            Assert.Equal((double)(before - after) / before, candidate.Saved, 9);
        }

        Assert.All(candidates, candidate =>
        {
            Assert.True(candidate.Token.Length >= 2 && !candidate.Token.Contains(' ') && candidate.Saved > 0);
            Assert.DoesNotContain(candidate.Token, tokens);
        });
    }

    [Fact]
    public void SharesShowUselessTokens()
    {
        Tokenizer.Tokens.AddRange(["th", "the", "qqq"]);
        TokenAnalysis analysis = _rules.Analyze(Tokenizer.Tokens, Tokenizer.DatasetIds, 10);
        Assert.InRange(analysis.Shares["the"], 0.01, 0.3);
        Assert.Equal(0, analysis.Shares["qqq"]);
        Assert.Contains("qqq", analysis.Useless);
        Assert.DoesNotContain("the", analysis.Useless);
        Assert.True(SpinWait.SpinUntil(() => _game.GetTokenShares(Tokenizer).Count == 3, 10_000));
        Assert.Equal(analysis.Shares, _game.GetTokenShares(Tokenizer));
    }

    // ---------- search ----------

    [Fact]
    public void TimeAndChanceDependOnTheModel()
    {
        AiModel biggest = AddModel(5000);
        AiModel weaker = AddModel(500);
        AiModel weakest = AddModel(0.01);
        Assert.Equal(0.8, _game.GetTokenSearchChance(biggest), 6);
        Assert.Equal(0.65, _game.GetTokenSearchChance(weaker), 6);
        Assert.Equal(0.2, _game.GetTokenSearchChance(weakest), 6);

        Pc pc = _game.State.Pcs[0];
        double speed = _game.GetTokensPerSecond(biggest.Parameters, pc);
        Assert.Equal(_game.GetTokenSearchSeconds(speed), _game.GetTokenSearchSeconds(biggest, pc), 6);
        Assert.True(_game.GetTokenSearchSeconds(weakest, pc) < 2);
        Assert.Equal(600, _game.GetTokenSearchSeconds(AddModel(1e12), pc));
    }

    [Theory]
    [InlineData(1000, 0.2)]
    [InlineData(200, 1)]
    [InlineData(100, 2)]
    [InlineData(50, 5)]
    [InlineData(25, 10)]
    [InlineData(10, 80)]
    [InlineData(5, 200)]
    [InlineData(1, 600)]
    [InlineData(0, 600)]
    public void SlowModelsNeedLongerForOneAttempt(double tokensPerSecond, double seconds)
    {
        Assert.Equal(seconds, _game.GetTokenSearchSeconds(tokensPerSecond), 6);
        Assert.True(_game.GetTokenSearchSeconds(tokensPerSecond * 1.1) <= seconds);
    }

    [Fact]
    public void AttemptsTakeTheirTimeAndSucceedWithTheChance()
    {
        MakeRoom(1e12);
        double parameters = 5000;
        while (_game.GetTokensPerSecond(parameters, _game.State.Pcs[0]) > 50)
        {
            parameters *= 1.1;
        }

        AiModel model = AddModel(parameters);
        AddModel(parameters * 10);
        MachineJob job = StartJob(model);
        double needed = _game.GetTokenSearchSeconds(model, _game.State.Pcs[0]);
        Search(job, needed * 0.95);
        Assert.Equal(0, job.Attempts);
        Search(job, needed * 0.1);
        Assert.Equal(1, job.Attempts);

        const int attempts = 1500;
        Tokenizer.Tokens.Clear();
        job.Attempts = job.Found = 0;
        for (int attempt = 0; attempt < attempts; attempt++)
        {
            // Only the chance matters here, so the list stays short.
            Tokenizer.Tokens.Clear();
            Search(job, needed, needed / 4);
        }

        int maxTokens = _game.GetMaxTokensPerAttempt();
        Assert.InRange(job.Attempts, attempts - 2, attempts + 2);
        Assert.InRange((double)job.Found / (job.Attempts * maxTokens), 0.61, 0.69);
    }

    [Fact]
    public void MaxTokensPerAttemptGrowsEveryStep()
    {
        Assert.True(_game.TokenLimit < 160);
        Assert.Equal(1, _game.GetMaxTokensPerAttempt());

        MakeRoomForLimit(160);
        Assert.InRange(_game.TokenLimit, 160, 319);
        Assert.Equal(2, _game.GetMaxTokensPerAttempt());

        MakeRoomForLimit(320);
        Assert.InRange(_game.TokenLimit, 320, 479);
        Assert.Equal(3, _game.GetMaxTokensPerAttempt());

        MakeRoomForLimit(480);
        Assert.InRange(_game.TokenLimit, 480, 639);
        Assert.Equal(4, _game.GetMaxTokensPerAttempt());

        MakeRoom(1e30);
        Assert.Equal(4000, _game.TokenLimit);
        Assert.Equal(26, _game.GetMaxTokensPerAttempt());
    }

    [Fact]
    public void MultipleTokensCanBeFoundPerAttempt()
    {
        MakeRoomForLimit(320);
        int maxTokens = _game.GetMaxTokensPerAttempt();
        Assert.Equal(3, maxTokens);

        double parameters = 5000;
        while (_game.GetTokensPerSecond(parameters, _game.State.Pcs[0]) > 50)
        {
            parameters *= 1.1;
        }

        AiModel model = AddModel(parameters);
        AddModel(parameters * 10);
        MachineJob job = StartJob(model);
        double needed = _game.GetTokenSearchSeconds(model, _game.State.Pcs[0]);
        var counts = new int[maxTokens + 1];
        for (int attempt = 0; attempt < 400; attempt++)
        {
            Tokenizer.Tokens.Clear();
            int beforeAttempts = job.Attempts;
            int beforeFound = job.Found;
            Search(job, needed, needed / 4);
            Assert.Equal(1, job.Attempts - beforeAttempts);
            int gained = job.Found - beforeFound;
            Assert.InRange(gained, 0, maxTokens);
            Assert.Equal(gained, Tokenizer.Tokens.Distinct().Count());
            counts[gained]++;
        }

        // With 65% chance and up to 3 tokens, both partial and full multi-token finds occur.
        Assert.True(counts[0] > 0 && counts[1] > 0 && counts[2] > 0 && counts[3] > 0);
        Assert.InRange((double)job.Found / (job.Attempts * maxTokens), 0.58, 0.72);
    }

    /// <summary>The time for the analysis of the texts must not slow down fast models.</summary>
    [Fact]
    public void FastModelsMakeAllTheirAttempts()
    {
        MakeRoom(1e30);
        AiModel model = AddModel(5000);
        double needed = _game.GetTokenSearchSeconds(model, _game.State.Pcs[0]);
        Assert.InRange(needed, 0.01, 0.21);
        MachineJob job = StartJob(model);
        Search(job, 6, 1 / 60.0);
        int maxTokens = _game.GetMaxTokensPerAttempt();
        Assert.InRange(job.Attempts, 5 / needed, 6 / needed + 1);
        Assert.InRange((double)job.Found / (job.Attempts * maxTokens), 0.6, 1);
        Assert.Equal(job.Found, Tokenizer.Tokens.Count);
        Assert.Equal(job.Found, Tokenizer.Tokens.Distinct().Count());
    }

    [Fact]
    public void BiggestModelFindsBetterTokens()
    {
        double strong = SearchWith(5000);
        double weak = SearchWith(0.5);
        output.WriteLine($"30 tokens of the biggest model {strong:0.00}, of a weak one {weak:0.00} letters per token");
        Assert.True(strong > weak * 1.08, $"{strong} and {weak}");

        double SearchWith(double parameters)
        {
            Game game = TestGames.Create(8);
            game.State.Models.Add(new AiModel { Id = 100, Parameters = 5000 });
            var model = new AiModel { Id = 101, Parameters = parameters };
            game.State.Models.Add(model);
            game.State.Pcs[0].Gpus[0] = new PartId(PartKinds.Gpu, 12, 0);
            Tokenizer tokenizer = game.State.Tokenizers[0];
            var job = new MachineJob { Type = MachineJobType.TokenSearch, ModelId = model.Id, TokenizerId = tokenizer.Id };
            while (job.Found < 30)
            {
                game.StepTokenSearch(game.State.Pcs[0], job, model, tokenizer, 1);
            }

            return game.GetTokenizerSpeed(tokenizer);
        }
    }

    [Fact]
    public void FoundTokenIsReported()
    {
        MachineJob job = StartJob(AddModel(5000));
        Search(job, 2000, 1, () => job.Found == 1);
        Assert.Equal(1, job.Found);
        Assert.Equal(job.LastToken, Assert.Single(Tokenizer.Tokens));
        GameEvent found = Assert.Single(TakeEvents(), gameEvent => gameEvent.Type == GameEventType.TokenFound);
        Assert.Equal(job.LastToken, found.Text);
    }

    [Fact]
    public void FullTokenizerReplacesUselessTokensThenPauses()
    {
        MakeRoom(1e6);
        int limit = _game.TokenLimit;
        Assert.InRange(limit, 22, 32);
        Tokenizer.Tokens.AddRange(["the", "qqa", "qqb", "qqc"]);
        while (_game.GetFreeSlots(Tokenizer) > 0)
        {
            Tokenizer.Tokens.Add($"qz{Tokenizer.Tokens.Count}");
        }

        Assert.Equal(limit, _game.GetUsedSlots(Tokenizer));
        MachineJob job = StartJob(AddModel(5000));
        Search(job, 5000);
        Assert.InRange(_game.GetUsedSlots(Tokenizer), limit - 2, limit);
        Assert.DoesNotContain(Tokenizer.Tokens, token => token.StartsWith("qq", StringComparison.Ordinal));
        Assert.Contains("the", Tokenizer.Tokens);
        Assert.True(job.Found >= 1);
        Assert.True(_game.IsTokenSearchPaused(Tokenizer));

        // While it pauses, nothing is counted.
        int attempts = job.Attempts;
        Search(job, 500);
        Assert.Equal(attempts, job.Attempts);

        // More room, and it goes on.
        MakeRoom(1e8);
        Assert.False(_game.IsTokenSearchPaused(Tokenizer));
        Search(job, 500);
        Assert.True(job.Attempts > attempts);
    }

    [Fact]
    public void SearchPausesWhenTheLimitShrinks()
    {
        Tokenizer.Tokens.AddRange(["the", "and", "ou", "in", "er", "on", "to", "ar", "it", "is", "at", "qqa"]);
        MachineJob job = StartJob(AddModel(5000));
        Search(job, 1000);
        Assert.True(_game.IsTokenSearchPaused(Tokenizer));
        Assert.Equal(0, job.Attempts);
        Assert.Equal(12, Tokenizer.Tokens.Count);
    }

    [Fact]
    public void SearchPausesWithoutCandidates()
    {
        // Stay in Gen 1 (below 150 slots) or test with a tiny single-word group where all single words exist.
        // At Gen 1 (Subword), adding every unique word leaves no candidates.
        List<string> allWords = [.. TestGames.Data.DatasetTexts[TestGames.Data.GetDataset(Tokenizer.DatasetIds[0]).TextGroup]
            .SelectMany(text => text.Split(' ')).Where(word => word.Length > 1).Distinct()];
        Assert.Empty(_rules.FindCandidates(allWords, Tokenizer.DatasetIds, 10, TokenizerGen.Subword));

        // Unlocking Gen 2 (Phrase) unlocks cross-space phrase candidates even after all single words are known.
        List<TokenCandidate> phrases = _rules.FindCandidates(allWords, Tokenizer.DatasetIds, 20, TokenizerGen.Phrase);
        Assert.NotEmpty(phrases);
        Assert.All(phrases, candidate => Assert.Contains(' ', candidate.Token));
    }

    [Fact]
    public void SearchSurvivesSaving()
    {
        MakeRoom(1e7);
        MachineJob job = StartJob(AddModel(5000));
        _game.State.Pcs[0].Job = job;
        Search(job, 60, 0.1, () => job.Found >= 3);
        job.Seconds = 3;
        Game loaded = Game.Load(TestGames.Data, _game.Save());
        MachineJob again = loaded.State.Pcs[0].Job;
        Assert.Equal((job.Type, job.ModelId, job.TokenizerId, job.Seconds), (again.Type, again.ModelId, again.TokenizerId, again.Seconds));
        Assert.Equal((job.Attempts, job.Found, job.LastToken), (again.Attempts, again.Found, again.LastToken));
        Assert.Equal(Tokenizer.Tokens, loaded.State.Tokenizers[0].Tokens);
        for (int step = 0; step < 100; step++)
        {
            loaded.StepTokenSearch(loaded.State.Pcs[0], again, loaded.State.Models[0], loaded.State.Tokenizers[0], 1);
        }

        Assert.True(again.Attempts > job.Attempts);
    }

    // ---------- weighted slot cost, Gen 1-3, and save migration ----------

    [Fact]
    public void FrequentTokensCostMoreSlotsThanRareTokens()
    {
        int theCost = _game.GetTokenCost(Tokenizer, "the");
        int thCost = _game.GetTokenCost(Tokenizer, "th");
        int rareCost = _game.GetTokenCost(Tokenizer, "umbrella");
        output.WriteLine($"the={theCost}, th={thCost}, umbrella={rareCost}");
        Assert.InRange(theCost, 12, TokenizerRules.MaxTokenCost);
        Assert.InRange(thCost, 2, 8);
        Assert.Equal(1, rareCost);
        Assert.True(theCost > thCost && thCost > rareCost);
    }

    [Fact]
    public void Gen2AndGen3UnlockPhraseAndMacroTokens()
    {
        Assert.Equal(TokenizerGen.Subword, _game.TokenizerGen);
        MakeRoomForLimit(TokenizerRules.PhraseGenLimit);
        Assert.Equal(TokenizerGen.Phrase, _game.TokenizerGen);
        MakeRoomForLimit(TokenizerRules.MacroGenLimit);
        Assert.Equal(TokenizerGen.Macro, _game.TokenizerGen);

        List<string> baseWords = [.. TestGames.Data.DatasetTexts[TestGames.Data.GetDataset(Tokenizer.DatasetIds[0]).TextGroup]
            .SelectMany(text => text.Split(' ')).Where(word => word.Length > 1).Distinct()];
        double wordOnlySpeed = _rules.MeasureGroup(baseWords, TestGames.Data.GetDataset(Tokenizer.DatasetIds[0]).TextGroup);

        List<TokenCandidate> gen2 = _rules.FindCandidates(baseWords, Tokenizer.DatasetIds, 40, TokenizerGen.Phrase);
        Assert.NotEmpty(gen2);
        Assert.All(gen2, candidate => Assert.InRange(TokenIndex.CountWords(candidate.Token), 2, 2));

        List<TokenCandidate> gen3 = _rules.FindCandidates(baseWords, Tokenizer.DatasetIds, 80, TokenizerGen.Macro);
        Assert.Contains(gen3, candidate => TokenIndex.CountWords(candidate.Token) >= 3);

        List<string> withPhrases = [.. baseWords, .. gen3.Take(60).Select(c => c.Token)];
        double phraseSpeed = _rules.MeasureGroup(withPhrases, TestGames.Data.GetDataset(Tokenizer.DatasetIds[0]).TextGroup);
        output.WriteLine($"word-only={wordOnlySpeed:0.00} l/tok, with Gen3 phrases={phraseSpeed:0.00} l/tok");
        Assert.True(phraseSpeed > wordOnlySpeed * 1.05);
    }

    /// <summary>
    /// A token costs more slots when its texts are a bigger part of all texts. So a full tokenizer gets over its limit when one of
    /// its datasets is removed. That was the reason for "450 of 430 slots".
    /// </summary>
    [Fact]
    public void RemovingADatasetDoesNotLeaveATokenizerOverItsLimit()
    {
        MakeRoomForLimit(400);
        _game.State.DatasetIds = ["assistant1", "code2"];
        Tokenizer.DatasetIds = ["assistant1", "code2"];
        FillWithRealTokens();
        int limit = _game.TokenLimit;
        string[] tokens = [.. Tokenizer.Tokens];
        Assert.InRange(_game.GetUsedSlots(Tokenizer), 1, limit);

        // Only tried out: nothing is lost.
        _game.ToggleTokenizerDataset(Tokenizer, "code2");
        Assert.True(_game.GetUsedSlots(Tokenizer) > limit);
        _game.Step(Game.TrimDelaySeconds / 2);
        _game.ToggleTokenizerDataset(Tokenizer, "code2");
        _game.Step(Game.TrimDelaySeconds);
        Assert.Equal(tokens, Tokenizer.Tokens);

        _game.ToggleTokenizerDataset(Tokenizer, "code2");
        int used = _game.GetUsedSlots(Tokenizer);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        _game.Step(Game.TrimDelaySeconds);
        int removed = tokens.Length - Tokenizer.Tokens.Count;
        output.WriteLine($"{used} of {limit} slots, {removed} tokens removed in {watch.ElapsedMilliseconds} ms");
        Assert.InRange(_game.GetUsedSlots(Tokenizer), 1, limit);
        Assert.Contains(TakeEvents(), gameEvent => gameEvent.Type == GameEventType.TokensTrimmed && gameEvent.Value == removed);
    }

    [Fact]
    public void LessMemoryTrimsATokenizerButLeavesTimeToRebuild()
    {
        MakeRoomForLimit(400);
        FillWithRealTokens();
        _game.Step(1);
        int count = Tokenizer.Tokens.Count;
        PartId card = _game.State.Pcs[0].Gpus[0]!;
        _game.State.Pcs[0].Gpus[0] = new PartId(PartKinds.Gpu, 0, 0);
        _game.State.Inventory.Add(card);
        Assert.True(_game.GetUsedSlots(Tokenizer) > _game.TokenLimit);
        _game.Step(Game.TrimDelaySeconds * 2);
        Assert.Equal(count, Tokenizer.Tokens.Count);

        // Not simply the weakest ones, otherwise this would be a way to clean up a tokenizer.
        string[] weakest = [.. _rules.MeasureShares(Tokenizer.Tokens, Tokenizer.DatasetIds).OrderBy(entry => entry.Value).Select(entry => entry.Key)];
        _game.Step(Game.RebuildSeconds);
        Assert.Contains(weakest.Take(count - Tokenizer.Tokens.Count), token => Tokenizer.Tokens.Contains(token));
        Assert.InRange(_game.GetUsedSlots(Tokenizer), 1, _game.TokenLimit);
    }

    [Fact]
    public void LoadingOverLimitSaveTrimsTokensToFit()
    {
        MakeRoom(1e7);
        int limit = _game.TokenLimit;
        List<TokenCandidate> real = _rules.FindCandidates([], Tokenizer.DatasetIds, 120, TokenizerGen.Subword);
        Tokenizer.Tokens.AddRange(["qqa", "qqb", "qqc"]);
        Tokenizer.Tokens.AddRange(real.Select(c => c.Token));
        Assert.True(_game.GetUsedSlots(Tokenizer) > limit);

        // Saved finished model tokens must remain untouched.
        var model = new AiModel { Id = 99, Name = "Kept 1", Parameters = 5000, Tokens = ["the", "qqa", "qqb"] };
        _game.State.Models.Add(model);

        Game loaded = Game.Load(TestGames.Data, _game.Save());
        Tokenizer trimmed = loaded.State.Tokenizers[0];
        Assert.True(loaded.GetUsedSlots(trimmed) <= loaded.TokenLimit);
        Assert.True(trimmed.Tokens.Count > 0);
        Assert.Equal(["the", "qqa", "qqb"], loaded.State.Models.Single(m => m.Id == 99).Tokens);
    }

    /// <summary>
    /// The exact values are only here to be read, the texts of the datasets decide them. To be quick, the best tokens are added
    /// in groups. A real search with an attempt for every token reaches about the same.
    /// </summary>
    [Fact]
    public void ManyTokensAreMostlyRealWords()
    {
        var realWords = AllWords.ToHashSet(StringComparer.OrdinalIgnoreCase);
        List<string> tokens = [];
        var mix = AllDatasets.ToDictionary(id => id, _ => 1.0);
        double before = 1;
        foreach (int count in new[] { 100, 300, 1000, 3000 })
        {
            while (tokens.Count < count)
            {
                tokens.AddRange(_rules.FindCandidates(tokens, AllDatasets, Math.Min(count - tokens.Count, 5 + tokens.Count / 10)).Select(candidate => candidate.Token));
            }

            int words = tokens.Count(realWords.Contains);
            double letters = _rules.MeasureMix(tokens, mix);
            output.WriteLine($"{tokens.Count} tokens: {letters:0.00} letters per token, {words} whole words");
            Assert.True(letters > before);
            before = letters;
            if (count >= 1000)
            {
                Assert.True(words > count / 2, $"{words} words");
            }
        }
    }

    // ---------- by hand ----------

    [Fact]
    public void WordsCanOnlyBeMarkedInBigTokenizers()
    {
        TokenPage page = _game.OpenTokenPage(Tokenizer);
        TokenPlace place = FindWord(page, 2);
        Assert.False(_game.CanMarkWords);
        Assert.False(_game.ClickWord(place));
        MakeRoom(1e8);
        Assert.True(_game.CanMarkWords);
        Assert.True(_game.ClickWord(place));
    }

    [Fact]
    public void MarkedWordIsSearchedLikeAPair()
    {
        MakeRoom(1e8);
        TokenPage page = _game.OpenTokenPage(Tokenizer);
        TokenPlace place = FindWord(page, 4);
        string word = string.Concat(page.Words[place.Word]);
        Assert.True(_game.ClickWord(place));
        Assert.Equal(word, page.Target);
        Assert.Null(page.Pair);
        Assert.Equal(1, page.Hits);
        Assert.False(_game.ClickWord(place));

        // A wrong click changes nothing, and every letter of a right place counts.
        TokenPlace other = page.FindPlaces()[0];
        Assert.Equal(word.Length, page.CountMatching(other));
        _game.ClickToken(place);
        Assert.Equal(1, page.Hits);
        _game.ClickToken(other with { Index = other.Index + word.Length - 1 });
        Assert.Equal(2, page.Hits);
        while (page.Target != null)
        {
            _game.ClickToken(page.FindPlaces()[0]);
        }

        Assert.Equal(word, Assert.Single(Tokenizer.Tokens));
        Assert.Equal(word, page.LastCompleted!.Value.Token);
        Assert.All(page.Words, tokens => Assert.Equal(TokenizerRules.Split(string.Concat(tokens), Tokenizer.Tokens), tokens));
        Assert.False(_game.ClickWord(place));
    }

    [Fact]
    public void ComputerHelpsWithMarkedWords()
    {
        MakeRoom(1e8);
        TokenPage page = _game.OpenTokenPage(Tokenizer);
        Assert.True(_game.ClickWord(FindWord(page, 4)));
        page.Step(60, 1);
        Assert.Null(page.Target);
        Assert.Single(Tokenizer.Tokens);
    }

    [Fact]
    public void SingleWordBecomesATokenAtOnce()
    {
        MakeRoom(1e8);
        TokenPage page = _game.OpenTokenPage(Tokenizer);
        TokenPlace place = FindWord(page, 1, 1);
        string word = string.Concat(page.Words[place.Word]);
        Assert.True(_game.ClickWord(place));
        Assert.Null(page.Target);
        Assert.Equal(word, Assert.Single(Tokenizer.Tokens));
        Assert.Single(page.Words[place.Word]);
    }

    [Fact]
    public void CancelledWordIsNoToken()
    {
        MakeRoom(1e8);
        TokenPage page = _game.OpenTokenPage(Tokenizer);
        int before = page.TokenCount;
        Assert.True(_game.ClickWord(FindWord(page, 4)));
        page.Cancel();
        Assert.Equal(before, page.TokenCount);
        Assert.Empty(Tokenizer.Tokens);
    }

    [Fact]
    public void SearchDoesNotDisturbThePlayer()
    {
        MakeRoom(1e8);
        TokenPage page = _game.OpenTokenPage(Tokenizer);
        TokenPlace place = FindWord(page, 4);
        _game.ClickToken(place);
        _game.ClickToken(place with { Index = 1 });
        string first = page.Words[place.Word][0];
        int hits = page.Hits;
        int open = page.OpenPlaces;
        Assert.True(open > 0 && page.Pair != null);
        MachineJob job = StartJob(AddModel(5000));
        Search(job, 5000, 1, () => job.Found >= 5);
        Assert.True(job.Found >= 5);
        Assert.Equal((hits, open, first), (page.Hits, page.OpenPlaces, page.Words[place.Word][0]));
        Assert.DoesNotContain(page.Target!, Tokenizer.Tokens);

        // Afterwards the text shows the new tokens.
        while (page.Target != null)
        {
            _game.ClickToken(page.FindPlaces()[0]);
        }

        Assert.Equal(job.Found + 1, Tokenizer.Tokens.Count);
        Assert.All(page.Words, tokens => Assert.Equal(TokenizerRules.Split(string.Concat(tokens), Tokenizer.Tokens), tokens));
    }

    [Fact]
    public void SelectedLetterStaysSelectedWhileAModelSearches()
    {
        MakeRoom(1e8);
        TokenPage page = _game.OpenTokenPage(Tokenizer);
        TokenPlace place = FindWord(page, 2);
        _game.ClickToken(place);
        List<string> word = [.. page.Words[place.Word]];
        MachineJob job = StartJob(AddModel(5000));
        Search(job, 20_000, 1, () => job.Found == 40);
        Assert.Equal(place, page.Selected);
        Assert.Equal(word, page.Words[place.Word]);
        Assert.Contains(page.Words, tokens => tokens.Any(token => token.Length > 1));
        _game.ClickToken(place);
        page.Step(0.1, 0);
        Assert.All(page.Words, tokens => Assert.Equal(TokenizerRules.Split(string.Concat(tokens), Tokenizer.Tokens), tokens));
    }

    // ---------- names ----------

    [Fact]
    public void TokenizersAreNamedAfterTheirTexts()
    {
        Assert.Equal("General", Tokenizer.Name);

        _game.State.DatasetIds.AddRange(["story1", "story2", "code1"]);
        Tokenizer code = _game.CreateTokenizer()!;
        Assert.Equal("Code", code.Name);

        Tokenizer story = _game.CreateTokenizer()!;
        _game.ToggleTokenizerDataset(story, "story1");
        _game.ToggleTokenizerDataset(story, "code1");
        Assert.Equal("Story", story.Name);

        // Multiple datasets of the same kind keep that name.
        _game.ToggleTokenizerDataset(story, "story2");
        Assert.Equal("Story", story.Name);

        // Copying numbers both, deleting removes the number again.
        Tokenizer storyCopy = _game.CopyTokenizer(story)!;
        Assert.Equal("Story 1", story.Name);
        Assert.Equal("Story 2", storyCopy.Name);
        _game.DeleteTokenizer(storyCopy);
        Assert.Equal("Story", story.Name);

        // Mixed kinds become General, and multiple General tokenizers are numbered 1, 2, ...
        _game.ToggleTokenizerDataset(story, "code1");
        Assert.Equal("General 1", Tokenizer.Name);
        Assert.Equal("General 2", story.Name);
    }

    // ---------- helpers ----------

    /// <summary>The method of the first version, which tries every token at every position.</summary>
    private static List<string> SplitSimply(string word, IReadOnlyCollection<string> tokens)
    {
        var parts = new List<string>();
        for (int position = 0; position < word.Length;)
        {
            string best = word.Substring(position, 1);
            foreach (string token in tokens)
            {
                if (token.Length > best.Length && string.Compare(word, position, token, 0, token.Length, StringComparison.OrdinalIgnoreCase) == 0
                    && position + token.Length <= word.Length)
                {
                    best = word.Substring(position, token.Length);
                }
            }

            parts.Add(best);
            position += best.Length;
        }

        return parts;
    }

    /// <summary>Random parts of real words.</summary>
    internal static List<string> CreateTokens(Random random, int count)
    {
        string[] words = [.. AllWords.Where(word => word.Length > 1)];
        var tokens = new HashSet<string>();
        while (tokens.Count < count)
        {
            string word = words[random.Next(words.Length)];
            int start = random.Next(word.Length - 1);
            tokens.Add(word.Substring(start, random.Next(2, word.Length - start + 1)));
        }

        return [.. tokens];
    }

    private AiModel AddModel(double parameters)
    {
        var model = new AiModel { Id = 100 + _game.State.Models.Count, Parameters = parameters };
        _game.State.Models.Add(model);
        return model;
    }

    private MachineJob StartJob(AiModel model) => new() { Type = MachineJobType.TokenSearch, ModelId = model.Id, TokenizerId = Tokenizer.Id };

    private void Search(MachineJob job, double seconds, double step = 1, Func<bool>? isDone = null)
    {
        AiModel model = _game.State.Models.First(model => model.Id == job.ModelId);
        for (double time = 0; time < seconds - 1e-9 && isDone?.Invoke() != true; time += step)
        {
            _game.StepTokenSearch(_game.State.Pcs[0], job, model, Tokenizer, Math.Min(step, seconds - time));
        }
    }

    private void FillWithRealTokens()
    {
        foreach (TokenCandidate candidate in _rules.FindCandidates([], Tokenizer.DatasetIds, 2000, TokenizerGen.Subword))
        {
            if (candidate.Cost <= _game.GetFreeSlots(Tokenizer))
            {
                Tokenizer.Tokens.Add(candidate.Token);
            }
        }
    }

    /// <summary>Installs a graphics card that is big enough for the token limit of this memory.</summary>
    private void MakeRoom(double memory)
    {
        int tier = 0;
        while (_game.TokenLimit < _game.TokenizerRules.GetTokenLimit(memory))
        {
            _game.State.Pcs[0].Gpus[0] = new PartId(PartKinds.Gpu, ++tier, 0);
        }
    }

    /// <summary>Installs a graphics card that reaches at least this token limit.</summary>
    private void MakeRoomForLimit(int targetLimit)
    {
        int tier = 0;
        while (_game.TokenLimit < targetLimit)
        {
            _game.State.Pcs[0].Gpus[0] = new PartId(PartKinds.Gpu, ++tier, 0);
        }
    }

    /// <summary>The interface shows how many places are needed, so the rest may neither join earlier nor later.</summary>
    [Fact]
    public void TheRestJoinsWhenEnoughPlacesAreFound()
    {
        var tokenizer = new Tokenizer { DatasetIds = [_game.State.DatasetIds[0]] };
        var page = new TokenPage(TestGames.Data, tokenizer, new Random(1));
        int word = page.Words.FindIndex(letters => letters.Count > 1 && letters[0] == "t" && letters[1] == "h");
        page.Click(new TokenPlace(word, 0), true);
        page.Click(new TokenPlace(word, 1), true);
        int all = page.Hits + page.OpenPlaces;
        int needed = (int)Math.Ceiling(all * TokenPage.SnapShare - 1e-9);
        Assert.InRange(needed, 2, all - 1);
        while (page.Hits < needed - 1)
        {
            // Slowly, because quick hits in a row find another place for free.
            page.Step(10, 0);
            page.Click(page.FindPlaces()[0], true);
        }

        Assert.Equal("th", page.Target);
        Assert.Empty(tokenizer.Tokens);
        page.Step(10, 0);
        page.Click(page.FindPlaces()[0], true);
        Assert.Equal(["th"], tokenizer.Tokens);
        Assert.Equal(("th", all), page.LastCompleted);
    }

    /// <summary>A word in single letters whose text occurs at least so many times on the page.</summary>
    private static TokenPlace FindWord(TokenPage page, int least, int most = int.MaxValue)
    {
        string text = string.Join(' ', page.Words.Select(tokens => string.Concat(tokens)));
        for (int word = 0; word < page.Words.Count; word++)
        {
            string letters = string.Concat(page.Words[word]);
            int times = text.Split(letters).Length - 1;
            if (letters.Length > 1 && times >= least && times <= most)
            {
                return new TokenPlace(word, 0);
            }
        }

        throw new InvalidOperationException("No such word on the page");
    }

    private List<GameEvent> TakeEvents()
    {
        var events = new List<GameEvent>();
        while (_game.TakeEvent() is { } gameEvent)
        {
            events.Add(gameEvent);
        }

        return events;
    }
}
