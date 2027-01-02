using TrainYourAI.Simulation.Data;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Language;
using TrainYourAI.Simulation.Online;
using TrainYourAI.Simulation.Training;

namespace TrainYourAI.Simulation;

public sealed partial class Game
{
    public const double SmallestModel = 1000;
    public const int RatingsPerFocus = 5;
    public const int TestsPerRun = 6;

    private const double TokensPerSecondInVram = 25;
    private const double GeneralGain = 0.17;
    private const double SkillGain = 0.3;
    private const double MediumShare = 0.35;
    private const double QuickTaskWeight = 0.7;
    private const double KindShare = 0.4;
    private const double FullKindShare = 0.7;
    private const double GeneralShareNeeded = 0.2;
    private const double TestLetters = 1100;
    private const int SpecialistStage = 4;

    private readonly TaskMaker _tasks;

    public RatingTask? CurrentTask => State.Run?.Task;

    /// <summary>Prompts the player can send. Empty while a task is open or no focus is chosen.</summary>
    public IReadOnlyList<RatingTask> SuggestedPrompts => State.Run is { Task: null, FocusId: not null } run ? run.Suggestions : [];

    // ---------- planning ----------

    /// <summary>The biggest model a mix is enough for. A dataset that makes up half of the mix is enough for twice its size.</summary>
    public double GetDataLimit(IReadOnlyDictionary<string, double> mix)
    {
        double total = mix.Values.Sum();
        return total <= 0 ? 0 : mix.Where(entry => entry.Value > 0).Min(entry => Data.GetDataset(entry.Key).Supports / (entry.Value / total));
    }

    /// <summary>With the best use of all general datasets the player owns.</summary>
    public double GetBestDataLimit() => State.DatasetIds.Select(Data.GetDataset).Where(dataset => dataset.Kind == GameData.GeneralKind).Max(dataset => dataset.Supports);

    /// <summary>The biggest model for a machine. Without one it is the training machine, or the biggest free one.</summary>
    public double GetMemoryLimit(Pc? pc = null)
    {
        IEnumerable<Pc> machines = pc != null ? [pc] : State.Run is { } run ? TrainingPcs(run) : RunningPcs.Where(IsFree);
        return machines.Select(machine => GetVram([machine]) + GetRam([machine])).DefaultIfEmpty(0).Max();
    }

    /// <summary>What a mix of datasets makes out of a model.</summary>
    public string GetKindOfMix(IReadOnlyDictionary<string, double> mix)
    {
        (string kind, double share) = mix.Keys.Select(id => Data.GetDataset(id).Kind)
            .Distinct()
            .Where(kind => kind != GameData.GeneralKind)
            .Select(kind => (Kind: kind, Share: GetShareOfKind(kind, mix)))
            .OrderByDescending(entry => entry.Share)
            .FirstOrDefault();
        return share >= KindShare - 1e-9 ? kind : GameData.GeneralKind;
    }

    /// <summary>Without some general texts a model never learns to speak properly.</summary>
    public double GetMixQuality(IReadOnlyDictionary<string, double> mix)
    {
        double general = GetShareOfKind(GameData.GeneralKind, mix);
        return 1 - 0.3 * Math.Max(0, GeneralShareNeeded - general) / GeneralShareNeeded;
    }

    /// <summary>The value factor of the kind. A specialist with more texts of its field is worth more.</summary>
    public double GetKindValue(string kind, IReadOnlyDictionary<string, double> mix) => kind == GameData.GeneralKind
        ? 1 : 1 + (Data.GetModelKind(kind).Value - 1) * Math.Min(1, GetShareOfKind(kind, mix) / FullKindShare);

    /// <summary>How much of a mix belongs to this kind, 0 to 1.</summary>
    private double GetShareOfKind(string kind, IReadOnlyDictionary<string, double> mix) =>
        mix.Where(entry => Data.GetDataset(entry.Key).Kind == kind).Sum(entry => entry.Value) / Math.Max(mix.Values.Sum(), 1e-9);

    /// <summary>1 if a model fits into the VRAM, up to 5 if all of it is in the RAM. Fast RAM makes it a bit better.</summary>
    public double GetSlowness(double parameters, Pc pc)
    {
        double ram = GetRam([pc]);
        double ramSpeed = ram <= 0 ? 1 : pc.GetParts(PartKinds.Ram).Select(Parts.Get).Sum(part => part.Memory * part.Speed) / ram;
        return 1 + (Balance.RamSlower / ramSpeed - 1) * Math.Max(0, 1 - GetVram([pc]) / parameters);
    }

