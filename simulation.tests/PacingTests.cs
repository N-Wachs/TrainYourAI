using TrainYourAI.Simulation.Data;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Training;
using Xunit.Abstractions;

namespace TrainYourAI.Simulation.Tests;

/// <summary>A scripted player plays the whole game with the real rules, to check the balancing.</summary>
public class PacingTests(ITestOutputHelper output)
{
    private const double Goal = 300e9;

    /// <param name="Ratings">After how many ratings the training is finished.</param>
    /// <param name="ReadingSeconds">Time for reading and choosing. Noise and syllables of small models only need half of it.</param>
    /// <param name="BreakSeconds">Time between two trainings: tokenizer, market, shop.</param>
    private sealed record Style(string Name, double GoodShare, int Ratings, double ReadingSeconds, double BreakSeconds, double Bits, double Tokens);

    [Fact]
    public void PlayingTakesThreeToFiveHours()
    {
        double normal = 0;
        double fast = 0;
        double slow = 0;
        Parallel.Invoke(
            () => normal = Play(new Style("normal", 0.75, 20, 13, 50, 0.6, 0.8), 1),
            () => fast = Play(new Style("fast", 0.95, 15, 7, 30, 1, 1), 2),
            () => slow = Play(new Style("relaxed", 0.6, 25, 18, 90, 0.2, 0.4), 3));
        Assert.InRange(normal, 2.7, 5);
        Assert.True(fast > 1.5, "too fast for good players");
        Assert.True(slow < 9, "too slow for relaxed players");
    }

    private double Play(Style style, int seed)
    {
        Game game = TestGames.Create(seed);
        var random = new Random(seed);
        double busyUntil = 0;
        double installAt = double.PositiveInfinity;
        double lastPurchase = 0;
        double longestWait = 0;
        double nextMilestone = 1e4;
        double taskReady = -1;
        const double step = 0.5;
        while (game.State.BestParameters < Goal && game.State.PlaySeconds < 12 * 3600)
        {
            double now = game.State.PlaySeconds;
            game.Step(step);
            while (game.TakeEvent() is { } gameEvent)
            {
                if (gameEvent.Type == GameEventType.Purchase)
                {
                    longestWait = Math.Max(longestWait, now - lastPurchase);
                    lastPurchase = now;
                }
            }

            if (game.State.BestParameters >= nextMilestone)
            {
                output.WriteLine($"{style.Name}: {nextMilestone:0e0} after {now / 60:0} min, ${game.Income:0.#}/s, {game.Garage.Name}, {game.State.Pcs.Count} machines, {game.UsedWatts:0} W, {game.State.Releases.Count} kinds, tokens {game.TokenLimit}");
                nextMilestone *= 10;
            }

            Assert.False(game.State.IsFuseTripped, "the player never overloads the fuse");
            Shop(game);
            if (game.State.Package.Count > 0 && double.IsInfinity(installAt))
            {
                installAt = now + 40;
            }

            if (now >= installAt)
            {
                installAt = double.PositiveInfinity;
                busyUntil = Math.Max(busyUntil, now + 25);
                game.Unpack();
                InstallWhereNeeded(game);
            }

            if (now < busyUntil || game.State.Pcs.All(pc => !pc.IsOn))
            {
                continue;
            }

            if (game.State.Run is not { } run)
            {
                StartBest(game, style, random);
                continue;
            }

            if (run.RatingCount >= style.Ratings)
            {
                game.FinishTraining();
                AiModel model = game.KeepModel()!;
                // Bits: 1 is a perfect choice of the layers, 0 does not quantize at all.
                foreach (int layer in Enumerable.Range(0, Game.LayerCount).OrderBy(layer => model.LayerSensitivity[layer]).Take((int)(12 * Math.Min(1, style.Bits * 1.5))))
                {
                    game.SetLayerBits(model, layer, 8);
                }

                if (style.Bits > 0.5)
                {
                    foreach (int layer in Enumerable.Range(0, Game.LayerCount).OrderBy(layer => model.LayerSensitivity[layer]).Take(8))
                    {
                        game.SetLayerBits(model, layer, 4);
                    }
                }

                game.ReleaseModel(model);
                busyUntil = now + style.BreakSeconds;
                taskReady = -1;
                continue;
            }

            if (run.Task == null)
            {
                TestGames.SendAnyPrompt(game, random);
                taskReady = -1;
            }
            else if (run.Task.IsWritten)
            {
                taskReady = taskReady < 0 ? now : taskReady;
                if (now - taskReady >= style.ReadingSeconds * (run.Parameters < 1e6 ? 0.5 : 1))
                {
                    TestGames.Answer(game, random.NextDouble() < style.GoodShare ? 2 : run.Task.Type is TaskType.PickBest or TaskType.SortAnswers && random.Next(3) > 0 ? 1 : 0);
                    taskReady = -1;
                }
            }
        }

        output.WriteLine($"{style.Name}: {game.State.BestParameters:0.0e0} after {game.State.PlaySeconds / 3600:0.0} h, longest time without a purchase {longestWait / 60:0.0} min");
        return game.State.PlaySeconds / 3600;
    }

