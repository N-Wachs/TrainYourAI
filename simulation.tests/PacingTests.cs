using System.Collections.Concurrent;
using System.Globalization;
using TrainYourAI.Simulation.Data;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Language;
using TrainYourAI.Simulation.Online;
using TrainYourAI.Simulation.Training;
using Xunit.Abstractions;

namespace TrainYourAI.Simulation.Tests;

/// <summary>A scripted player plays the whole game with the real rules, to check the balancing.</summary>
public class PacingTests(ITestOutputHelper output)
{
    private const double BigGoal = 300e9;
    private const double LastGoal = 1e15;

    private static readonly Style Normal = new("normal", 0.85, 24, 13, 60, 9, 9, 0.5, 0.6);
    private static readonly Style Fast = new("fast", 0.95, 18, 8, 35, 6, 7, 1, 0.4) { Brand = 1 };
    private static readonly Style Relaxed = new("relaxed", 0.7, 25, 17, 90, 13, 12, 0.1, 0.8) { Brand = 2 };

    private readonly PartCatalog _parts = new(TestGames.Data);

    /// <summary>Several tests look at the same game, so it is only played once.</summary>
    private static readonly ConcurrentDictionary<(Style, int, double), Lazy<Report>> Reports = new();

    private static readonly Style[] Styles = [Fast, Normal, Relaxed];

    /// <summary>The end is far away, so what helps the player is only compared up to here.</summary>
    private const double ComparedGoal = 1e10;

    /// <summary>Normal players who use only a part of what helps them: no RSI, always RSI, no token search, and the usual one.</summary>
    private static readonly Style[] Compared =
        [Normal with { RsiShare = 0 }, Normal with { RsiShare = 1 }, Normal with { SearchesTokens = false }, Normal];

    /// <summary>
    /// Prints when everything happens. More games are only played on request: PACING_SEEDS sets the number of games per style,
    /// with PACING_DIARY=1 every purchase and every model is printed, too.
    /// </summary>
    [Fact]
    public void EveryStyleReachesTheEnd()
    {
        int seeds = int.TryParse(Environment.GetEnvironmentVariable("PACING_SEEDS"), CultureInfo.InvariantCulture, out int number) ? number : 1;
        PlayUsual();
        Report[] reports = PlayAll([.. from style in Styles from seed in Enumerable.Range(1, seeds) select (style, seed, LastGoal)]);
        foreach (Report report in reports)
        {
            output.WriteLine(report.ToString());
            if (Environment.GetEnvironmentVariable("PACING_DIARY") != null)
            {
                output.WriteLine(string.Join('\n', report.Diary));
            }
        }

        Assert.All(reports, report => Assert.True(report.Get("1,000T") < 10 * 60, report.ToString()));
    }

    /// <summary>The goals are 25 min, 80 min, 2.5 h and 3 to 5 h for a normal player. The ranges leave some room for luck.</summary>
    [Theory]
    [InlineData("RSI", 12, 28, 19, 38, 28, 48)]
    [InlineData("garage 2", 38, 70, 55, 100, 65, 115)]
    [InlineData("server 1", 85, 140, 115, 185, 130, 215)]
    [InlineData("300B", 160, 230, 190, 290, 210, 310)]
    public void MilestonesComeInTime(string name, double fastFrom, double fastTo, double normalFrom, double normalTo, double relaxedFrom, double relaxedTo)
    {
        Report[] reports = PlayUsual()[..Styles.Length];
        Assert.InRange(reports[0].Get(name), fastFrom, fastTo);
        Assert.InRange(reports[1].Get(name), normalFrom, normalTo);
        Assert.InRange(reports[2].Get(name), relaxedFrom, relaxedTo);
    }

    /// <summary>The goal is 15 minutes, a bit more is only bad luck.</summary>
    [Fact]
    public void SomethingNewHappensAllTheTime()
    {
        Assert.All(PlayUsual()[..Styles.Length], report => Assert.True(report.LongestWait < 17, report.ToString()));
    }

    /// <summary>Models save time, but a careful player finds the best answer more often.</summary>
    [Fact]
    public void RsiAndTokenSearchAreWorthIt()
    {
        Report[] reports = PlayUsual()[Styles.Length..];
        foreach (Report report in reports)
        {
            output.WriteLine($"{report}, {report.LettersPerToken:0.00} letters per token");
        }

        Assert.True(reports[1].Get("end") < reports[0].Get("end") * 0.95, "RSI saves no time");
        Assert.True(reports[3].LettersPerToken > reports[2].LettersPerToken * 1.15, "the token search finds nothing useful");
        Assert.InRange(reports[1].RsiAccuracy, 0.55, Normal.GoodShare - 0.05);
    }

    /// <summary>
    /// The same player once alone and once as a guest who only sends commands and only sees a copy. Both games have to be the same
    /// up to the last digit, and the copy has to be the same as the game of the host after every step.
    /// </summary>
    [Fact]
    public void AGuestPlaysExactlyTheSameGame()
    {
        const double goal = 1e10;
        var alone = new ScriptedPlayer(Normal, 1);
        var guest = new ScriptedPlayer(Normal, 1, isGuest: true);
        Parallel.Invoke(() => alone.Play(goal), () => guest.Play(goal));
        Assert.Equal(alone.HostGame.Save(), guest.HostGame.Save());
        Assert.Equal(guest.HostGame.GetSharedChecksum(), guest.SeenGame.GetSharedChecksum());
        output.WriteLine($"{guest.Commands} commands, {guest.Updates} updates with {guest.SentBytes / guest.Updates} bytes on average");
    }

    // ---------- prices ----------

    /// <summary>Whoever pays more gets something for it, and a brand that is better at something has a price for it.</summary>
    [Theory]
    [InlineData(PartForms.Pc)]
    [InlineData(PartForms.Server)]
    public void NoBrandAlwaysWins(string form)
    {
        foreach (PartKind kind in form == PartForms.Server ? TestGames.Data.Balance.ServerParts : TestGames.Data.Balance.Parts)
        {
            foreach (Brand brand in kind.Brands)
            {
                foreach (Brand other in kind.Brands.Where(other => other != brand))
                {
                    // Memory has to cost more per GB, otherwise the bigger brand would always be the better deal.
                    bool isNeverWorse = brand.Price / brand.Memory <= other.Price / other.Memory && brand.Watts <= other.Watts
                        && brand.Speed >= other.Speed && brand.Cools >= other.Cools && brand.Memory >= other.Memory;
                    Assert.False(isNeverWorse, $"{kind.Name}: {brand.Name} is never worse than {other.Name}");
                }
            }
        }
    }