    /// <summary>On the best of these machines, because a model always runs on a single one.</summary>
    public double GetSlowness(double parameters, IReadOnlyList<Pc> pcs) =>
        (FindBestMachine(parameters, pcs) ?? pcs.MaxBy(pc => GetVram([pc]))) is { } best ? GetSlowness(parameters, best) : Balance.RamSlower;

    /// <summary>0 if the model does not fit into this machine.</summary>
    public double GetTokensPerSecond(double parameters, Pc pc)
    {
        ModelFit fit = GetFit(parameters, pc);
        if (!pc.IsComplete || !fit.Fits)
        {
            return 0;
        }

        double cardSpeed = pc.GetParts(PartKinds.Gpu).Select(Parts.Get).Sum(gpu => gpu.Memory * gpu.Speed) / fit.Vram;
        double board = pc.IsServer ? GetNetworkSpeed(pc) : Parts.Get(pc.Parts[PartKinds.Board]).Speed;
        double cpu = 1 + pc.GetParts(PartKinds.Cpu).Sum(part => Parts.Get(part).Answers) / 100;
        return Math.Min(999, TokensPerSecondInVram * fit.Vram / (parameters * GetSlowness(parameters, pc)) * cardSpeed * board * cpu * HeatFactor);
    }

    /// <summary>1 with one GPU module. Every further one costs some speed, a better network unit loses less.</summary>
    public double GetNetworkSpeed(Pc server)
    {
        double loss = server.Parts.TryGetValue(PartKinds.Network, out PartId? network) ? Parts.Get(network).Loss / 100 : 0;
        return 1 / (1 + loss * Math.Max(0, server.GetParts(PartKinds.Gpu).Count() - 1));
    }

    /// <summary>On the best of these machines, because a model always runs on a single one.</summary>
    public double GetTokensPerSecond(double parameters, IReadOnlyList<Pc> pcs) =>
        pcs.Select(pc => GetTokensPerSecond(parameters, pc)).DefaultIfEmpty(0).Max();

    /// <summary>Why a training cannot start, null if it can.</summary>
    /// <param name="pc">The machine that shall train, null for the best free one.</param>
    public string? GetStartProblem(double parameters, IReadOnlyDictionary<string, double> mix, Pc? pc = null)
    {
        if (State.Run != null || State.FinishedModel != null)
        {
            return "Another training is not finished yet";
        }

        if (RunningPcs.Count == 0)
        {
            return "No PC is running";
        }

        if (pc != null && !IsRunning(pc))
        {
            return $"{GetMachineName(pc)} is not running";
        }

        if (pc != null && !IsFree(pc))
        {
            return GetBusyText(pc);
        }

        if (!RunningPcs.Any(IsFree))
        {
            return "All machines have a job";
        }

        if (mix.Values.Sum() <= 0)
        {
            return "Choose at least one dataset";
        }

        if (pc != null && !GetFit(parameters, pc).Fits)
        {
            return $"The model does not fit into {GetMachineName(pc)}";
        }

        if (pc == null && FindBestMachine(parameters, RunningPcs.Where(IsFree)) == null)
        {
            return FindBestMachine(parameters, RunningPcs) is { } busy ? GetBusyText(busy) : "Not enough memory in one machine";
        }

        if (parameters > GetDataLimit(mix) * 1.0001)
        {
            return "Not enough data for this size";
        }

        return parameters > StorageFree * 1.0001 ? "Not enough storage. Delete a model or get a bigger SSD" : null;
    }

    /// <param name="pc">The machine that shall train, null for the best free one.</param>
    public bool StartTraining(double parameters, IReadOnlyDictionary<string, double> mix, Tokenizer tokenizer, Pc? pc = null)
    {
        if (parameters < SmallestModel || GetStartProblem(parameters, mix, pc) != null
            || (pc ?? FindBestMachine(parameters, RunningPcs.Where(IsFree))) is not { } machine)
        {
            return false;
        }

        if (Send(new StartTraining(parameters, new Dictionary<string, double>(mix), tokenizer.Id, State.Pcs.IndexOf(machine))))
        {
            return true;
        }

        double total = mix.Values.Sum();
        var shares = mix.Where(entry => entry.Value > 0).ToDictionary(entry => entry.Key, entry => entry.Value / total);
        string kind = GetKindOfMix(shares);
        State.Run = new TrainingRun
        {
            Id = NextId(),
            Kind = kind,
            Parameters = parameters,
            Mix = shares,
            TokenizerName = tokenizer.Name,
            Tokens = [.. tokenizer.Tokens],
            LettersPerToken = TokenizerRules.MeasureMix(tokenizer.Tokens, shares),
            Tests = ChooseTests(kind, parameters),
            PcIndex = State.Pcs.IndexOf(machine),
        };
        TidyJobs();
        return true;
    }

