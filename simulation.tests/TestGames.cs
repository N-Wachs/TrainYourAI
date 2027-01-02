using TrainYourAI.Simulation.Data;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Online;
using TrainYourAI.Simulation.Training;

namespace TrainYourAI.Simulation.Tests;

/// <summary>Games with the real data of the project.</summary>
public static class TestGames
{
    /// <summary>The folder of the repository.</summary>
    public static string ProjectFolder { get; } = FindProjectFolder();

    private static readonly Lazy<GameData> LoadedData = new(() =>
    {
        string dataFolder = Path.Combine(ProjectFolder, "game", "data");
        return GameData.Load(file => File.Exists(Path.Combine(dataFolder, file)) ? File.ReadAllText(Path.Combine(dataFolder, file)) : null);
    });

    public static GameData Data => LoadedData.Value;

    public static Game Create(int seed = 1)
    {
        var game = new Game(Data, seed: seed);
        game.SwitchPc(game.State.Pcs[0], true);
        return game;
    }

    public static Dictionary<string, double> FirstMix(Game game) => new() { [game.State.DatasetIds[0]] = 1 };

    public static void Start(Game game, double parameters)
    {
        Assert.True(game.StartTraining(parameters, FirstMix(game), game.State.Tokenizers[0]));
    }

    /// <summary>Rates with the given share of good answers, the rest is medium or bad.</summary>
    public static void Rate(Game game, int count, double goodShare, Random random)
    {
        for (int number = 0; number < count; number++)
        {
            SendAnyPrompt(game, random);
            game.CurrentTask!.WrittenTokens = 1e6;
            Answer(game, random.NextDouble() < goodShare ? 2 : random.Next(2));
        }
    }

    public static void SendAnyPrompt(Game game, Random random)
    {
        TrainingRun run = game.State.Run!;
        if (run.FocusId == null)
        {
            var focuses = game.GetFocuses(run);
            var weakest = focuses.OrderBy(focus => run.Skills.GetValueOrDefault(focus.Id)).ThenBy(_ => random.Next());
            game.ChooseFocus(weakest.First().Id);
        }

        game.SendPrompt(0);
    }

    public static void Answer(Game game, int grade)
    {
        RatingTask task = game.CurrentTask!;
        switch (task.Type)
        {
            case TaskType.PickBest:
                game.RatePick(task.Answers.FindIndex(answer => answer.Grade == grade));
                break;
            case TaskType.SortAnswers:
                int[] best = [.. Enumerable.Range(0, 3).OrderByDescending(index => task.Answers[index].Grade)];
                game.RateOrder(grade == 2 ? best : grade == 1 ? [best[1], best[0], best[2]] : [best[2], best[1], best[0]]);
                break;
            case TaskType.GoodOrBad:
                game.RateGoodOrBad((task.Answers[0].Grade == 2) == (grade == 2));
                break;
            default:
                game.RateMistake(grade == 2 ? task.MistakeWord : -1);
                break;
        }
    }

    /// <summary>Adds a complete machine that runs, with the same tier of memory in all its slots.</summary>
    /// <param name="gpus">For a server the number of GPU modules, at most 5.</param>
    public static Pc AddMachine(Game game, int gpuTier, int gpus = 1, string form = PartForms.Pc, int ramTier = 0)
    {
        Pc pc = form == PartForms.Server ? Pc.CreateServer() : new Pc();
        if (pc.IsServer)
        {
            pc.Parts[PartKinds.Psu] = new PartId(PartKinds.Psu, 12, 0, form);
            pc.Parts[PartKinds.Network] = new PartId(PartKinds.Network, 0, 0, form);
        }

        foreach (string kind in PartKinds.All.Where(kind => kind != PartKinds.Gpu && !pc.IsServer))
        {
            int best = Data.GetKind(kind, form).Tiers.Count - 1;
            pc.Parts[kind] = new PartId(kind, kind is PartKinds.Ram or PartKinds.Ssd ? ramTier : best, 0, form);
        }

        for (int slot = 0; slot < gpus; slot++)
        {
            (pc.IsServer ? pc.Bays : pc.Gpus)[slot] = new PartId(PartKinds.Gpu, gpuTier, 0, form);
        }

        game.State.Pcs.Add(pc);
        game.State.FuseLevel = Math.Max(game.State.FuseLevel, 6);
        game.State.CoolingLevel = Math.Max(game.State.CoolingLevel, 6);
        Assert.True(game.SwitchPc(pc, true));
        return pc;
    }

    /// <summary>The same message after its way through the network.</summary>
    public static T Transfer<T>(T message)
        where T : OnlineMessage =>
        Assert.IsType<T>(OnlineMessage.Read(message.Write(), OnlineMessage.LongestFromHost));

    public static void Wait(Game game, double seconds)
    {
        for (double passed = 0; passed < seconds; passed += 0.1)
        {
            game.Step(0.1);
        }
    }

    /// <summary>Trains a good model and keeps it.</summary>
    public static AiModel Train(Game game, double parameters)
    {
        Start(game, parameters);
        Rate(game, 15, 1, new Random(3));
        game.FinishTraining();
        return game.KeepModel()!;
    }

    public static void InstallAll(Game game, Pc pc)
    {
        bool wasOn = pc.IsOn;
        game.SwitchPc(pc, false);
        foreach (PartId part in game.State.Inventory.OrderBy(part => PartKinds.All.ToList().IndexOf(part.Kind)).ToArray())
        {
            game.Install(pc, part);
        }

        game.SwitchPc(pc, wasOn || pc.IsComplete);
    }

    private static string FindProjectFolder()
    {
        string folder = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(folder, "game", "data", "balance.json")))
        {
            folder = Path.GetDirectoryName(folder) ?? throw new DirectoryNotFoundException("the data of the game is missing");
        }

        return folder;
    }
}
