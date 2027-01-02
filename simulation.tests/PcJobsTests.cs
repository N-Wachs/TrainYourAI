using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Language;
using TrainYourAI.Simulation.Training;

namespace TrainYourAI.Simulation.Tests;

/// <summary>Tests for CPU-based passive tokenizer optimization and company hosting contracts.</summary>
public class PcJobsTests
{
    [Fact]
    public void CpuOptimizerWorksWithoutModelsAndReplacesWeakTokens()
    {
        Game game = TestGames.Create();
        Pc pc = game.State.Pcs[0];
        pc.IsOn = true;
        Tokenizer tokenizer = game.State.Tokenizers[0];

        // Fill tokenizer to the limit with unused junk tokens.
        int limit = game.TokenLimit;
        for (int i = 0; i < limit; i++)
        {
            tokenizer.Tokens.Add($"qz{i}");
        }

        Assert.Empty(game.State.Models);
        Assert.Null(game.GetTokenOptimizeProblem(pc));
        Assert.True(game.StartTokenOptimize(pc));
        Assert.Equal(MachineJobType.TokenOptimize, pc.Job.Type);

        // Step until one pass finishes and analysis has had time to complete.
        double speedBefore = game.GetTokenizerSpeed(tokenizer);
        double cycle = game.GetTokenOptimizeSeconds(pc);
        for (int step = 0; step < 30 && pc.Job.Found == 0; step++)
        {
            game.Step(cycle / 4);
            Thread.Sleep(25);
        }

        Assert.True(pc.Job.Found > 0);
        Assert.InRange(game.GetUsedSlots(tokenizer), limit - 2, limit);
        Assert.NotEmpty(pc.Job.RecentSwaps);
        Assert.StartsWith("qz", pc.Job.RecentSwaps[0].Removed, StringComparison.Ordinal);
        Assert.False(string.IsNullOrEmpty(pc.Job.LastToken));
        Assert.True(pc.Job.SpeedGains[tokenizer.Id] > 1);
        Assert.Equal(game.GetTokenizerSpeed(tokenizer) / speedBefore, pc.Job.SpeedGains[tokenizer.Id], 6);
    }

    [Fact]
    public void CpuOptimizerRotatesAcrossAllTokenizers()
    {
        Game game = TestGames.Create();
        Pc pc = game.State.Pcs[0];
        pc.IsOn = true;
        Tokenizer second = game.CreateTokenizer()!;

        Assert.True(game.StartTokenOptimize(pc));
        Assert.Equal(game.State.Tokenizers[0].Id, pc.Job.TokenizerId);

        double cycle = game.GetTokenOptimizeSeconds(pc);
        for (int step = 0; step < 30 && pc.Job.Attempts == 0; step++)
        {
            game.Step(cycle / 4);
            Thread.Sleep(25);
        }

        Assert.True(pc.Job.Attempts >= 1);
        Assert.Equal(second.Id, pc.Job.TokenizerId);
    }

    [Fact]
    public void ContractsUnlockAtGarage2AndUseReleasedQuantizedSize()
    {
        Game game = TestGames.Create();
        Pc pc = game.State.Pcs[0];
        pc.IsOn = true;

        AiModel model = TestGames.Train(game, 8000);
        // Quantize all layers to 4-bit (25% of original size = 2,000 params).
        for (int layer = 0; layer < Game.LayerCount; layer++)
        {
            game.SetLayerBits(model, layer, 4);
        }

        Assert.True(game.ReleaseModel(model));
        Assert.Equal(2000, game.GetReleasedParameters(model), 1);

        // Garage 1: locked, no contracts spawn.
        Assert.False(game.AreContractsUnlocked);
        game.Step(120);
        Assert.Empty(game.State.Contracts);

        // Unlock Garage 2 -> contracts arrive.
        game.State.GarageLevel = Game.ContractUnlockGarage;
        Assert.True(game.AreContractsUnlocked);
        game.Step(30);
        Assert.NotEmpty(game.State.Contracts);

        HostingContract contract = game.State.Contracts[0];
        Assert.Equal(model.Id, contract.ModelId);
        Assert.InRange(contract.Duration, 300, 600);
        Assert.True(contract.Payout > 0);
        Assert.True(contract.MinTokensPerSecond >= 15);
    }

    [Theory]
    [InlineData(40, 40, true)]
    [InlineData(39.995, 40, true)]
    [InlineData(39.98, 40, false)]
    [InlineData(0, 15, false)]
    public void SpeedForAContractNeedsNotBeExact(double speed, double needed, bool expected) =>
        Assert.Equal(expected, Game.IsFastEnough(speed, needed));

