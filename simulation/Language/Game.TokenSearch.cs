using System.Runtime.CompilerServices;
using TrainYourAI.Simulation.Data;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Language;
using TrainYourAI.Simulation.Training;

[assembly: InternalsVisibleTo("TrainYourAI.Simulation.Tests")]

namespace TrainYourAI.Simulation;

/// <summary>Finished models that search for tokens.</summary>
public sealed partial class Game
{
    /// <summary>
    /// After a change of the tokens the next attempt ends this much later at the earliest. The texts are analysed on another
    /// thread, which takes a few milliseconds. So the game never waits for it, and a test gets the same result every time.
    /// Fast models lose nothing: their attempts of this time are made up for together with the same analysis.
    /// </summary>
    private const double AnalysisSeconds = 0.5;

    private readonly ConditionalWeakTable<Tokenizer, TokenKnowledge> _knowledge = [];

    /// <summary>Seconds a model needs for one attempt on this machine.</summary>
    public double GetTokenSearchSeconds(AiModel model, Pc pc) => GetTokenSearchSeconds(GetTokensPerSecond(model.Parameters, pc));

    /// <summary>
    /// Seconds for one attempt with so many tokens per second. The points of the curve are in the data, sorted from fast to slow,
    /// the values between them lie on a straight line in a logarithmic scale. Faster models have no limit: twice the speed is half
    /// the time. Slower ones than the last point need no longer than that.
    /// </summary>
    public double GetTokenSearchSeconds(double tokensPerSecond)
    {
        List<SearchTime> times = Balance.Tokens.SearchTimes;
        int next = times.FindIndex(time => time.Speed <= tokensPerSecond);
        if (next <= 0)
        {
            return next == 0 ? times[0].Seconds * times[0].Speed / tokensPerSecond : times[^1].Seconds;
        }

        (SearchTime fast, SearchTime slow) = (times[next - 1], times[next]);
        double share = Math.Log(fast.Speed / tokensPerSecond) / Math.Log(fast.Speed / slow.Speed);
        return fast.Seconds * Math.Pow(slow.Seconds / fast.Seconds, share);
    }

    /// <summary>Chance of an attempt, 0 to 1, compared with the biggest finished model.</summary>
    public double GetTokenSearchChance(AiModel model)
    {
        double biggest = State.Models.Select(other => other.Parameters).Append(model.Parameters).Max();
        double chance = Balance.Tokens.BestChance - Balance.Tokens.ChancePerTenfold * Math.Log10(biggest / model.Parameters);
        return Math.Max(chance, Balance.Tokens.WorstChance);
    }

    /// <summary>
    /// True if a search cannot find anything at the moment: the tokenizer is full and has no useless tokens that could be replaced,
    /// or no new token would help. Right after a change it can take some milliseconds until the answer is up to date.
    /// </summary>
    public bool IsTokenSearchPaused(Tokenizer tokenizer) => GetAnalysis(tokenizer) is { } analysis && !CanFindToken(tokenizer, analysis);

    /// <summary>
    /// For every token the share of all letters in the texts of the tokenizer it is used for, 0 to 1. Tokens with 0 are useless.
    /// Can be asked all the time. A token that is missing here is so new that it is still being measured.
    /// </summary>
    public IReadOnlyDictionary<string, double> GetTokenShares(Tokenizer tokenizer) =>
        GetAnalysis(tokenizer)?.Shares ?? new Dictionary<string, double>();

    /// <summary>One step of a machine that searches. Only called while the machine runs and model and tokenizer exist.</summary>
    internal void StepTokenSearch(Pc pc, MachineJob job, AiModel model, Tokenizer tokenizer, double seconds)
    {
        if (GetTokensPerSecond(model.Parameters, [pc]) <= 0)
        {
            return;
        }

        TokenKnowledge knowledge = UpdateKnowledge(tokenizer);
        knowledge.Age += seconds;
        if (knowledge.IsReady && !CanFindToken(tokenizer, knowledge.Analysis.Result))
        {
            return;
        }

        double needed = GetTokenSearchSeconds(model, pc);
        job.Seconds += seconds;
        if (job.Seconds < needed || !knowledge.IsReady)
        {
            return;
        }

        double chance = GetTokenSearchChance(model);
        int foundBefore = job.Found;
        TokenAnalysis analysis = knowledge.Analysis.Result;
        while (job.Seconds >= needed)
        {
            if (!CanFindToken(tokenizer, analysis))
            {
                // Everything from this analysis is used up. The time is not saved up for later.
                job.Seconds = needed;
                break;
            }

            job.Seconds -= needed;
            job.Attempts++;
            if (_random.NextDouble() < chance)
            {
                analysis = AddFoundToken(job, model, tokenizer, analysis);
            }
        }

        if (job.Found > foundBefore)
        {
            UpdateKnowledge(tokenizer);
            if (TokenPage?.Tokenizer == tokenizer)
            {
                TokenPage.ShowFoundToken();
            }
        }
    }