    /// <summary>A second GPU module and a better one bring about the same for the money, so both make sense.</summary>
    [Fact]
    public void FillingTheRackAndBetterModulesBothMakeSense()
    {
        for (int tier = 0; tier < 12; tier++)
        {
            PartInfo now = Module(PartKinds.Gpu, tier);
            PartInfo better = Module(PartKinds.Gpu, tier + 1);
            double second = Math.Log(2) / now.Price;
            double upgrade = Math.Log((now.Memory + better.Memory) / now.Memory) / better.Price;
            Assert.InRange(upgrade / second, 0.6, 1.5);
        }
    }

    [Fact]
    public void EveryModuleHasAReason()
    {
        for (int tier = 0; tier < 12; tier++)
        {
            PartInfo gpu = Module(PartKinds.Gpu, tier);

            // Memory: a much bigger model for less money than a second GPU module, but it answers more slowly.
            PartInfo ram = Module(PartKinds.Ram, tier);
            Assert.True(ram.Price < gpu.Price * 0.6 && ram.Memory >= gpu.Memory);

            // Storage: cheaper than an SSD, but it needs a bay.
            PartInfo storage = Module(PartKinds.Ssd, tier);
            PartInfo ssd = Enumerable.Range(0, 30).Select(index => _parts.Get(new PartId(PartKinds.Ssd, index, 0))).First(part => part.Memory >= storage.Memory * 0.9);
            Assert.True(storage.Price < ssd.Price, $"{storage.Name} for {storage.Price}, {ssd.Name} for {ssd.Price}");

            // Processor and network: some speed for a small part of the price.
            Assert.True(Module(PartKinds.Cpu, tier).Price < gpu.Price * 0.2 && Module(PartKinds.Cpu, tier).Answers >= 40);
            Assert.True(Module(PartKinds.Network, tier).Price < gpu.Price * 0.2 && Module(PartKinds.Network, tier).Loss > Module(PartKinds.Network, tier + 1).Loss);
        }
    }

    private PartInfo Module(string kind, int tier) => _parts.Get(new PartId(kind, tier, 0, PartForms.Server));

    /// <summary>All games of the tests at the same time: first the three styles, then the players who are compared.</summary>
    private static Report[] PlayUsual() =>
        PlayAll([.. Styles.Select(style => (style, 1, LastGoal)), .. Compared.Select(style => (style, 1, ComparedGoal))]);

    private static Report[] PlayAll((Style Style, int Seed, double Goal)[] games) =>
        [.. games.AsParallel().AsOrdered().WithDegreeOfParallelism(Math.Max(games.Length, 1)).Select(game => Get(game.Style, game.Seed, game.Goal))];

    private static Report Get(Style style, int seed, double goal) =>
        Reports.GetOrAdd((style, seed, goal), key => new Lazy<Report>(() => new ScriptedPlayer(key.Item1, key.Item2).Play(key.Item3))).Value;

    /// <param name="GoodShare">How often the player finds the best answer.</param>
    /// <param name="Ratings">After how many ratings the training is finished.</param>
    /// <param name="ReadingSeconds">Time for reading and choosing. Noise and syllables of small models only need half of it.</param>
    /// <param name="BreakSeconds">Time between two trainings: comparing, quantizing, releasing, planning the next one.</param>
    /// <param name="ActionSeconds">One thing in the garage or in the shop: buying, carrying a package, installing a part.</param>
    /// <param name="TokenSeconds">Finding one token by hand.</param>
    /// <param name="PhoneShare">How often the player makes a model small enough for phones, instead of only for laptops.</param>
    /// <param name="RsiShare">In how many trainings a model rates instead of the player, as soon as that is possible.</param>
    private sealed record Style(
        string Name, double GoodShare, int Ratings, double ReadingSeconds, double BreakSeconds, double ActionSeconds, double TokenSeconds,
        double PhoneShare, double RsiShare)
    {
        public bool SearchesTokens { get; init; } = true;

        /// <summary>Which brand of each part this player likes.</summary>
        public int Brand { get; init; }
    }

    /// <summary>When something happened for the first time, in minutes.</summary>
    private sealed class Report(Style style, int seed)
    {
        public Dictionary<string, double> Minutes { get; } = [];

        public List<string> Diary { get; } = [];

        /// <summary>Longest time without a purchase, an unlock, a new stage, garage or kind.</summary>
        public double LongestWait { get; set; }

        public double LongestWaitAt { get; set; }

        /// <summary>The same, but only up to the big goal.</summary>
        public double LongestWaitToGoal { get; set; }

        /// <summary>Of the last model.</summary>
        public double LettersPerToken { get; set; }

        public int Trainings { get; set; }

        public int RsiTrainings { get; set; }

        public double RsiAccuracy { get; set; }

        public double Get(string name) => Minutes.GetValueOrDefault(name, double.PositiveInfinity);

        public override string ToString() =>
            $"{style.Name} {seed}: " + string.Join(", ", Minutes.Select(entry => $"{entry.Key} {entry.Value:0}"))
            + $" min | wait {LongestWait:0.0} at {LongestWaitAt:0} (to 300B {LongestWaitToGoal:0.0}) | {Trainings} trainings, {RsiTrainings} RSI with {RsiAccuracy:0.00}";
    }

    /// <summary>Something the player wants to have.</summary>
    private sealed record Wish(string Name, double Price, Func<bool> Buy);

    /// <summary>Plays like a sensible human: every action takes time, and there is only one pair of hands.</summary>
    private sealed class ScriptedPlayer
    {
        private const double StepSeconds = 0.5;
        private const double LongestHours = 16;

        /// <summary>One bay of each rack is for another module.</summary>
        private const int GpuBays = Pc.BayCount - 1;

        /// <summary>Things up to this share of what the player saves for are bought at once.</summary>
        private const double Cheap = 0.12;

        private readonly HashSet<string> _kinds = [];
        private readonly Style style;
        private readonly Game _game;
        private readonly StateSender? _sender;
        private readonly Random _random;
        private readonly Report _report;
        private double _busyUntil;
        private Action? _work;
        private double _taskReady = -1;
        private bool _isTested;
        private double _nextShopping;
        private double _patientUntil;
        private double _lastNews;
        private double _knownBest = -1;
        private int _knownUnlocks;