    private static void StartBest(Game game, Style style, Random random)
    {
        // The kind whose income suffers most from its age. A clearly bigger general model always goes first.
        double fullSpeed = game.BestVram;
        var plans = new List<(Dictionary<string, double> Mix, double Size, double Gain)>();
        Dataset general = game.State.DatasetIds.Select(game.Data.GetDataset).Where(d => d.Kind == "general").MaxBy(d => d.Supports)!;
        foreach (ModelKind kind in game.Data.Balance.Kinds)
        {
            var mix = new Dictionary<string, double> { [general.Id] = 40 };
            if (kind.Id != "general")
            {
                Dataset? special = game.State.DatasetIds.Select(game.Data.GetDataset).Where(d => d.Kind == kind.Id).MaxBy(d => d.Supports);
                if (special == null)
                {
                    continue;
                }

                mix[special.Id] = 60;
            }

            double size = Math.Min(fullSpeed, game.GetDataLimit(mix));
            double now = game.GetIncome(kind.Id);
            double after = 1.3 * 0.35 * Math.Sqrt(size / 1000) * game.GetKindValue(kind.Id, mix);
            bool isWorse = game.State.Releases.TryGetValue(kind.Id, out Release? release) && size < release.Parameters * 0.95;
            plans.Add((mix, size, isWorse ? 0 : after - now + (size > game.State.BestParameters * 1.5 ? after : 0)));
        }

        var best = plans.MaxBy(plan => plan.Gain);
        foreach (AiModel old in game.State.Models.OrderBy(model => game.State.Releases.Values.Any(r => r.ModelId == model.Id)).ThenBy(model => model.Parameters).ToArray())
        {
            if (game.StorageFree < best.Size)
            {
                game.DeleteModel(old);
            }
        }

        FindTokens(game, best.Mix, style.Tokens);
        double chosen = Math.Min(best.Size, game.StorageFree);
        if (chosen >= Game.SmallestModel && game.StartTraining(chosen, best.Mix, game.State.Tokenizers[0]))
        {
        }
    }

    /// <summary>Fills the tokenizer with the pairs that occur most often in the texts of the mix.</summary>
    /// <param name="share">How much of the limit the player really uses.</param>
    private static void FindTokens(Game game, Dictionary<string, double> mix, double share)
    {
        List<string> tokens = game.State.Tokenizers[0].Tokens;
        string[] words = [.. mix.Keys.SelectMany(id => game.Data.DatasetTexts[game.Data.GetDataset(id).TextGroup]).SelectMany(text => text.Split(' '))];
        while (tokens.Count < (int)(game.TokenLimit * share))
        {
            var best = words.Select(word => Language.TokenizerRules.Split(word, tokens))
                .SelectMany(word => word.Zip(word.Skip(1), (first, second) => first + second))
                .Where(pair => !tokens.Contains(pair))
                .GroupBy(pair => pair).MaxBy(group => group.Count());
            if (best == null)
            {
                return;
            }

            tokens.Add(best.Key);
        }
    }