    // ---------- rating ----------

    /// <summary>What can be practised with the current model.</summary>
    public IReadOnlyList<Focus> GetFocuses(TrainingRun run)
    {
        int stage = (int)Speech.GetStage(run.Parameters);
        string[] special = [.. Data.Balance.Kinds.SelectMany(kind => kind.Focuses)];
        List<string> own = GetOwnFocuses(run.Kind, run.Parameters);
        return [.. Balance.Focuses.Where(focus => special.Contains(focus.Id)
            ? own.Contains(focus.Id)
            : stage >= focus.FromStage && stage <= focus.ToStage)];
    }

    /// <summary>The focuses of the field of a specialist. A small one cannot build sentences yet, so it practises the normal ones.</summary>
    private List<string> GetOwnFocuses(string kind, double parameters) =>
        (int)Speech.GetStage(parameters) < SpecialistStage ? [] : Data.GetModelKind(kind).Focuses;

    public void ChooseFocus(string focusId)
    {
        if (State.Run is not { Task: null } run || GetFocuses(run).All(focus => focus.Id != focusId))
        {
            return;
        }

        if (Send(new ChooseFocus(run.Id, run.Turn, focusId)))
        {
            return;
        }

        run.Turn++;
        run.FocusId = focusId;
        run.RatingsLeft = RatingsPerFocus;
        run.Suggestions = _tasks.CreateSuggestions(focusId, Speech.GetStage(run.Parameters), run.Mix, run.Tokens);
    }

    public void SendPrompt(int index)
    {
        if (State.Run is { Task: null, IsTesting: false } run && index >= 0 && index < run.Suggestions.Count)
        {
            if (Send(new SendPrompt(run.Id, run.Turn, index)))
            {
                return;
            }

            run.Turn++;
            run.Task = run.Suggestions[index];
            run.Task.AnswerTokens = run.Task.Answers.ConvertAll(answer => TokenizerRules.SplitText(answer.Text, run.Tokens));
            run.Suggestions = [];
        }
    }

    /// <summary>PickBest: the index of the best answer.</summary>
    public void RatePick(int index)
    {
        if (GetWrittenTask(TaskType.PickBest) is { } task && index >= 0 && index < task.Answers.Count)
        {
            if (Send(new RatePick(State.Run!.Id, State.Run.Turn, index)))
            {
                return;
            }

            FinishTask(task.Answers[index].Grade, 1);
        }
    }

    /// <summary>SortAnswers: the indexes of the answers from best to worst.</summary>
    public void RateOrder(IReadOnlyList<int> order)
    {
        if (GetWrittenTask(TaskType.SortAnswers) is not { } task || order.Distinct().Count() != task.Answers.Count)
        {
            return;
        }

        if (Send(new RateOrder(State.Run!.Id, State.Run.Turn, [.. order])))
        {
            return;
        }

        int[] grades = [.. order.Select(index => task.Answers[index].Grade)];
        int wrongPairs = (grades[0] < grades[1] ? 1 : 0) + (grades[1] < grades[2] ? 1 : 0) + (grades[0] < grades[2] ? 1 : 0);
        FinishTask(wrongPairs == 0 ? 2 : wrongPairs == 1 ? 1 : 0, 1);
    }

    /// <summary>
    /// SortAnswers, one answer after the other from best to worst, so that all players see the order. The last one rates the task.
    /// </summary>
    public void PlaceAnswer(int index)
    {
        if (GetWrittenTask(TaskType.SortAnswers) is not { } task || index < 0 || index >= task.Answers.Count || task.Order.Contains(index)
            || Send(new PlaceAnswer(State.Run!.Id, State.Run.Turn, index, task.Order.Count)))
        {
            return;
        }

        task.Order.Add(index);
        if (task.Order.Count == task.Answers.Count)
        {
            RateOrder(task.Order);
        }
    }

    /// <summary>SortAnswers: the answer that was placed last has no place again.</summary>
    public void TakeAnswerBack()
    {
        if (GetWrittenTask(TaskType.SortAnswers) is { Order.Count: > 0 } task
            && !Send(new TakeAnswerBack(State.Run!.Id, State.Run.Turn, task.Order.Count)))
        {
            task.Order.RemoveAt(task.Order.Count - 1);
        }
    }