        /// <param name="isGuest">Plays in the game of a host, without any delay.</param>
        public ScriptedPlayer(Style style, int seed, bool isGuest = false)
        {
            this.style = style;
            _random = new Random(seed);
            _report = new Report(style, seed);
            HostGame = _game = TestGames.Create(seed);
            if (isGuest)
            {
                _sender = new StateSender(HostGame);
                _game = Game.CreateCopy(TestGames.Data, TestGames.Transfer(new StateMessage(_sender.CreateFull())).Update, command =>
                {
                    Commands++;
                    Assert.True(HostGame.Execute(TestGames.Transfer(new CommandMessage(command)).Command, 1), $"refused: {command}");
                    Synchronize();
                });
            }
        }

        /// <summary>The game with the real rules, for a guest the one of the host.</summary>
        public Game HostGame { get; }

        /// <summary>For a guest the copy, otherwise the same as the one of the host.</summary>
        public Game SeenGame => _game;

        public int Commands { get; private set; }

        public int Updates { get; private set; }

        public long SentBytes { get; private set; }

        private GameState State => _game.State;

        private double Now => State.PlaySeconds;

        public Report Play(double goal)
        {
            // The first tokens are found before the first training.
            FindTokens(10);
            while (State.BestParameters < goal && Now < LongestHours * 3600)
            {
                HostGame.Step(StepSeconds);
                Synchronize();
                Assert.False(State.IsFuseTripped, "the player never overloads the fuse");
                WriteDiary();
                if (Now >= _busyUntil)
                {
                    Action? work = _work;
                    _work = null;
                    work?.Invoke();
                    if (Now >= _busyUntil)
                    {
                        Act();
                    }
                }
            }

            _report.RsiAccuracy /= Math.Max(1, _report.RsiTrainings);
            WriteDiary();
            Note("end");
            return _report;
        }

        private void Synchronize()
        {
            if (_sender == null)
            {
                return;
            }

            byte[] bytes = new StateMessage(_sender.CreateUpdate(withChecksum: Updates % 50 == 0)).Write();
            Updates++;
            SentBytes += bytes.Length;
            Assert.True(_game.Apply(((StateMessage)OnlineMessage.Read(bytes, OnlineMessage.LongestFromHost)!).Update), "the copy is different");
        }

        private void Act()
        {
            if (State.Package.Count > 0)
            {
                FetchPackage();
            }
            else if (State.Pcs.Any(CanSwitchOn))
            {
                Work(style.ActionSeconds / 2, SwitchAllOn);
            }
            else if (Now >= _nextShopping && GoShopping())
            {
            }
            else if (State.Run is not { } run)
            {
                StartTraining();
            }
            else if (_game.TrainingPcs(run).Count > 0 && !run.IsTesting)
            {
                Rate(run);
            }
        }

        private void Work(double seconds, Action? finish = null)
        {
            _busyUntil = Now + seconds;
            _work = finish;
        }

        // ---------- training ----------

        private void Rate(TrainingRun run)
        {
            bool isRsi = _game.IsRsiRating;
            // A model rates without the player, so it may take a bit longer.
            if (run.RatingCount >= style.Ratings * (isRsi ? 1.3 : 1))
            {
                if (!_isTested)
                {
                    _isTested = _game.StartTest();
                    return;
                }

                FinishTraining();
            }
            else if (isRsi)
            {
                Work(5);
            }
            else if (run.Task == null)
            {
                SendPrompt(run);
                _taskReady = -1;
            }
            else if (run.Task.IsWritten)
            {
                _taskReady = _taskReady < 0 ? Now : _taskReady;
                if (Now - _taskReady >= style.ReadingSeconds * (run.Parameters < 1e6 ? 0.5 : 1))
                {
                    bool isMedium = run.Task.Type is TaskType.PickBest or TaskType.SortAnswers && _random.Next(3) > 0;
                    TestGames.Answer(_game, _random.NextDouble() < style.GoodShare ? 2 : isMedium ? 1 : 0);
                    _taskReady = -1;
                }
            }
        }

        private void SendPrompt(TrainingRun run)
        {
            if (run.FocusId == null)
            {
                List<string> chosen = ChooseFocuses(run);
                _game.ChooseFocus(chosen.MinBy(focus => run.Skills.GetValueOrDefault(focus))!);
            }

            _game.SendPrompt(0);
        }

        /// <summary>The three best skills count, for a specialist those of its field.</summary>
        private List<string> ChooseFocuses(TrainingRun run)
        {
            string[] own = [.. _game.Data.GetModelKind(run.Kind).Focuses];
            string[] possible = [.. _game.GetFocuses(run).Select(focus => focus.Id)];
            return [.. (possible.Any(own.Contains) ? possible.Where(own.Contains) : possible).Take(3)];
        }

        private void FinishTraining()
        {
            _game.FinishTraining();
            _game.KeepModel();
            AiModel model = State.Models[^1];
            _report.Trainings++;
            _report.LettersPerToken = model.LettersPerToken;
            _isTested = false;
            // Everybody finds out that 8 bits bring more buyers. Even fewer bits for the right layers need more care.
            bool isCareful = _random.NextDouble() < style.PhoneShare;
            int[] layers = [.. Enumerable.Range(0, Game.LayerCount).OrderBy(layer => model.LayerSensitivity[layer])];
            foreach (int layer in layers)
            {
                _game.SetLayerBits(model, layer, isCareful && layers[..8].Contains(layer) ? 4 : 8);
            }

            _game.ReleaseModel(model);
            _nextShopping = 0;
            _patientUntil = Now + style.BreakSeconds + 75;
            foreach (Pc pc in State.Pcs.Where(pc => pc.Job.Type == MachineJobType.TokenSearch))
            {
                // Next time another model or machine may be better.
                _game.StopJob(pc);
            }

            bool isSearching = style.SearchesTokens && State.Pcs.Count(_game.IsRunning) > 1;
            Work(style.BreakSeconds, () => FindTokens(isSearching ? 0 : 3));
        }

