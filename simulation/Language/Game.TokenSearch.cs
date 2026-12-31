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

    /// <summary>Maximum tokens a single attempt can find at the current token limit.</summary>
    public int GetMaxTokensPerAttempt()
    {
        int step = Balance.Tokens.MultiTokenStep;
        return step > 0 ? 1 + TokenLimit / step : 1;
    }

    /// <summary>
    /// True if a search cannot find anything at the moment: the tokenizer has no room (even replacing useless tokens)
    /// for any useful candidate, or no new token would help.
    /// </summary>
    public bool IsTokenSearchPaused(Tokenizer tokenizer) => GetAnalysis(tokenizer) is { } analysis && !CanFindToken(tokenizer, analysis);

    /// <summary>True if no tokenizer can accept new or replacement tokens at the moment.</summary>
    public bool IsTokenSearchPaused() => FindSearchTokenizer() == null;

    /// <summary>The tokenizer this machine currently searches for, or null if all tokenizers are paused.</summary>
    public Tokenizer? GetSearchTokenizer(Pc pc) =>
        pc.Job.Type == MachineJobType.TokenSearch ? FindSearchTokenizer(pc.Job.TokenizerId) : null;

    /// <summary>
    /// Picks a tokenizer that still has room to grow. Prefers tokenizers with free slots before those that only replace unused tokens,
    /// and sticks to the preferred tokenizer while it still qualifies.
    /// </summary>
    internal Tokenizer? FindSearchTokenizer(int? preferredId = null)
    {
        Tokenizer? preferred = preferredId is { } id ? State.Tokenizers.Find(tokenizer => tokenizer.Id == id) : null;
        if (preferred != null && GetTokenRoom(preferred) > 0 && !IsTokenSearchPaused(preferred))
        {
            return preferred;
        }

        if (State.Tokenizers.Find(tokenizer => GetTokenRoom(tokenizer) > 0 && !IsTokenSearchPaused(tokenizer)) is { } withRoom)
        {
            return withRoom;
        }

        if (preferred != null && !IsTokenSearchPaused(preferred))
        {
            return preferred;
        }

        return State.Tokenizers.Find(tokenizer => !IsTokenSearchPaused(tokenizer));
    }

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
        int maxTokens = GetMaxTokensPerAttempt();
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
            for (int roll = 0; roll < maxTokens && CanFindToken(tokenizer, analysis); roll++)
            {
                if (_random.NextDouble() < chance)
                {
                    analysis = AddFoundToken(job, model, tokenizer, analysis);
                }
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
        TokenCandidate[] choices = [.. GetFittingCandidates(tokenizer, analysis).Take(GetTokenChoices(model))];
        TokenCandidate picked = choices[_random.Next(choices.Length)];
        string token = picked.Token;

        int room = GetTokenRoom(tokenizer);
        var removed = new List<string>();
        if (room < picked.Cost)
        {
            foreach (string useless in analysis.Useless.OrderByDescending(item => GetTokenCost(tokenizer, item)))
            {
                if (room >= picked.Cost)
                {
                    break;
                }

                if (tokenizer.Tokens.Remove(useless))
                {
                    removed.Add(useless);
                    room += GetTokenCost(tokenizer, useless);
                }
            }
        }

        tokenizer.Tokens.Add(token);
        job.Found++;
        job.LastToken = token;
        Report(GameEventType.TokenFound, token);
        return analysis with
        {
            Candidates = [.. analysis.Candidates.Where(candidate => candidate.Token != token)],
            Useless = [.. analysis.Useless.Where(item => !removed.Contains(item))],
        };
    }

    private bool CanFindToken(Tokenizer tokenizer, TokenAnalysis analysis) =>
        GetFittingCandidates(tokenizer, analysis).Any();

    private IEnumerable<TokenCandidate> GetFittingCandidates(Tokenizer tokenizer, TokenAnalysis analysis)
    {
        int available = GetTokenRoom(tokenizer) + analysis.Useless.Sum(token => GetTokenCost(tokenizer, token));
        if (available <= 0)
        {
            return [];
        }

        return GetFreeCandidates(tokenizer, analysis).Where(candidate => candidate.Cost <= available);
    }

    /// <summary>Free slots, negative if over limit. What the player is searching for keeps its required slots.</summary>
    private int GetTokenRoom(Tokenizer tokenizer)
    {
        string? target = GetPlayerTarget(tokenizer);
        int reserved = target == null ? 0 : GetTokenCost(tokenizer, target);
        return GetFreeSlots(tokenizer) - reserved;
    }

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

    /// <summary>Starts a new analysis if tokens, texts, or unlocked tokenizer generation have changed since the last one.</summary>
    private TokenKnowledge UpdateKnowledge(Tokenizer tokenizer)
    {
        TokenIndex index = TokenIndex.Get(tokenizer.Tokens);
        TokenizerGen gen = TokenizerGen;
        if (_knowledge.TryGetValue(tokenizer, out TokenKnowledge? known)
            && known.Index == index
            && known.Gen == gen
            && known.DatasetIds.SequenceEqual(tokenizer.DatasetIds))
        {
            return known;
        }

        string[] datasetIds = [.. tokenizer.DatasetIds];
        int count = Math.Max(220, Balance.Tokens.WorstChoices + GetMaxTokensPerAttempt());
        TokenAnalysis? previous = known?.Analysis.IsCompletedSuccessfully == true ? known.Analysis.Result : known?.Previous;
        var knowledge = new TokenKnowledge(index, datasetIds, gen, Task.Run(() => TokenizerRules.Analyze(index, datasetIds, count, gen)), previous);
        _knowledge.AddOrUpdate(tokenizer, knowledge);
        return knowledge;
    }

    /// <summary>What is known about a tokenizer. Not saved, it is simply measured again.</summary>
    private sealed record TokenKnowledge(
        TokenIndex Index, string[] DatasetIds, TokenizerGen Gen, Task<TokenAnalysis> Analysis, TokenAnalysis? Previous)
    {
        /// <summary>Seconds of searching since the last change.</summary>
        public double Age { get; set; }

        public bool IsReady => Age >= AnalysisSeconds;

        /// <summary>Cached result of testing whether swapping weak token(s) improves tokenizer speed.</summary>
        public (string RemovedKey, string Added)? SwapCheckKey { get; set; }

        public bool SwapImproves { get; set; }

        /// <summary>The last answer to whether the CPU optimizer can improve this tokenizer.</summary>
        public OptimizeCheck? OptimizeCheck { get; set; }
    }
}