    [Fact]
    public void ContractEnforcesSpeedRequirementAndPaysOnCompletion()
    {
        Game game = TestGames.Create();
        Pc pc = game.State.Pcs[0];
        pc.IsOn = true;

        AiModel model = TestGames.Train(game, 8000);
        for (int layer = 0; layer < Game.LayerCount; layer++)
        {
            game.SetLayerBits(model, layer, 4);
        }

        Assert.True(game.ReleaseModel(model));
        game.State.GarageLevel = Game.ContractUnlockGarage;

        // Too-high tok/s requirement is rejected.
        var tooFast = new HostingContract
        {
            Id = 9001,
            Company = "TestCorp",
            Task = "Speed check",
            ModelId = model.Id,
            MinTokensPerSecond = 9999,
            Duration = 300,
            Payout = 5000,
            ExpiresIn = 300,
        };
        game.State.Contracts.Add(tooFast);
        Assert.NotNull(game.GetContractProblem(tooFast, pc));
        Assert.False(game.StartContract(tooFast, pc));

        // Achievable tok/s requirement starts, runs, and pays out on completion.
        double achievable = Math.Max(15, Math.Floor(game.GetContractTokensPerSecond(model, pc) * 0.5));
        var valid = new HostingContract
        {
            Id = 9002,
            Company = "Vektor Logistics",
            Task = "Route API",
            ModelId = model.Id,
            MinTokensPerSecond = achievable,
            Duration = 300,
            Payout = 12_500,
            ExpiresIn = 300,
        };
        game.State.Contracts.Add(valid);
        Assert.Null(game.GetContractProblem(valid, pc));
        Assert.True(game.StartContract(valid, pc));
        Assert.Equal(MachineJobType.Contract, pc.Job.Type);

        // Save and load mid-contract preserves progress.
        game.Step(100);
        Assert.Equal(100, pc.Job.ContractElapsed, 1);
        string saved = game.Save();
        Game loaded = Game.Load(game.Data, saved);
        Pc loadedPc = loaded.State.Pcs[0];
        Assert.Equal(MachineJobType.Contract, loadedPc.Job.Type);
        Assert.Equal(100, loadedPc.Job.ContractElapsed, 1);

        double moneyBefore = loaded.State.Money;
        loaded.Step(205);
        Assert.Equal(MachineJobType.Free, loadedPc.Job.Type);
        Assert.True(loaded.State.Money >= moneyBefore + 12_500);
    }

    [Fact]
    public void CpuOptimizerSkipsAndPausesWhenAllUsefulTokensFound()
    {
        Game game = TestGames.Create();
        Pc pc = game.State.Pcs[0];
        pc.IsOn = true;
        Tokenizer tokenizer = game.State.Tokenizers[0];

        // Fill tokenizer with all top candidates until FindCandidates finds nothing better.
        int limit = game.TokenLimit;
        List<TokenCandidate> best = game.TokenizerRules.FindCandidates([], tokenizer.DatasetIds, limit);
        foreach (TokenCandidate candidate in best.Take(limit))
        {
            tokenizer.Tokens.Add(candidate.Token);
        }

        // Wait for background analysis to finish.
        for (int i = 0; i < 40 && game.GetTokenShares(tokenizer).Count == 0; i++)
        {
            Thread.Sleep(25);
        }

        // If every single useful token is already in the tokenizer, optimizer pauses or only swaps strictly better ones.
        while (!game.IsTokenOptimizePaused(tokenizer))
        {
            Assert.True(game.StartTokenOptimize(pc));
            double cycle = game.GetTokenOptimizeSeconds(pc);
            int before = pc.Job.Attempts;
            for (int step = 0; step < 30 && pc.Job.Attempts == before && !game.IsTokenOptimizePaused(tokenizer); step++)
            {
                game.Step(cycle / 2);
                Thread.Sleep(20);
            }

            if (pc.Job.Attempts == before)
            {
                break;
            }
        }

        Assert.True(game.IsTokenOptimizePaused(tokenizer));
        Assert.True(game.IsTokenOptimizePaused());
        Assert.NotNull(game.GetTokenOptimizeProblem(pc));

        // The answer is kept between frames, but more slots have to change it at once.
        TokenizerGen gen = game.TokenizerGen;
        while (game.GetFreeSlots(tokenizer) < 20)
        {
            TestGames.AddMachine(game, 0);
        }

        Assert.Equal(gen, game.TokenizerGen);
        Assert.False(game.IsTokenOptimizePaused(tokenizer));
    }

    [Fact]
    public void UsedSlotsFollowEveryChangeOfTokensAndTexts()
    {
        Game game = TestGames.Create();
        Tokenizer tokenizer = game.State.Tokenizers[0];
        void AssertUsedSlots() => Assert.Equal(
            tokenizer.Tokens.Sum(token => game.GetTokenCost(tokenizer, token)), game.GetUsedSlots(tokenizer));

        AssertUsedSlots();
        tokenizer.Tokens.AddRange(["the", "and", "qz"]);
        AssertUsedSlots();
        tokenizer.Tokens[2] = "was";
        AssertUsedSlots();
        tokenizer.Tokens.Remove("the");
        AssertUsedSlots();

        tokenizer.Tokens.Add("the");
        int before = game.GetUsedSlots(tokenizer);
        tokenizer.DatasetIds = ["code1"];
        AssertUsedSlots();
        Assert.NotEqual(before, game.GetUsedSlots(tokenizer));
    }
}