        private void StartTraining()
        {
            double vram = _game.BestVram;
            Pc[] machines = [.. _game.RunningPcs];
            if (machines.Length == 0)
            {
                return;
            }

            // Nobody starts with the old GPU while the new one is already on its way, but nobody waits for long either.
            if (Now < _patientUntil && State.Orders.Any(order => order.DatasetId != null || order.Part?.Kind is PartKinds.Gpu or PartKinds.Ssd or PartKinds.Board or PartKinds.Psu))
            {
                Work(StepSeconds);
                return;
            }

            foreach (Pc pc in machines)
            {
                _game.StopJob(pc);
            }

            // The kind whose income grows most in the next minutes. A clearly bigger general model always helps to unlock something.
            var plans = new List<(Dictionary<string, double> Mix, double Size, double Gain)>();
            foreach (ModelKind kind in _game.Data.Balance.Kinds)
            {
                if (GetMix(kind.Id) is not { } mix)
                {
                    continue;
                }

                double size = Math.Min(vram, _game.GetDataLimit(mix));
                if (kind.Id == "general")
                {
                    size = Stretch(size, _game.GetDataLimit(mix));
                }

                double gain = GetExtraIncome(kind.Id, mix, size);
                if (size > State.BestParameters * 1.3)
                {
                    gain = Math.Max(gain, 0) + GetNewIncome(kind.Id, mix, size);
                }

                plans.Add((mix, size, gain));
            }

            var best = plans.MaxBy(plan => plan.Gain);
            MakeRoom(best.Size);
            double chosen = Math.Min(best.Size, _game.StorageFree);
            Tokenizer tokenizer = State.Tokenizers[0];
            if (chosen < Game.SmallestModel || !_game.StartTraining(chosen, best.Mix, tokenizer))
            {
                Work(10);
                return;
            }

            GiveJobs();
        }

        private Dictionary<string, double>? GetMix(string kind)
        {
            Dataset? GetBest(string id) => State.DatasetIds.Select(_game.Data.GetDataset).Where(dataset => dataset.Kind == id).MaxBy(dataset => dataset.Supports);
            Dataset general = GetBest("general")!;
            if (kind == "general")
            {
                return new Dictionary<string, double> { [general.Id] = 1 };
            }

            return GetBest(kind) is { } special ? new Dictionary<string, double> { [general.Id] = 0.3, [special.Id] = 0.7 } : null;
        }

        /// <summary>A part of the model may lie in the RAM, if that is still fast enough and unlocks something new.</summary>
        private double Stretch(double size, double data)
        {
            double limit = Math.Min(data, _game.GetMemoryLimit());
            double unlock = GetUnlockSizes().Where(from => from > Math.Max(size, State.BestParameters) && from <= limit).DefaultIfEmpty(0).Min();
            return unlock > 0 && _game.GetTokensPerSecond(unlock, _game.RunningPcs) >= 8 ? unlock : size;
        }

        private IEnumerable<double> GetUnlockSizes()
        {
            if (_game.NextGarage is { } garage)
            {
                yield return garage.UnlockedFrom;
            }

            foreach (string form in State.Pcs.Select(pc => pc.Form).Distinct())
            {
                yield return _game.GetUnlockSize(new PartId(PartKinds.Gpu, _game.GetHighestTier(PartKinds.Gpu, form) + 1, 0, form));
            }
        }

        private double GetNewIncome(string kind, Dictionary<string, double> mix, double size)
        {
            const double marketFactor = 5.2;
            State.Releases.TryGetValue(kind, out Release? release);
            double growth = release == null ? 2 : size / release.Parameters;
            double novelty = growth < 0.95 ? 0 : Math.Clamp(0.7 + 0.3 * Math.Log(growth) / Math.Log(1.8), 0.7, 1);
            return marketFactor * 1.1 * 0.35 * Math.Sqrt((size + 15_000) / 1000) * _game.GetKindValue(kind, mix) * novelty * GetUsualShare(0);
        }

        private double GetExtraIncome(string kind, Dictionary<string, double> mix, double size)
        {
            double before = State.Releases.TryGetValue(kind, out Release? release) ? release.StartValue * GetUsualShare(release.Age) : 0;
            return GetNewIncome(kind, mix, size) - before;
        }

        private double GetUsualShare(double age) => (_game.GetValueShare(age) + _game.GetValueShare(age + 300) + _game.GetValueShare(age + 600)) / 3;

        /// <summary>Deletes what is no longer needed, and at last what earns next to nothing.</summary>
        private void MakeRoom(double size)
        {
            // For every machine the biggest model that it can hold stays, for RSI and the token search.
            int[] workers = [.. State.Pcs.Select(pc => State.Models.Where(model => _game.GetFit(model.Parameters, pc).Fits).MaxBy(model => model.Parameters)?.Id ?? 0)];
            bool IsSold(AiModel model) => State.Releases.Values.Any(release => release.ModelId == model.Id);
            AiModel[] useless = [.. State.Models.Where(model => !IsSold(model) && !workers.Contains(model.Id)).OrderBy(model => model.Parameters)];
            AiModel[] old = [.. State.Models.Except(useless).Where(model => _game.GetIncome(model.Kind) < _game.Income * 0.12 || !IsSold(model)).OrderByDescending(model => model.Parameters)];
            foreach (AiModel model in useless.Concat(old))
            {
                if (_game.StorageFree < size)
                {
                    _game.DeleteModel(model);
                }
            }
        }

        /// <summary>One free machine rates, all others search for tokens.</summary>
        private void GiveJobs()
        {
            TrainingRun run = State.Run!;
            Pc[] free = [.. _game.RunningPcs.Where(_game.IsFree)];
            var helpers = free.SelectMany(pc => State.Models.Where(model => _game.GetRsiProblem(model, pc) == null).Select(model => (Pc: pc, Model: model)))
                .Where(helper => _game.GetHelperAccuracy(helper.Model) >= 0.55).ToArray();
            if (helpers.Length > 0)
            {
                if (_random.NextDouble() < style.RsiShare)
                {
                    double writing = 60 / Math.Max(1, _game.GetTokensPerSecond(run.Parameters, _game.TrainingPcs(run)));
                    var best = helpers.MaxBy(helper => (_game.GetHelperAccuracy(helper.Model) - 0.3) / (1 + writing + _game.GetRsiReadingSeconds(helper.Model, helper.Pc)));
                    _game.StartRsi(best.Model, best.Pc, ChooseFocuses(run));
                    _report.RsiTrainings++;
                    _report.RsiAccuracy += _game.GetHelperAccuracy(best.Model);
                }
            }

            foreach (Pc pc in style.SearchesTokens ? free.Where(_game.IsFree) : [])
            {
                AiModel? model = State.Models.Where(model => _game.GetFit(model.Parameters, pc).Fits)
                    .MaxBy(model => _game.GetTokenSearchChance(model) / _game.GetTokenSearchSeconds(model, pc));
                if (model != null)
                {
                    _game.StartTokenSearch(model, pc);
                }
            }
        }

