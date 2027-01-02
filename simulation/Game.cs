using System.Text.Json;
using TrainYourAI.Simulation.Data;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Language;
using TrainYourAI.Simulation.Online;
using TrainYourAI.Simulation.Training;

namespace TrainYourAI.Simulation;

/// <summary>
/// The running game. All commands of the player go through this class, all other parts of it are in the files next to it:
/// hardware, tokenizer, training and market.
/// </summary>
public sealed partial class Game
{
    private readonly Random _random;
    private readonly Queue<GameEvent> _events = new();

    public Game(GameData data, GameState? state = null, int? seed = null)
    {
        Data = data;
        Parts = new PartCatalog(data);
        TokenizerRules = new TokenizerRules(data);
        Speech = new Speech(data);
        _random = seed == null ? new Random() : new Random(seed.Value);
        _tasks = new Training.TaskMaker(data, Speech, _random);
        State = state ?? CreateStart();
        AddMissingIds();
        RenameTokenizers();
        TidyJobs();
    }

    public GameData Data { get; }

    public GameState State { get; }

    public PartCatalog Parts { get; }

    public TokenizerRules TokenizerRules { get; }

    public Speech Speech { get; }

    private Balance Balance => Data.Balance;

    public static Game Load(GameData data, string json)
    {
        GameState state = JsonSerializer.Deserialize<GameState>(json) ?? throw new InvalidDataException("empty save game");
        var game = new Game(data, state);
        game.TrimTokenizersToLimit();
        return game;
    }

    public string Save() => JsonSerializer.Serialize(State);

    /// <summary>The next thing that happened since the last call, null if there is nothing.</summary>
    public GameEvent? TakeEvent() => _events.TryDequeue(out GameEvent? gameEvent) ? gameEvent : null;

    /// <summary>Only the host lets the time pass, a copy gets everything from there.</summary>
    public void Step(double seconds)
    {
        if (IsCopy)
        {
            return;
        }

        State.PlaySeconds += seconds;
        StepOrders(seconds);
        StepPower();
        TidyJobs();
        StepTokenLimits(seconds);
        StepTokenizer(seconds);
        StepTokenSearches(seconds);
        StepTokenOptimizers(seconds);
        StepTraining(seconds);
        StepMarket(seconds);
        StepContracts(seconds);
    }

    /// <summary>One sentence with the best next thing to do.</summary>
    public string GetNextGoal()
    {
        if (State.IsFuseTripped)
        {
            return "Next: flip the switch at the fuse box beside the garage door";
        }

        if (State.Package.Count > 0)
        {
            return "Next: get the package at the garage door";
        }

        // Old parts also lie in the inventory, so only parts that improve a PC count.
        if (State.Inventory.FirstOrDefault(part => State.Pcs.Any(pc => IsImprovement(pc, part))) is { } useful)
        {
            return $"Next: install the {Parts.Get(useful).Name}";
        }

        if (!State.Pcs.Any(pc => pc.IsOn && pc.IsComplete))
        {
            return "Next: switch on a PC";
        }

        if (State.FinishedModel != null)
        {
            return "Next: decide whether you keep the finished model";
        }

        if (State.Run != null)
        {
            if (TrainingMachine is { } trains && GetJobProblem(trains) is { } problem)
            {
                return $"Next: continue the training. {problem}";
            }

            if (FindRsiOffer() is var (helper, pc))
            {
                return $"Next: let {helper.Name} rate on {GetMachineName(pc)} (RSI)";
            }

            return State.Run.RatingCount < 8 ? "Next: rate the answers of your model" : "Next: test the model and finish it when it hardly improves";
        }

        if (State.Tokenizers.All(tokenizer => tokenizer.Tokens.Count == 0) && State.Models.Count == 0)
        {
            return "Next: find the first tokens for your tokenizer";
        }

        if (State.Models.FirstOrDefault(model => CanRelease(model) && GetNovelty(model) > 0) is { } unreleased)
        {
            return $"Next: quantize and release {unreleased.Name}";
        }

        if (State.Models.Count == 0)
        {
            return "Next: train your first model";
        }

        double fullSpeed = BestVram;
        if (Math.Min(fullSpeed, GetBestDataLimit()) > State.BestParameters * 1.2)
        {
            return $"Next: train a bigger model, up to {Texts.NumberTexts.Parameters(Math.Min(fullSpeed, GetBestDataLimit()))} at full speed";
        }

        return FindNextPurchase();
    }