    /// <summary>
    /// Always saves for the thing that holds the next bigger model back, and buys specialised texts in between.
    /// All good parts go into one machine: first the PC at the desk, later the first server.
    /// </summary>
    private static void Shop(Game game)
    {
        if (game.State.Orders.Count > 0 || game.State.Package.Count > 0)
        {
            return;
        }

        GameState state = game.State;
        Pc main = GetMain(game);
        double vram = game.BestVram;
        PartId better = new(PartKinds.Gpu, 0, 0, main.Form);
        better = better with { Tier = Math.Min(game.GetHighestTier(PartKinds.Gpu, main.Form), main.GetParts(PartKinds.Gpu).Max(gpu => gpu.Tier) + 1) };
        double extra = Math.Max(60, game.Parts.Get(better).Watts);
        // This player only fills one rack, the second one stays empty.
        Pc? unfinished = state.Pcs.FirstOrDefault(pc => !pc.IsComplete && !(main.IsServer && pc.IsServer));
        if (unfinished is { IsServer: true })
        {
            // An empty rack gets its first module soon, the fuse has to be ready for it.
            extra = Math.Max(extra, game.Parts.Get(GetFirstModule(game)).Watts + 300);
        }

        double nextWatts = state.Pcs.Sum(game.GetPcWatts) + extra * 1.3;
        if (nextWatts > game.FuseWatts && game.NextFuse != null)
        {
            game.BuyFuse();
            return;
        }

        if (nextWatts > game.CoolingWatts * 1.3 && game.NextCooling != null)
        {
            game.BuyCooling();
            return;
        }

        if (unfinished != null)
        {
            string missing = unfinished.MissingKinds.First();
            game.Buy(missing == PartKinds.Gpu ? GetFirstModule(game) : new PartId(missing, 0, 0, unfinished.Form));
            return;
        }

        if (game.GetGarageProblem() == null && state.Money > game.NextGarage!.Price * 1.2)
        {
            game.BuyGarage();
            return;
        }

        PartId psu = main.Parts[PartKinds.Psu];
        if (game.GetPcWatts(main) + extra > game.Parts.Get(psu).Provides && psu.Tier < game.GetHighestTier(PartKinds.Psu, main.Form))
        {
            game.Buy(psu with { Tier = psu.Tier + 1 });
            return;
        }

        double data = game.GetBestDataLimit();
        // The storage is shared, so the SSD of the first PC is enough. When the shop has no bigger one, a server gets a storage module.
        PartId ssd = state.Pcs[0].Parts[PartKinds.Ssd];
        if (game.StorageTotal < 3.2 * Math.Min(vram, data) && ssd.Tier < game.GetHighestTier(PartKinds.Ssd))
        {
            game.Buy(ssd with { Tier = ssd.Tier + 1 });
            return;
        }

        if (main.IsServer && game.StorageTotal < 2 * Math.Min(vram, data))
        {
            int best = main.GetParts(PartKinds.Ssd).Select(module => module.Tier).DefaultIfEmpty(-1).Max();
            if (best < game.GetHighestTier(PartKinds.Ssd, PartForms.Server) && (best >= 0 || main.Bays.Contains(null)))
            {
                game.Buy(new PartId(PartKinds.Ssd, best + 1, 0, PartForms.Server));
                return;
            }
        }

        Dataset? special = game.GetOfferedDatasets()
            .Where(d => d.Kind != "general" && !game.OwnsDataset(d.Id))
            .Where(d => state.DatasetIds.Select(game.Data.GetDataset).Where(own => own.Kind == d.Kind).Select(own => own.Supports).DefaultIfEmpty(0).Max() < Math.Min(d.Supports, vram * 0.6))
            .MinBy(d => d.Price);
        if (special != null && state.Money > special.Price)
        {
            game.BuyDataset(special.Id);
            return;
        }

        if (data <= vram * 1.05)
        {
            Dataset? next = game.GetOfferedDatasets().Where(d => d.Kind == "general" && d.Supports > data).MinBy(d => d.Price);
            if (next != null)
            {
                game.BuyDataset(next.Id);
            }

            return;
        }

        Pc target = main;
        int newTier = Math.Min(game.GetHighestTier(PartKinds.Gpu, main.Form), target.GetParts(PartKinds.Gpu).Min(gpu => gpu.Tier) + 1);
        PartInfo card = game.Parts.Get(new PartId(PartKinds.Gpu, newTier, 0, main.Form));
        if (target.IsServer)
        {
            // The network keeps up with the modules, as long as it is cheap beside them.
            PartId network = target.Parts[PartKinds.Network];
            if (network.Tier < game.GetHighestTier(PartKinds.Network, PartForms.Server) && target.GetParts(PartKinds.Gpu).Count() > 1
                && game.Parts.Get(network with { Tier = network.Tier + 1 }).Price < card.Price * 0.2)
            {
                game.Buy(network with { Tier = network.Tier + 1 });
            }
            else if (target.Bays.Contains(null) || target.GetParts(PartKinds.Gpu).Any(gpu => gpu.Tier < newTier))
            {
                game.Buy(card.Id);
            }

            return;
        }

        PartId board = target.Parts[PartKinds.Board];
        if (board.Tier < 3 && game.Parts.Get(board with { Tier = board.Tier + 1 }).Price < card.Price * 0.5)
        {
            if (game.Parts.Get(target.Parts[PartKinds.Case]).Fits < game.Parts.Get(board with { Tier = board.Tier + 1 }).Slots)
            {
                game.Buy(new PartId(PartKinds.Case, 1, 0, main.Form));
                return;
            }

            game.Buy(board with { Tier = board.Tier + 1 });
            return;
        }

        if (target.Gpus.OfType<PartId>().Any(gpu => gpu.Tier < newTier) || target.Gpus.Count(gpu => gpu != null) < game.CountGpuSlots(target))
        {
            game.Buy(card.Id);
        }
    }