        private void FindTokens(int count)
        {
            Tokenizer tokenizer = State.Tokenizers[0];
            foreach (string id in State.DatasetIds)
            {
                // The texts of a new dataset only matter if they are really new.
                string group = _game.Data.GetDataset(id).TextGroup;
                if (tokenizer.DatasetIds.All(known => _game.Data.GetDataset(known).TextGroup != group))
                {
                    _game.ToggleTokenizerDataset(tokenizer, id);
                }
            }

            int added = 0;
            for (int number = 0; number < count && _game.GetFreeSlots(tokenizer) > 0; number++)
            {
                int free = _game.GetFreeSlots(tokenizer);
                // By hand it is always a pair, whole words are only possible with many slots.
                var candidates = _game.TokenizerRules.FindCandidates(tokenizer.Tokens, tokenizer.DatasetIds, 80, _game.TokenizerGen);
                string[] good = [.. candidates.Where(candidate => candidate.Cost <= free && candidate.Token.Length <= (_game.CanMarkWords ? 12 : 3)).Take(6).Select(candidate => candidate.Token)];
                if (good.Length > 0)
                {
                    // Not a command, so it always happens in the real game.
                    HostGame.State.Tokenizers[0].Tokens.Add(good[_random.Next(good.Length)]);
                    Synchronize();
                    added++;
                }
            }

            Work(added * style.TokenSeconds);
        }

        // ---------- packages and installing ----------

        private void FetchPackage()
        {
            int count = State.Package.Count;
            Work(style.ActionSeconds, () =>
            {
                _game.Unpack();
                foreach (int machine in Plan(State.Inventory).Changed)
                {
                    _game.SwitchPc(State.Pcs[machine], false);
                }

                Work((1 + count) * style.ActionSeconds, Install);
            });
        }

        private void Install()
        {
            while (FindPlace(State.Pcs, State.Inventory) is var (part, machine, slot))
            {
                Pc pc = State.Pcs[machine];
                _game.SwitchPc(pc, false);
                Assert.True(_game.Install(pc, part, slot), $"{part} into {_game.GetMachineName(pc)}: {_game.GetInstallProblem(pc, part)}");
            }

            foreach (PartId left in State.Inventory.ToArray())
            {
                _game.Sell(left);
            }

            SwitchAllOn();
        }

        private void SwitchAllOn()
        {
            foreach (Pc pc in State.Pcs.Where(CanSwitchOn).OrderByDescending(pc => _game.GetVram([pc])))
            {
                if (CanSwitchOn(pc))
                {
                    Assert.True(_game.SwitchPc(pc, true), _game.GetPowerProblem(pc));
                    if (pc.IsServer)
                    {
                        Note($"server {_game.GetPlaceIndex(pc) + 1}");
                    }
                }
            }

            if (State.Models.Any(model => State.Pcs.Count(pc => _game.IsRunning(pc) && _game.GetFit(model.Parameters, pc).Fits) > 1))
            {
                Note("RSI");
            }
        }

        private bool CanSwitchOn(Pc pc) => !pc.IsOn && pc.IsComplete && _game.UsedWatts + _game.GetPcWatts(pc) <= _game.FuseWatts;

        /// <summary>
        /// The next part that makes a machine better. The best machine always gets the new parts, what it had before goes into
        /// the next one.
        /// </summary>
        private (PartId Part, int Machine, int Slot)? FindPlace(List<Pc> pcs, IEnumerable<PartId> inventory)
        {
            foreach (PartId part in inventory.Distinct().OrderBy(part => PartKinds.All.ToList().IndexOf(part.Kind)).ThenByDescending(part => part.Tier))
            {
                foreach (Pc pc in pcs.Where(pc => pc.Form == part.Form).OrderByDescending(pc => _game.GetVram([pc])))
                {
                    if (FindSlot(pc, part) is { } slot && HasPowerWith(pc, part, slot))
                    {
                        return (part, pcs.IndexOf(pc), slot);
                    }
                }
            }

            return null;
        }

        /// <summary>Slot or bay for a part that makes this machine better, -1 if the part has a place of its own, null if it does not help.</summary>
        private int? FindSlot(Pc pc, PartId part)
        {
            if (part.Kind == PartKinds.Gpu || (pc.IsServer && PartKinds.Modules.Contains(part.Kind)))
            {
                List<PartId?> places = pc.IsServer ? pc.Bays : pc.Gpus;
                int usable = pc.IsServer ? places.Count : _game.CountGpuSlots(pc);
                if (!pc.IsServer && !(pc.Parts.ContainsKey(PartKinds.Case) && pc.Parts.ContainsKey(PartKinds.Board)))
                {
                    return null;
                }

                int[] same = [.. Enumerable.Range(0, usable).Where(place => places[place]?.Kind == part.Kind)];
                int most = !pc.IsServer ? usable : part.Kind == PartKinds.Gpu ? GpuBays : same.Length == 0 && pc.Bays.OfType<PartId>().Any(module => module.Kind != PartKinds.Gpu) ? 0 : 1;
                int empty = Enumerable.Range(0, usable).Where(place => places[place] == null).DefaultIfEmpty(-1).First();
                if (same.Length < most && empty >= 0)
                {
                    return empty;
                }

                return same.Where(place => places[place]!.Tier < part.Tier).OrderBy(place => places[place]!.Tier).Select(place => (int?)place).FirstOrDefault();
            }

            bool isPossible = pc.IsServer || part.Kind == PartKinds.Case
                || (pc.Parts.ContainsKey(PartKinds.Case) && (part.Kind is PartKinds.Board or PartKinds.Ssd or PartKinds.Psu || pc.Parts.ContainsKey(PartKinds.Board))
                    && (part.Kind != PartKinds.Cooler || pc.Parts.ContainsKey(PartKinds.Cpu)));
            return isPossible && (!pc.Parts.TryGetValue(part.Kind, out PartId? old) || old.Tier < part.Tier) ? -1 : null;
        }

