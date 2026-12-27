using TrainYourAI.Simulation.Data;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Language;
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
    private const double GeneralShareNeeded = 0.2;
    private const double TestLetters = 1100;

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
    public double GetBestDataLimit() => State.DatasetIds.Select(Data.GetDataset).Where(dataset => dataset.Kind == "general").Max(dataset => dataset.Supports);

    public double GetMemoryLimit() => GetVram(TrainingPcs(State.Run)) + GetRam(TrainingPcs(State.Run));

    /// <summary>What a mix of datasets makes out of a model.</summary>
    public string GetKindOfMix(IReadOnlyDictionary<string, double> mix)
    {
        double total = mix.Values.Sum();
        var best = mix.GroupBy(entry => Data.GetDataset(entry.Key).Kind)
            .Where(group => group.Key != "general")
            .Select(group => (Kind: group.Key, Share: group.Sum(entry => entry.Value) / Math.Max(total, 1e-9)))
            .OrderByDescending(group => group.Share)
            .FirstOrDefault();
        return best.Share >= KindShare - 1e-9 ? best.Kind : "general";
    }

    /// <summary>Without some general texts a model never learns to speak properly.</summary>
    public double GetMixQuality(IReadOnlyDictionary<string, double> mix)
    {
        double total = mix.Values.Sum();
        double general = mix.Where(entry => Data.GetDataset(entry.Key).Kind == "general").Sum(entry => entry.Value) / Math.Max(total, 1e-9);
        return 1 - 0.3 * Math.Max(0, GeneralShareNeeded - general) / GeneralShareNeeded;
    }

    /// <summary>The value factor of the kind. A specialist with more texts of its field is worth more.</summary>
    public double GetKindValue(string kind, IReadOnlyDictionary<string, double> mix)
    {
        double share = mix.Where(entry => Data.GetDataset(entry.Key).Kind == kind).Sum(entry => entry.Value) / Math.Max(mix.Values.Sum(), 1e-9);
        return kind == "general" ? 1 : 1 + (Data.GetModelKind(kind).Value - 1) * Math.Min(1, share / 0.6);
    }

    /// <summary>1 if a model fits into the VRAM, up to 5 if all of it is in the RAM.</summary>
    public double GetSlowness(double parameters, IReadOnlyList<Pc> pcs) =>
        1 + (Balance.RamSlower - 1) * Math.Max(0, 1 - GetVram(pcs) / parameters);

    public double GetTokensPerSecond(double parameters, IReadOnlyList<Pc> pcs)
    {
        double vram = GetVram(pcs);
        if (vram <= 0 || parameters > vram + GetRam(pcs))
        {
            return 0;
        }

        double cardSpeed = pcs.SelectMany(pc => pc.Gpus).OfType<PartId>().Select(Parts.Get).Sum(gpu => gpu.Memory * gpu.Speed) / vram;
        double cpu = 1 + pcs.Max(pc => Parts.Get(pc.Parts[PartKinds.Cpu]).Answers) / 100;
        return Math.Min(999, TokensPerSecondInVram * vram / (parameters * GetSlowness(parameters, pcs)) * cardSpeed * cpu * HeatFactor);
    }

    /// <summary>Why a training cannot start, null if it can.</summary>
    public string? GetStartProblem(double parameters, IReadOnlyDictionary<string, double> mix)
    {
        if (State.Run != null || State.FinishedModel != null)
        {
            return "Another training is not finished yet";
        }

        if (RunningPcs.Count == 0)
        {
            return "No PC is running";
        }

        if (mix.Values.Sum() <= 0)
        {
            return "Choose at least one dataset";
        }

        if (parameters > GetMemoryLimit() * 1.0001)
        {
            return "Not enough memory";
        }

        if (parameters > GetDataLimit(mix) * 1.0001)
        {
            return "Not enough data for this size";
        }

        return parameters > StorageFree * 1.0001 ? "Not enough storage. Delete a model or get a bigger SSD" : null;
    }

    public bool StartTraining(double parameters, IReadOnlyDictionary<string, double> mix, Tokenizer tokenizer)
    {
        if (parameters < SmallestModel || GetStartProblem(parameters, mix) != null)
        {
            return false;
        }

        double total = mix.Values.Sum();
        var shares = mix.Where(entry => entry.Value > 0).ToDictionary(entry => entry.Key, entry => entry.Value / total);
        string kind = GetKindOfMix(shares);
        State.Run = new TrainingRun
        {
            Kind = kind,
            Parameters = parameters,
            Mix = shares,
            TokenizerName = tokenizer.Name,
            Tokens = [.. tokenizer.Tokens],
            LettersPerToken = TokenizerRules.MeasureMix(tokenizer.Tokens, shares),
            Tests = ChooseTests(kind, parameters),
        };
        return true;
    }

    // ---------- rating ----------

    /// <summary>What can be practised with the current model.</summary>
    public IReadOnlyList<Focus> GetFocuses(TrainingRun run)
    {
        int stage = (int)Speech.GetStage(run.Parameters);
        string[] special = [.. Data.Balance.Kinds.SelectMany(kind => kind.Focuses)];
        ModelKind own = Data.GetModelKind(run.Kind);
        return [.. Balance.Focuses.Where(focus => special.Contains(focus.Id)
            ? own.Focuses.Contains(focus.Id)
            : stage >= focus.FromStage && stage <= focus.ToStage)];
    }

    public void ChooseFocus(string focusId)
    {
        if (State.Run is not { Task: null } run || GetFocuses(run).All(focus => focus.Id != focusId))
        {
            return;
        }

        run.FocusId = focusId;
        run.RatingsLeft = RatingsPerFocus;
        run.Suggestions = _tasks.CreateSuggestions(focusId, Speech.GetStage(run.Parameters), run.Mix, run.Tokens);
    }

    public void SendPrompt(int index)
    {
        if (State.Run is { Task: null, IsTesting: false } run && index >= 0 && index < run.Suggestions.Count)
        {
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

        int[] grades = [.. order.Select(index => task.Answers[index].Grade)];
        int wrongPairs = (grades[0] < grades[1] ? 1 : 0) + (grades[1] < grades[2] ? 1 : 0) + (grades[0] < grades[2] ? 1 : 0);
        FinishTask(wrongPairs == 0 ? 2 : wrongPairs == 1 ? 1 : 0, 1);
    }

    public void RateGoodOrBad(bool isGood)
    {
        if (GetWrittenTask(TaskType.GoodOrBad) is { } task)
        {
            FinishTask(isGood == (task.Answers[0].Grade == 2) ? 2 : 0, QuickTaskWeight);
        }
    }

    public void RateMistake(int word)
    {
        if (GetWrittenTask(TaskType.FindMistake) is { } task)
        {
            FinishTask(word == task.MistakeWord ? 2 : 0, 1);
        }
    }

    /// <summary>How close the running model is to its ceiling. The player only learns it from the tests.</summary>
    public double GetQuality(TrainingRun run)
    {
        // The three best skills count. A specialist needs those of its field.
        ModelKind kind = Data.GetModelKind(run.Kind);
        IEnumerable<double> skills = kind.Focuses.Count > 0
            ? kind.Focuses.Select(focus => run.Skills.GetValueOrDefault(focus))
            : run.Skills.Values.OrderDescending().Concat([0, 0, 0]).Take(3);
        return (0.8 * run.General + 0.2 * skills.Average()) * GetMixQuality(run.Mix);
    }

    // ---------- tests ----------

    public double GetTestSeconds(TrainingRun run) =>
        Math.Clamp(TestLetters / Math.Max(1, GetTokensPerSecond(run.Parameters, TrainingPcs(run)) * run.LettersPerToken), 3, 45);

    public bool StartTest()
    {
        if (State.Run is not { IsTesting: false } run || TrainingPcs(run).Count == 0)
        {
            return false;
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
            LayerSensitivity = [.. Enumerable.Range(0, LayerCount).Select(_ => 0.25 + 2.6 * Math.Pow(_random.NextDouble(), 1.7))],
            LayerBits = [.. Enumerable.Repeat(16, LayerCount)],
        };
        State.Run = null;
        Report(GameEventType.TrainingFinished, State.FinishedModel.Name);
        return true;
    }

    public AiModel? KeepModel()
    {
        if (State.FinishedModel is not { } model)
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

    public void DiscardFinishedModel() => State.FinishedModel = null;

    /// <summary>Frees its storage. What is on sale runs from this storage, so its release ends as well.</summary>
    public bool DeleteModel(AiModel model)
    {
        if (!State.Models.Remove(model))
        {
            return false;
        }

        foreach (string kind in State.Releases.Where(release => release.Value.ModelId == model.Id).Select(release => release.Key).ToArray())
        {
            State.Releases.Remove(kind);
        }

        if (State.Run?.HelperModelId == model.Id)
        {
            StopHelper();
        }

        return true;
    }

    // ---------- RSI ----------

    /// <summary>Why a finished model cannot rate for the player, null if it can.</summary>
    public string? GetHelperProblem(AiModel model, int pcIndex)
    {
        if (State.Run is not { } run)
        {
            return "Needs a running training";
        }

        if (RunningPcs.Count < 2)
        {
            return "Needs a second PC";
        }

        Pc pc = State.Pcs[pcIndex];
        if (!RunningPcs.Contains(pc))
        {
            return "This PC is not running";
        }

        if (model.Parameters > GetVram([pc]) + GetRam([pc]))
        {
            return "The model does not fit into this PC";
        }

        Pc[] others = [.. RunningPcs.Where(other => other != pc)];
        return run.Parameters > GetVram(others) + GetRam(others) ? "The training needs this PC" : null;
    }

    public bool StartHelper(AiModel model, int pcIndex)
    {
        if (GetHelperProblem(model, pcIndex) != null)
        {
            return false;
        }

        State.Run!.HelperModelId = model.Id;
        State.Run.HelperPc = pcIndex;
        return true;
    }

    public void StopHelper()
    {
        if (State.Run is { } run)
        {
            run.HelperModelId = null;
            run.HelperPc = null;
        }
    }

    /// <summary>How often a helper finds the best answer.</summary>
    public double GetHelperAccuracy(AiModel model)
    {
        double size = State.Run == null ? 1 : Math.Clamp(1 + 0.15 * Math.Log10(model.Parameters / State.Run.Parameters), 0.6, 1.1);
        return Math.Clamp((0.3 + 0.6 * model.Quality) * size, 0.2, 0.95);
    }

    /// <summary>The PCs that work on the training: all that run, except the one of the helper.</summary>
    public IReadOnlyList<Pc> TrainingPcs(TrainingRun? run) =>
        run?.HelperPc is { } index && index < State.Pcs.Count ? [.. RunningPcs.Where(pc => pc != State.Pcs[index])] : RunningPcs;

    /// <summary>Asks a finished model a random question.</summary>
    public (string Question, string Answer) Ask(AiModel model)
    {
        double stage = 1 + (Speech.GetStage(model.Parameters) - 1) * model.Quality;
        ModelKind kind = Data.GetModelKind(model.Kind);
        string[] topics = kind.Focuses.Count > 0 && _random.Next(3) > 0 ? [.. kind.Focuses] : ["smalltalk", "facts", "logic", "honesty"];
        List<RatingItem> items = [.. topics.SelectMany(topic => Data.RatingItems.GetValueOrDefault(topic, []))];
        if (items.Count == 0)
        {
            return ("Say something.", SayLong(stage));
        }

        RatingItem item = items[_random.Next(items.Count)];
        if (stage < 4.3)
        {
            return (item.Prompt, SayLong(stage));
        }

        double skill = Math.Clamp((stage - 3.6) / 3, 0.1, 0.97);
        double dice = _random.NextDouble();
        return (item.Prompt, dice < skill ? item.Good : dice < skill + (1 - skill) * 0.6 ? item.Medium : item.Bad);
    }

    /// <summary>Several sentences, because a real AI does not stop after one.</summary>
    private string SayLong(double stage) =>
        stage < 4 ? Speech.Say(stage, 24 + _random.Next(9), _random) : string.Join(' ', Enumerable.Range(0, 4).Select(_ => Speech.Say(stage, 9, _random)));

    /// <summary>What the running model would say, for the small preview.</summary>
    public string SaySample(TrainingRun run) => Speech.Say(1 + (Math.Min(4.9, Speech.GetStage(run.Parameters)) - 1) * run.General, 8, _random);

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
            }

            return;
        }

        // After loading there is a focus but no prompts.
        if (run is { FocusId: not null, Task: null, Suggestions.Count: 0 })
        {
            run.Suggestions = _tasks.CreateSuggestions(run.FocusId, Speech.GetStage(run.Parameters), run.Mix, run.Tokens);
        }

        if (run.Task is { IsWritten: false } task)
        {
            task.WrittenTokens += tokensPerSecond * seconds;
        }

        StepHelper(run, seconds);
    }

    private void StepHelper(TrainingRun run, double seconds)
    {
        const double readingSeconds = 2.5;
        if (run.HelperModelId is not { } id || State.Models.Find(model => model.Id == id) is not { } helper)
        {
            return;
        }

        if (GetHelperProblem(helper, run.HelperPc!.Value) != null)
        {
            StopHelper();
            return;
        }

        if (run.FocusId == null)
        {
            ChooseFocus(GetFocuses(run).MinBy(focus => run.Skills.GetValueOrDefault(focus.Id))!.Id);
        }
        else if (run.Task == null)
        {
            SendPrompt(0);
        }
        else if (run.Task.IsWritten && (run.HelperReading += seconds) >= readingSeconds)
        {
            run.HelperReading = 0;
            double accuracy = GetHelperAccuracy(helper);
            double dice = _random.NextDouble();
            FinishTask(dice < accuracy ? 2 : dice < accuracy + (1 - accuracy) * 0.6 ? 1 : 0, run.Task.Type == TaskType.GoodOrBad ? QuickTaskWeight : 1);
        }
    }

    private RatingTask? GetWrittenTask(TaskType type) =>
        State.Run is { IsTesting: false, HelperModelId: null, Task: { IsWritten: true } task } && task.Type == type ? task : null;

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
        run.Task = null;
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

    private static double GetSizeScore(double parameters) => Math.Max(0, Math.Log10(parameters) - 3) / 8.8;

    private List<string> ChooseTests(string kind, double parameters)
    {
        double size = GetSizeScore(parameters);
        List<string> own = Data.GetModelKind(kind).Focuses;
        string[] special = [.. Balance.Kinds.SelectMany(other => other.Focuses)];
        List<AiTest> tests = [.. Balance.Tests.Where(test => own.Contains(test.Focus))];
        tests.AddRange(Balance.Tests.Except(tests)
            .OrderBy(test => Math.Abs(test.Difficulty - size) + (special.Contains(test.Focus) ? 0.05 : 0))
            .Take(TestsPerRun - tests.Count));
        return [.. tests.OrderBy(test => test.Difficulty).Select(test => test.Name)];
    }

    private TestResult Measure(
        IReadOnlyList<string> tests, string kind, double parameters, double quality, IReadOnlyDictionary<string, double> skills, double lettersPerToken)
    {
        double tokenQuality = Math.Min(1, (lettersPerToken - 1) / 1.2);
        double ability = GetSizeScore(parameters) * (0.35 + 0.65 * quality) * (0.95 + 0.05 * tokenQuality);
        return new TestResult
        {
            Index = 100 * (ability + (kind == "general" ? 0 : 0.03 * quality)),
            RatingCount = State.Run?.RatingCount ?? 0,
            Scores = [.. tests.Select(name =>
            {
                AiTest test = Balance.Tests.First(other => other.Name == name);
                double skill = 0.12 * skills.GetValueOrDefault(test.Focus);
                return 100 / (1 + Math.Exp(-15 * (ability + skill - test.Difficulty)));
            })],
        };
    }
}