    public void RateGoodOrBad(bool isGood)
    {
        if (GetWrittenTask(TaskType.GoodOrBad) is { } task)
        {
            if (Send(new RateGoodOrBad(State.Run!.Id, State.Run.Turn, isGood)))
            {
                return;
            }

            FinishTask(isGood == (task.Answers[0].Grade == 2) ? 2 : 0, QuickTaskWeight);
        }
    }

    public void RateMistake(int word)
    {
        if (GetWrittenTask(TaskType.FindMistake) is { } task)
        {
            if (Send(new RateMistake(State.Run!.Id, State.Run.Turn, word)))
            {
                return;
            }

            FinishTask(word == task.MistakeWord ? 2 : 0, 1);
        }
    }

    /// <summary>How close the running model is to its ceiling. The player only learns it from the tests.</summary>
    public double GetQuality(TrainingRun run)
    {
        // The three best skills count. A specialist needs those of its field.
        List<string> own = GetOwnFocuses(run.Kind, run.Parameters);
        IEnumerable<double> skills = own.Count > 0
            ? own.Select(focus => run.Skills.GetValueOrDefault(focus))
            : run.Skills.Values.OrderDescending().Concat([0, 0, 0]).Take(3);
        return (0.8 * run.General + 0.2 * skills.Average()) * GetMixQuality(run.Mix);
    }

    // ---------- tests ----------

    /// <summary>The names of the tests for a model: those of its field and the ones that suit its size, from easy to difficult.</summary>
    public List<string> ChooseTests(string kind, double parameters)
    {
        double size = GetSizeScore(parameters);
        List<string> own = GetOwnFocuses(kind, parameters);
        string[] special = [.. Balance.Kinds.SelectMany(other => other.Focuses)];
        List<AiTest> tests = [.. Balance.Tests.Where(test => own.Contains(test.Focus))];
        tests.AddRange(Balance.Tests.Except(tests)
            .OrderBy(test => Math.Abs(test.Difficulty - size) + (special.Contains(test.Focus) ? 0.05 : 0))
            .Take(TestsPerRun - tests.Count));
        return [.. tests.OrderBy(test => test.Difficulty).Select(test => test.Name)];
    }

    public double GetTestSeconds(TrainingRun run) =>
        Math.Clamp(TestLetters / Math.Max(1, GetTokensPerSecond(run.Parameters, TrainingPcs(run)) * run.LettersPerToken), 3, 45);

    public bool StartTest()
    {
        if (State.Run is not { IsTesting: false } run || GetTokensPerSecond(run.Parameters, TrainingPcs(run)) <= 0)
        {
            return false;
        }

        if (Send(new StartTest(run.Id)))
        {
            return true;
        }

        run.TestSecondsTotal = run.TestSecondsLeft = GetTestSeconds(run);
        return true;
    }

    public TestResult Measure(TrainingRun run) => Measure(run.Tests, run.Kind, run.Parameters, GetQuality(run), run.Skills, run.LettersPerToken);

    /// <summary>The same tests with a finished model, to compare.</summary>
    public TestResult Measure(IReadOnlyList<string> tests, AiModel model) =>
        Measure(tests, model.Kind, model.Parameters, model.Quality, model.Skills, model.LettersPerToken);

    /// <summary>One number for everything a model can do, on the same scale for all models.</summary>
    public double GetIndex(AiModel model) => Measure([], model).Index;

    /// <summary>The best finished model of the same kind, for comparing.</summary>
    public AiModel? GetRival(string kind) => State.Models.Where(model => model.Kind == kind).MaxBy(GetIndex) ?? State.Models.MaxBy(GetIndex);

    // ---------- finishing ----------

    /// <summary>Ends the training for good. The result waits until the player keeps it or throws it away.</summary>
    public bool FinishTraining()
    {
        if (State.Run is not { } run)
        {
            return false;
        }

        if (Send(new FinishTraining(run.Id)))
        {
            return true;
        }

        int number = State.ModelNumbers.GetValueOrDefault(run.Kind) + 1;
        State.FinishedModel = new AiModel
        {
            Id = NextId(),
            Name = $"{Data.GetModelKind(run.Kind).Name} {number}",
            Kind = run.Kind,
            Parameters = run.Parameters,
            Quality = GetQuality(run),
            Skills = run.Skills,
            Mix = run.Mix,
            TokenizerName = run.TokenizerName,
            Tokens = run.Tokens,
            LettersPerToken = run.LettersPerToken,
            LayerSensitivity = CreateLayerSensitivities(),
            LayerBits = [.. Enumerable.Repeat(16, LayerCount)],
        };
        State.Run = null;
        TidyJobs();
        Report(GameEventType.TrainingFinished, State.FinishedModel.Name);
        return true;
    }