        private bool HasPowerWith(Pc pc, PartId part, int slot)
        {
            Pc changed = Clone(pc);
            Put(changed, part, slot);
            return !changed.Parts.TryGetValue(PartKinds.Psu, out PartId? psu) || _game.GetPcWatts(changed) <= _game.Parts.Get(psu).Provides;
        }

        private static Pc Clone(Pc pc) => new() { Form = pc.Form, Parts = new(pc.Parts), Gpus = [.. pc.Gpus], Bays = [.. pc.Bays], IsOn = pc.IsOn };

        private static PartId? Put(Pc pc, PartId part, int slot)
        {
            PartId? old;
            if (slot < 0)
            {
                old = pc.Parts.GetValueOrDefault(part.Kind);
                pc.Parts[part.Kind] = part;
                return old;
            }

            List<PartId?> places = pc.IsServer ? pc.Bays : pc.Gpus;
            old = places[slot];
            places[slot] = part;
            return old;
        }

        /// <summary>The machines as they are after installing these parts.</summary>
        private (List<Pc> Pcs, HashSet<int> Changed) Plan(IEnumerable<PartId> parts)
        {
            List<Pc> pcs = State.Pcs.ConvertAll(Clone);
            List<PartId> open = [.. parts];
            HashSet<int> changed = [];
            while (FindPlace(pcs, open) is var (part, machine, slot))
            {
                open.Remove(part);
                changed.Add(machine);
                if (Put(pcs[machine], part, slot) is { } old)
                {
                    open.Add(old);
                }
            }

            return (pcs, changed);
        }

        // ---------- shopping ----------

        private bool GoShopping()
        {
            const int mostThings = 12;
            _nextShopping = Now + 10;
            int count = 0;
            while (count < mostThings && FindPurchase() is { } wish)
            {
                Assert.True(wish.Buy(), $"cannot buy {wish.Name}");
                count++;
            }

            if (count > 0)
            {
                Work(style.ActionSeconds * (1 + 0.5 * count));
            }

            return count > 0;
        }

        /// <summary>Saves for the first wish that is too expensive. Only cheap things are still bought meanwhile.</summary>
        private Wish? FindPurchase()
        {
            double saving = double.PositiveInfinity;
            foreach (Wish wish in GetWishes())
            {
                if (wish.Price > saving * Cheap)
                {
                    continue;
                }

                if (State.Money >= wish.Price)
                {
                    return wish;
                }

                saving = Math.Min(saving, wish.Price);
            }

            return null;
        }

        private IEnumerable<Wish> GetWishes()
        {
            List<Pc> pcs = Plan(State.Inventory.Concat(State.Package).Concat(State.Orders.Select(order => order.Part).OfType<PartId>())).Pcs;
            List<Dataset> owned = [.. State.DatasetIds.Concat(State.Orders.Select(order => order.DatasetId).OfType<string>()).Select(_game.Data.GetDataset)];
            double vram = pcs.Where(pc => pc.IsComplete).Select(pc => _game.GetVram([pc])).DefaultIfEmpty(0).Max();
            double data = owned.Where(dataset => dataset.Kind == "general").Max(dataset => dataset.Supports);
            double watts = pcs.Where(pc => pc.IsComplete).Sum(_game.GetPcWatts);

            // What is already there has to run.
            foreach (Wish wish in GetPowerWishes(watts))
            {
                yield return wish;
            }

            // The second machine is worth more than the next GPU, because it rates.
            foreach (Wish wish in GetPcWishes(pcs, 2, vram))
            {
                yield return wish;
            }

            if (_game.NextGarage is { } garage && State.BestParameters >= garage.UnlockedFrom)
            {
                yield return new Wish(garage.Name, garage.Price, _game.BuyGarage);
            }

            double size = Math.Min(vram, data);
            if (GetStorageWish(pcs, 1.2 * size + State.Releases.Values.Sum(release => release.Parameters)) is { } storage)
            {
                yield return storage;
            }

            Dataset[] offered = [.. _game.GetOfferedDatasets().Except(owned)];
            foreach (Dataset special in offered.Where(dataset => dataset.Kind != "general" && IsWorthIt(dataset, owned, vram, data)).OrderBy(dataset => dataset.Price))
            {
                yield return BuyDataset(special);
            }

            Dataset? general = offered.Where(dataset => dataset.Kind == "general" && dataset.Supports > data).MinBy(dataset => dataset.Price);
            if (general != null && data <= vram * 1.05)
            {
                yield return BuyDataset(general);
            }

            Wish? memory = FindMemoryWish(pcs, vram, watts);
            if (memory != null)
            {
                yield return memory;
            }

            // Everything else is only bought while it is cheap.
            if (general != null && data > vram * 1.05)
            {
                yield return BuyDataset(general);
            }

            foreach (Wish wish in GetPcWishes(pcs, 4, vram).Concat(GetExtras(pcs, Math.Min(memory?.Price ?? 0, general?.Price ?? double.PositiveInfinity) * Cheap)))
            {
                yield return wish;
            }
        }

        private Wish BuyDataset(Dataset dataset) => new(dataset.Name, dataset.Price, () => _game.BuyDataset(dataset.Id));

        private Wish BuyPart(string kind, int tier, string form = PartForms.Pc)
        {
            PartInfo info = _game.Parts.Get(Choose(kind, tier, form));
            return new Wish(info.Name, info.Price, () => _game.Buy(info.Id));
        }

        /// <summary>Every playing style has its favourite brands.</summary>
        private PartId Choose(string kind, int tier, string form = PartForms.Pc) =>
            new(kind, tier, style.Brand % _game.Data.GetKind(kind, form).Brands.Count, form);

        private IEnumerable<Wish> GetPowerWishes(double watts)
        {
            if (watts > _game.FuseWatts && State.Orders.All(order => order.Upgrade != "fuse"))
            {
                yield return new Wish(_game.NextFuse!.Name, _game.NextFuse.Price, _game.BuyFuse);
            }

            if (_game.HeatFactor < 0.85 && State.Orders.All(order => order.Upgrade != "cooling"))
            {
                yield return new Wish(_game.NextCooling!.Name, _game.NextCooling.Price, _game.BuyCooling);
            }
        }