    /// <summary>The smallest GPU module with which a server holds as much as the best machine so far, together with a second one.</summary>
    private static PartId GetFirstModule(Game game)
    {
        int highest = game.GetHighestTier(PartKinds.Gpu, PartForms.Server);
        int tier = Enumerable.Range(0, highest + 1)
            .FirstOrDefault(t => game.Parts.Get(new PartId(PartKinds.Gpu, t, 0, PartForms.Server)).Memory * 2 > game.BestVram, highest);
        return new PartId(PartKinds.Gpu, tier, 0, PartForms.Server);
    }

    /// <summary>The machine that trains and gets all new parts. A server takes over as soon as it is complete.</summary>
    private static Pc GetMain(Game game) => game.State.Pcs.Find(pc => pc.Form == PartForms.Server && pc.IsComplete) ?? game.State.Pcs[0];

    private static void InstallWhereNeeded(Game game)
    {
        foreach (PartId part in game.State.Inventory.ToArray())
        {
            Pc pc = game.State.Pcs.Find(p => p.Form == part.Form)!;
            bool isUpgrade = pc.IsServer ? game.IsImprovement(pc, part) : part.Kind == PartKinds.Gpu ? pc.Gpus.Take(game.CountGpuSlots(pc)).Min(g => g?.Tier ?? -1) < part.Tier || !pc.IsComplete
                : !pc.Parts.TryGetValue(part.Kind, out PartId? old) || old.Tier < part.Tier;
            if (isUpgrade)
            {
                game.SwitchPc(pc, false);
                game.Install(pc, part);
            }
        }

        foreach (PartId left in game.State.Inventory.ToArray())
        {
            game.Sell(left);
        }

        foreach (Pc pc in game.State.Pcs)
        {
            game.SwitchPc(pc, true);
        }
    }
}