    /// <returns>The model, null if there is none. Also null for a copy, there it comes with the next update.</returns>
    public AiModel? KeepModel()
    {
        if (State.FinishedModel is not { } model)
        {
            return null;
        }

        if (Send(new KeepModel(model.Id)))
        {
            return null;
        }

        State.FinishedModel = null;
        State.Models.Add(model);
        State.ModelNumbers[model.Kind] = State.ModelNumbers.GetValueOrDefault(model.Kind) + 1;
        if (model.Quality >= 0.5 && model.Parameters > State.BestParameters)
        {
            int oldStage = State.BestParameters <= 0 ? 0 : (int)Speech.GetStage(State.BestParameters);
            State.BestParameters = model.Parameters;
            int stage = (int)Speech.GetStage(model.Parameters);
            if (stage > oldStage)
            {
                Report(GameEventType.NewStage, Speech.Stages[stage - 1].Name, stage);
            }
        }

        return model;
    }

    public void DiscardFinishedModel()
    {
        if (State.FinishedModel is { } model && !Send(new DiscardModel(model.Id)))
        {
            State.FinishedModel = null;
        }
    }

    /// <summary>Frees its storage. What is on sale runs from this storage, so its release ends as well.</summary>
    public bool DeleteModel(AiModel model)
    {
        if (!State.Models.Contains(model))
        {
            return false;
        }

        if (Send(new DeleteModel(model.Id)))
        {
            return true;
        }

        State.Models.Remove(model);
        foreach (string kind in State.Releases.Where(release => release.Value.ModelId == model.Id).Select(release => release.Key).ToArray())
        {
            State.Releases.Remove(kind);
        }

        TidyJobs();
        return true;
    }

    // ---------- machines and chat ----------

    /// <summary>The one machine that works on the training. Empty while it is switched off or without a training.</summary>
    public IReadOnlyList<Pc> TrainingPcs(TrainingRun? run) =>
        run != null && run.PcIndex < State.Pcs.Count && IsRunning(State.Pcs[run.PcIndex]) ? [State.Pcs[run.PcIndex]] : [];

    /// <summary>Asks a finished model a random question.</summary>
    public (string Question, string Answer) Ask(AiModel model)
    {
        double stage = 1 + (Speech.GetStage(model.Parameters) - 1) * model.Quality;
        ModelKind kind = Data.GetModelKind(model.Kind);
        string[] topics = kind.Focuses.Count > 0 && _random.Next(3) > 0 ? [.. kind.Focuses] : ["smalltalk", "facts", "logic", "honesty"];
        List<RatingItem> items = [.. topics.SelectMany(topic => Data.RatingItems.GetValueOrDefault(topic, []))];
        if (items.Count == 0)
        {
            return ("Say something.", SayLong(stage, model.Tokens));
        }

        RatingItem item = items[_random.Next(items.Count)];
        if (stage < 4.3)
        {
            return (item.Prompt, SayLong(stage, model.Tokens));
        }

        double skill = Math.Clamp((stage - 3.6) / 3, 0.1, 0.97);
        double dice = _random.NextDouble();
        return (item.Prompt, dice < skill ? item.Good : dice < skill + (1 - skill) * 0.6 ? item.Medium : item.Bad);
    }

    /// <summary>Several sentences, because a real AI does not stop after one.</summary>
    private string SayLong(double stage, IReadOnlyList<string> tokens) =>
        stage < 4 ? Speech.Say(stage, 24 + _random.Next(9), _random, tokens) : string.Join(' ', Enumerable.Range(0, 4).Select(_ => Speech.Say(stage, 9, _random, tokens)));

    /// <summary>What the running model would say, for the small preview.</summary>
    public string SaySample(TrainingRun run) => Speech.Say(1 + (Math.Min(4.9, Speech.GetStage(run.Parameters)) - 1) * run.General, 8, _random, run.Tokens);