        private bool IsWorthIt(Dataset dataset, List<Dataset> owned, double vram, double data)
        {
            const double paybackSeconds = 600;
            double now = owned.Where(own => own.Kind == dataset.Kind).Select(own => own.Supports).DefaultIfEmpty(0).Max();
            double size = Math.Min(vram, Math.Min(data / 0.3, dataset.Supports / 0.7));
            var mix = new Dictionary<string, double> { ["lists"] = 0.3, [dataset.Id] = 0.7 };
            return size > now / 0.7 * 1.3 && GetExtraIncome(dataset.Kind, mix, size) * paybackSeconds > dataset.Price;
        }

        /// <summary>Places for PCs and the parts they are missing.</summary>
        private IEnumerable<Wish> GetPcWishes(List<Pc> pcs, int count, double vram)
        {
            foreach (Pc pc in pcs.Where(pc => !pc.IsServer).Take(count).Where(pc => !pc.IsComplete))
            {
                // A bit weaker than the best machine, and not more than its power supply can take.
                int card = Enumerable.Range(0, _game.GetHighestTier(PartKinds.Gpu)).LastOrDefault(tier => GetMemory(PartKinds.Gpu, tier + 1) <= vram);
                while (card > 0 && !HasPowerWith(pc, Choose(PartKinds.Gpu, card), 0))
                {
                    card--;
                }

                double needed = _game.Parts.Get(Choose(PartKinds.Gpu, card)).Watts + 40;
                foreach (string kind in pc.MissingKinds.OrderBy(kind => kind == PartKinds.Gpu ? 1 : 0))
                {
                    yield return BuyPart(kind, kind == PartKinds.Gpu ? card : kind == PartKinds.Psu ? FindPowerSupply(needed, PartForms.Pc) : 0);
                }
            }

            if (pcs.Count(pc => !pc.IsServer) < count && _game.NextPlace is { } place && State.BestParameters >= place.UnlockedFrom)
            {
                yield return new Wish("Place", place.Price, _game.BuyPlace);
            }
        }

        private double GetMemory(string kind, int tier, string form = PartForms.Pc) => _game.Parts.Get(Choose(kind, tier, form)).Memory;

        private int FindPowerSupply(double watts, string form, int from = 0)
        {
            int highest = _game.GetHighestTier(PartKinds.Psu, form);
            return Enumerable.Range(from, Math.Max(1, highest - from + 1)).FirstOrDefault(tier => _game.Parts.Get(Choose(PartKinds.Psu, tier, form)).Provides >= watts, highest);
        }

        /// <summary>The cheapest way to get enough storage: a bigger SSD in one of the PCs or a storage module.</summary>
        private Wish? GetStorageWish(List<Pc> pcs, double needed)
        {
            double missing = needed - pcs.SelectMany(pc => pc.GetParts(PartKinds.Ssd)).Sum(part => _game.Parts.Get(part).Memory);
            if (missing <= 0)
            {
                return null;
            }

            var options = new List<(Wish Wish, double Gain)>();
            foreach (Pc pc in pcs)
            {
                PartId? old = pc.GetParts(PartKinds.Ssd).FirstOrDefault();
                for (int tier = (old?.Tier ?? -1) + 1; tier <= _game.GetHighestTier(PartKinds.Ssd, pc.Form); tier++)
                {
                    if (FindSlot(pc, Choose(PartKinds.Ssd, tier, pc.Form)) != null)
                    {
                        options.Add((BuyPart(PartKinds.Ssd, tier, pc.Form), GetMemory(PartKinds.Ssd, tier, pc.Form) - (old == null ? 0 : _game.Parts.Get(old).Memory)));
                    }
                }
            }

            return options.Count == 0 ? null
                : options.Where(option => option.Gain >= missing).OrderBy(option => option.Wish.Price).Select(option => option.Wish).FirstOrDefault()
                    ?? options.MaxBy(option => option.Gain).Wish;
        }

        /// <summary>The way to a bigger model that costs the least for what it brings: more or better GPUs in a PC or in a server.</summary>
        /// <returns>The first thing to buy for it, null if the shop has nothing better yet.</returns>
        private Wish? FindMemoryWish(List<Pc> pcs, double vram, double allWatts)
        {
            (double Score, Wish? First) best = (0, null);
            foreach (string form in pcs.Select(pc => pc.Form).Distinct())
            {
                Pc pc = pcs.Where(pc => pc.Form == form).MaxBy(pc => _game.GetVram([pc]))!;
                if (!pc.IsServer && !pc.IsComplete)
                {
                    continue;
                }

                int firstBoard = pc.IsServer ? 0 : pc.Parts[PartKinds.Board].Tier;
                for (int board = firstBoard; board < (pc.IsServer ? 1 : 4); board++)
                {
                    int slots = pc.IsServer ? GpuBays : board + 1;
                    double[] old = [.. pc.GetParts(PartKinds.Gpu).Select(gpu => _game.Parts.Get(gpu).Memory)];
                    for (int tier = 0; tier <= _game.GetHighestTier(PartKinds.Gpu, form); tier++)
                    {
                        PartInfo card = _game.Parts.Get(Choose(PartKinds.Gpu, tier, form));
                        for (int count = 1; count <= slots; count++)
                        {
                            double memory = old.Concat(Enumerable.Repeat(card.Memory, count)).OrderDescending().Take(slots).Sum();
                            if (memory < vram * 1.3)
                            {
                                continue;
                            }

                            var wishes = new List<Wish>();
                            Pc changed = Clone(pc);
                            for (int number = 0; number < count; number++)
                            {
                                List<PartId?> places = pc.IsServer ? changed.Bays : changed.Gpus;
                                int place = pc.IsServer && !places.Contains(null) || !pc.IsServer && places.Take(slots).All(gpu => gpu != null)
                                    ? places.IndexOf(places.Where(gpu => gpu?.Kind == PartKinds.Gpu).MinBy(gpu => gpu!.Tier)) : places.IndexOf(null);
                                places[place] = card.Id;
                            }

                            double watts = _game.GetPcWatts(changed) * 1.05;
                            PartId? psu = pc.Parts.GetValueOrDefault(PartKinds.Psu);
                            if (allWatts - (pc.IsComplete ? _game.GetPcWatts(pc) : 0) + watts > _game.FuseWatts && State.Orders.All(order => order.Upgrade != "fuse"))
                            {
                                wishes.Add(new Wish(_game.NextFuse!.Name, _game.NextFuse.Price, _game.BuyFuse));
                            }

                            if (psu == null || _game.Parts.Get(psu).Provides < watts)
                            {
                                wishes.Add(BuyPart(PartKinds.Psu, FindPowerSupply(watts, form, (psu?.Tier ?? -1) + 1), form));
                            }

                            if (pc.IsServer && !pc.Parts.ContainsKey(PartKinds.Network))
                            {
                                wishes.Add(BuyPart(PartKinds.Network, 0, form));
                            }

                            if (board > firstBoard)
                            {
                                if (_game.Parts.Get(pc.Parts[PartKinds.Case]).Fits < slots)
                                {
                                    wishes.Add(BuyPart(PartKinds.Case, 1));
                                }

                                wishes.Add(BuyPart(PartKinds.Board, board));
                            }

                            wishes.AddRange(Enumerable.Repeat(BuyPart(PartKinds.Gpu, tier, form), count));
                            double score = Math.Log(memory / vram) / wishes.Sum(wish => wish.Price);
                            if (score > best.Score)
                            {
                                best = (score, wishes[0]);
                            }
                        }
                    }
                }
            }

            return best.First;
        }