    /// <summary>A free machine and a finished model that could rate well enough, null if there is no such pair.</summary>
    private (AiModel Model, Pc Pc)? FindRsiOffer()
    {
        const double goodAccuracy = 0.6;
        if (RsiMachine != null)
        {
            return null;
        }

        foreach (AiModel model in State.Models.Where(model => GetHelperAccuracy(model) >= goodAccuracy).OrderByDescending(GetHelperAccuracy))
        {
            if (RunningPcs.FirstOrDefault(pc => IsFree(pc) && GetRsiProblem(model, pc) == null) is { } free)
            {
                return (model, free);
            }
        }

        return null;
    }

    private string FindNextPurchase()
    {
        if (State.Orders.Count == 0 && State.Pcs.Find(pc => !pc.IsComplete) is { } unfinished)
        {
            return $"Next: buy the missing parts for {GetMachineName(unfinished)}, first: {Data.GetKind(unfinished.MissingKinds.First(), unfinished.Form).Name}";
        }

        if (GetGarageProblem() == null)
        {
            return $"Next: move into the {NextGarage!.Name.ToLowerInvariant()}";
        }

        if (CanBuyPlace)
        {
            return $"Next: buy a place for PC {CountMachines(PartForms.Pc) + 1}";
        }

        (string Name, double Price) best = ("", double.PositiveInfinity);
        if (GetBestDataLimit() <= BestVram * 1.01)
        {
            Dataset? dataset = GetOfferedDatasets().Where(d => d.Kind == GameData.GeneralKind && d.Supports > GetBestDataLimit()).OrderBy(d => d.Price).FirstOrDefault();
            if (dataset != null)
            {
                best = (dataset.Name, dataset.Price);
            }
        }
        else
        {
            // Only a better GPU in the strongest machine allows a bigger model.
            Pc strongest = State.Pcs.MaxBy(pc => GetVram([pc]))!;
            int tier = strongest.GetParts(PartKinds.Gpu).Select(gpu => gpu.Tier).DefaultIfEmpty(-1).Max() + 1;
            tier = Math.Min(tier, GetHighestTier(PartKinds.Gpu, strongest.Form));
            PartInfo gpu = Parts.Get(new PartId(PartKinds.Gpu, tier, 0, strongest.Form));
            best = (gpu.Name, gpu.Price);
        }

        double missing = best.Price - State.Money;
        return missing > 0 ? $"Next: {best.Name}, {Texts.NumberTexts.Money(missing)} missing" : $"Next: buy {best.Name}";
    }

    private int NextId() => ++State.LastId;

    /// <summary>Older save games have no ids for these.</summary>
    private void AddMissingIds()
    {
        foreach (Order order in State.Orders.Where(order => order.Id == 0))
        {
            order.Id = NextId();
        }

        if (State.Run is { Id: 0 } run)
        {
            run.Id = NextId();
        }
    }

    private void Report(GameEventType type, string text, double value = 0)
    {
        var gameEvent = new GameEvent(type, text, value);
        _events.Enqueue(gameEvent);
        _sharedEvents?.Add(gameEvent);
    }

    private GameState CreateStart()
    {
        var pc = new Pc();
        foreach (string kind in PartKinds.All)
        {
            var part = new PartId(kind, 0, 0);
            if (kind == PartKinds.Gpu)
            {
                pc.Gpus[0] = part;
            }
            else
            {
                pc.Parts[kind] = part;
            }
        }

        return new GameState
        {
            Money = Balance.StartMoney,
            Pcs = [pc],
            DatasetIds = [Balance.Datasets[0].Id],
            Tokenizers = [new Tokenizer { Id = 1, Name = "General", DatasetIds = [Balance.Datasets[0].Id] }],
            LastId = 1,
        };
    }
}