    private void StepTraining(double seconds)
    {
        if (State.Run is not { } run)
        {
            return;
        }

        IReadOnlyList<Pc> pcs = TrainingPcs(run);
        double tokensPerSecond = GetTokensPerSecond(run.Parameters, pcs);
        if (tokensPerSecond <= 0)
        {
            return;
        }

        run.Seconds += seconds;
        if (run.IsTesting)
        {
            run.TestSecondsLeft -= seconds;
            if (run.TestSecondsLeft <= 0)
            {
                run.TestSecondsLeft = 0;
                run.PreviousTest = run.LastTest;
                run.LastTest = Measure(run);
                run.TestHistory.Add(run.LastTest);
                Report(GameEventType.TestFinished, "Test finished", run.LastTest.Index);
                if (IsRsiGoalReached && RsiMachine is { } rsiPc && GetJobModel(rsiPc) is { } helper
                    && GetMachineProblem(rsiPc, helper.Parameters) == null)
                {
                    string text = FormattableString.Invariant($"{Texts.MachineTexts.GetRunName(this)} reached index {run.LastTest.Index:0.#}, RSI paused");
                    Report(GameEventType.RsiGoalReached, text, run.LastTest.Index);
                }
            }

            return;
        }

        // After loading there is a focus but no prompts.
        if (run is { FocusId: not null, Task: null, Suggestions.Count: 0 })
        {
            run.Turn++;
            run.Suggestions = _tasks.CreateSuggestions(run.FocusId, Speech.GetStage(run.Parameters), run.Mix, run.Tokens);
        }

        if (run.Task is { IsWritten: false } task)
        {
            task.WrittenTokens += tokensPerSecond * seconds;
        }

        StepRsi(run, seconds);
    }

    private RatingTask? GetWrittenTask(TaskType type) =>
        State.Run is { IsTesting: false, Task: { IsWritten: true } task } && task.Type == type ? task : null;

    /// <param name="grade">2 good, 1 medium, 0 bad</param>
    /// <param name="weight">Quick tasks count less.</param>
    private void FinishTask(int grade, double weight)
    {
        TrainingRun run = State.Run!;
        string focus = run.FocusId!;
        double skill = run.Skills.GetValueOrDefault(focus);
        if (grade > 0)
        {
            double share = weight * (grade == 2 ? 1 : MediumShare);
            // The same again and again helps less, so it pays to change the focus.
            run.General += (1 - run.General) * GeneralGain * share * (1 - 0.5 * skill);
            run.Skills[focus] = skill + (1 - skill) * SkillGain * share;
        }
        else
        {
            run.General *= 1 - 0.06 * weight;
            run.Skills[focus] = skill * (1 - 0.15 * weight);
        }

        // A medium rating neither continues nor ends the streak.
        run.Streak = grade == 2 ? run.Streak + 1 : grade == 1 ? run.Streak : 0;
        run.RatingCount++;
        run.Turn++;
        run.Task = null;
        run.HelperReading = 0;
        run.RatingsLeft--;
        if (run.RatingsLeft <= 0)
        {
            run.FocusId = null;
        }
        else
        {
            run.Suggestions = _tasks.CreateSuggestions(focus, Speech.GetStage(run.Parameters), run.Mix, run.Tokens);
        }

        Report(GameEventType.Rated, "Rated", run.Streak);
    }

    private double[] CreateLayerSensitivities()
    {
        double[] values = [.. Enumerable.Range(0, LayerCount).Select(index =>
        {
            double share = (index + _random.NextDouble()) / LayerCount;
            return 0.15 + 3.85 * Math.Pow(share, 2.4);
        })];
        _random.Shuffle(values);
        return values;
    }

    private static double GetSizeScore(double parameters) => Math.Max(0, Math.Log10(parameters) - 3) / 8.8;

    private TestResult Measure(
        IReadOnlyList<string> tests, string kind, double parameters, double quality, IReadOnlyDictionary<string, double> skills, double lettersPerToken)
    {
        double tokenQuality = Math.Min(1, (lettersPerToken - 1) / 1.2);
        double ability = GetSizeScore(parameters) * (0.35 + 0.65 * quality) * (0.95 + 0.05 * tokenQuality);
        return new TestResult
        {
            Index = 100 * (ability + (kind == GameData.GeneralKind ? 0 : 0.03 * quality)),
            RatingCount = State.Run?.RatingCount ?? 0,
            Scores = [.. tests.Select(name =>
            {
                AiTest test = Data.GetTest(name);
                double skill = 0.12 * skills.GetValueOrDefault(test.Focus);
                return 100 / (1 + Math.Exp(-15 * (ability + skill - test.Difficulty)));
            })],
        };
    }
}