        /// <summary>Faster answers, more RAM and what makes a rack complete. Always the best that is still cheap.</summary>
        private IEnumerable<Wish> GetExtras(List<Pc> pcs, double budget)
        {
            Pc[] byMemory = [.. pcs.OrderByDescending(pc => _game.GetVram([pc]))];
            foreach (Pc pc in byMemory)
            {
                foreach (string missing in pc.IsServer ? pc.MissingKinds.Where(kind => kind != PartKinds.Gpu) : [])
                {
                    yield return BuyPart(missing, 0, pc.Form);
                }

                // The second machine rates, a big model does that better than a small one.
                if (pc == byMemory.ElementAtOrDefault(1) && pc.MissingKinds.All(kind => kind == PartKinds.Gpu))
                {
                    int cards = pc.GetParts(PartKinds.Gpu).Select(gpu => gpu.Tier).DefaultIfEmpty(-1).Max();
                    int better = Enumerable.Range(0, _game.GetHighestTier(PartKinds.Gpu, pc.Form) + 1)
                        .LastOrDefault(tier => _game.Parts.Get(Choose(PartKinds.Gpu, tier, pc.Form)).Price <= budget, -1);
                    if (better > cards && FindSlot(pc, Choose(PartKinds.Gpu, better, pc.Form)) is { } place && HasPowerWith(pc, Choose(PartKinds.Gpu, better, pc.Form), place))
                    {
                        yield return BuyPart(PartKinds.Gpu, better, pc.Form);
                    }
                }

                if (!pc.IsComplete)
                {
                    continue;
                }

                // The last bay of the first rack makes answers faster, the one of the second rack holds bigger models.
                double most = pc == byMemory[0] ? budget : budget / 3;
                string[] kinds = !pc.IsServer ? [PartKinds.Cpu, PartKinds.Ram, PartKinds.Cooler, PartKinds.Case]
                    : [PartKinds.Network, _game.GetPlaceIndex(State.Pcs[pcs.IndexOf(pc)]) == 0 ? PartKinds.Cpu : PartKinds.Ram];
                foreach (string kind in kinds)
                {
                    int next = pc.GetParts(kind).Select(part => part.Tier).DefaultIfEmpty(-1).Max() + 1;
                    for (int tier = _game.GetHighestTier(kind, pc.Form); tier >= next; tier--)
                    {
                        PartId part = Choose(kind, tier, pc.Form);
                        if (_game.Parts.Get(part).Price <= most && FindSlot(pc, part) is { } slot && HasPowerWith(pc, part, slot))
                        {
                            yield return BuyPart(kind, tier, pc.Form);
                            break;
                        }
                    }
                }
            }
        }

        // ---------- diary ----------

        private void Note(string name)
        {
            if (_report.Minutes.TryAdd(name, Now / 60))
            {
                Write(name);
            }
        }

        private void Write(string text) =>
            _report.Diary.Add(FormattableString.Invariant($"{Now / 60,6:0.0} | {State.BestParameters:0.0e0} | ${State.Money:0.0e0} | ${_game.Income:0}/s | {text}"));

        private void News(string text)
        {
            double wait = (Now - _lastNews) / 60;
            if (wait > _report.LongestWait)
            {
                _report.LongestWait = wait;
                _report.LongestWaitAt = Now / 60;
                if (State.BestParameters <= BigGoal)
                {
                    _report.LongestWaitToGoal = wait;
                }
            }

            _lastNews = Now;
            Write(text);
        }

        private void WriteDiary()
        {
            while (_game.TakeEvent() is { } gameEvent)
            {
                switch (gameEvent.Type)
                {
                    case GameEventType.Purchase:
                        News($"buys {gameEvent.Text} for {gameEvent.Value:0}");
                        break;
                    case GameEventType.NewStage:
                        News($"stage {gameEvent.Text}");
                        break;
                    case GameEventType.GarageMoved:
                        Note($"garage {gameEvent.Value + 1:0}");
                        break;
                    case GameEventType.Released:
                        AiModel model = State.Models.Find(model => model.Name == gameEvent.Text)!;
                        string text = FormattableString.Invariant($"releases {gameEvent.Text} with {model.Parameters:0.0e0}, quality {model.Quality:0.00}, {model.LettersPerToken:0.00} letters, {model.Tokens.Count} of {_game.TokenLimit} tokens");
                        if (_kinds.Add(model.Kind))
                        {
                            News(text);
                        }
                        else
                        {
                            Write(text);
                        }

                        break;
                }
            }

            if (State.BestParameters > _knownBest)
            {
                _knownBest = State.BestParameters;
                int unlocks = _game.GetOfferedDatasets().Count + _game.GetHighestTier(PartKinds.Gpu)
                    + _game.Data.Balance.Garages.Count(garage => garage.UnlockedFrom <= _knownBest)
                    + (State.Pcs.Any(pc => pc.IsServer) ? _game.GetHighestTier(PartKinds.Gpu, PartForms.Server) : 0);
                if (unlocks > _knownUnlocks)
                {
                    _knownUnlocks = unlocks;
                    News("something new in the shop");
                }

                foreach ((string name, double size) in new[] { ("1M", 1e6), ("1B", 1e9), ("300B", BigGoal), ("1,000T", LastGoal) })
                {
                    if (_knownBest >= size * 0.9999)
                    {
                        Note(name);
                    }
                }
            }
        }
    }
}