    /// <summary>The biggest model chooses among the few best candidates, a weak one among many.</summary>
    private int GetTokenChoices(AiModel model)
    {
        double range = Balance.Tokens.BestChance - Balance.Tokens.WorstChance;
        double skill = range <= 0 ? 1 : (GetTokenSearchChance(model) - Balance.Tokens.WorstChance) / range;
        return (int)Math.Round(Balance.Tokens.WorstChoices * Math.Pow((double)Balance.Tokens.BestChoices / Balance.Tokens.WorstChoices, skill));
    }

    /// <summary>Returns what is left of the analysis for the next attempts.</summary>
    private TokenAnalysis AddFoundToken(MachineJob job, AiModel model, Tokenizer tokenizer, TokenAnalysis analysis)
    {
        TokenCandidate[] choices = [.. GetFreeCandidates(tokenizer, analysis).Take(GetTokenChoices(model))];
        string token = choices[_random.Next(choices.Length)].Token;
        string[] replaced = [.. analysis.Useless.Take(1 - GetTokenRoom(tokenizer))];
        foreach (string useless in replaced)
        {
            tokenizer.Tokens.Remove(useless);
        }

        tokenizer.Tokens.Add(token);
        job.Found++;
        job.LastToken = token;
        Report(GameEventType.TokenFound, token);
        return analysis with
        {
            Candidates = [.. analysis.Candidates.Where(candidate => candidate.Token != token)],
            Useless = [.. analysis.Useless.Skip(replaced.Length)],
        };
    }

    private bool CanFindToken(Tokenizer tokenizer, TokenAnalysis analysis) =>
        GetTokenRoom(tokenizer) + analysis.Useless.Count > 0 && GetFreeCandidates(tokenizer, analysis).Any();

    /// <summary>Free places, negative if the limit has become smaller. What the player is searching for keeps its place.</summary>
    private int GetTokenRoom(Tokenizer tokenizer) => TokenLimit - tokenizer.Tokens.Count - (GetPlayerTarget(tokenizer) == null ? 0 : 1);

    /// <summary>A model never takes away what the player is just searching for.</summary>
    private IEnumerable<TokenCandidate> GetFreeCandidates(Tokenizer tokenizer, TokenAnalysis analysis)
    {
        string? target = GetPlayerTarget(tokenizer);
        return analysis.Candidates.Where(candidate => !candidate.Token.Equals(target, StringComparison.OrdinalIgnoreCase));
    }

    private string? GetPlayerTarget(Tokenizer tokenizer) => TokenPage?.Tokenizer == tokenizer ? TokenPage.Target : null;

    /// <summary>The newest finished analysis, null if there is none yet.</summary>
    private TokenAnalysis? GetAnalysis(Tokenizer tokenizer)
    {
        TokenKnowledge knowledge = UpdateKnowledge(tokenizer);
        return knowledge.Analysis.IsCompletedSuccessfully ? knowledge.Analysis.Result : knowledge.Previous;
    }

    /// <summary>Starts a new analysis if tokens or texts have changed since the last one.</summary>
    private TokenKnowledge UpdateKnowledge(Tokenizer tokenizer)
    {
        TokenIndex index = TokenIndex.Get(tokenizer.Tokens);
        if (_knowledge.TryGetValue(tokenizer, out TokenKnowledge? known) && known.Index == index && known.DatasetIds.SequenceEqual(tokenizer.DatasetIds))
        {
            return known;
        }

        string[] datasetIds = [.. tokenizer.DatasetIds];
        int count = Balance.Tokens.WorstChoices + 1;
        TokenAnalysis? previous = known?.Analysis.IsCompletedSuccessfully == true ? known.Analysis.Result : known?.Previous;
        var knowledge = new TokenKnowledge(index, datasetIds, Task.Run(() => TokenizerRules.Analyze(index, datasetIds, count)), previous);
        _knowledge.AddOrUpdate(tokenizer, knowledge);
        return knowledge;
    }

    /// <summary>What is known about a tokenizer. Not saved, it is simply measured again.</summary>
    private sealed record TokenKnowledge(TokenIndex Index, string[] DatasetIds, Task<TokenAnalysis> Analysis, TokenAnalysis? Previous)
    {
        /// <summary>Seconds of searching since the last change.</summary>
        public double Age { get; set; }

        public bool IsReady => Age >= AnalysisSeconds;
    }
}
