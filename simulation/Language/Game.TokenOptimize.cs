using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Language;

namespace TrainYourAI.Simulation;

/// <summary>
/// Passive CPU-based tokenizer optimization. Needs no finished model and no VRAM, runs slowly across all tokenizers,
/// removes unused or rare low-impact tokens and replaces them with more efficient ones, and skips or pauses when
/// no tokenizer can be improved further.
/// </summary>
public sealed partial class Game
{
    private const double BaseOptimizeSeconds = 240;
    private const double MinOptimizeSeconds = 35;
    private const double MaxOptimizeSeconds = 240;
    private const double RareTokenShareThreshold = 0.0005;
    private const int MaxRecentSwaps = 6;
    private const double MinOptimizeSpeedGain = 0.0005;

    /// <summary>Relative CPU optimization speed factor for this machine (>= 1).</summary>
    public double GetCpuOptimizeFactor(Pc pc)
    {
        if (!pc.IsComplete)
        {
            return 1;
        }

        if (!pc.IsServer && pc.Parts.TryGetValue(PartKinds.Cpu, out PartId? cpu))
        {
            PartInfo info = Parts.Get(cpu);
            return Math.Max(1, info.Search * (1 + info.Answers / 100));
        }

        double serverBonus = pc.GetParts(PartKinds.Cpu).Sum(part => 1.5 + Parts.Get(part).Answers / 50);
        return Math.Max(1, 1 + serverBonus);
    }

    /// <summary>Seconds one passive CPU optimization pass takes on this machine.</summary>
    public double GetTokenOptimizeSeconds(Pc pc) =>
        Math.Clamp(BaseOptimizeSeconds / GetCpuOptimizeFactor(pc), MinOptimizeSeconds, MaxOptimizeSeconds);

    /// <summary>Display name of the CPU powering optimization on this machine.</summary>
    public string GetCpuName(Pc pc)
    {
        if (!pc.IsServer && pc.Parts.TryGetValue(PartKinds.Cpu, out PartId? cpu))
        {
            return Parts.Get(cpu).Name;
        }

        PartId? module = pc.GetParts(PartKinds.Cpu).OrderByDescending(part => part.Tier).FirstOrDefault();
        return module != null ? Parts.Get(module).Name : "Rack controller";
    }

    /// <summary>Number of unused or very rare tokens in this tokenizer.</summary>
    public int CountRareTokens(Tokenizer tokenizer)
    {
        IReadOnlyDictionary<string, double> shares = GetTokenShares(tokenizer);
        return tokenizer.Tokens.Count(token => shares.TryGetValue(token, out double share) && share <= RareTokenShareThreshold);
    }

    /// <summary>True if the CPU optimizer cannot improve this tokenizer any further right now.</summary>
    public bool IsTokenOptimizePaused(Tokenizer tokenizer) =>
        GetAnalysis(tokenizer) is { } analysis && !CanOptimizeTokenizer(tokenizer, analysis);

    /// <summary>True if no tokenizer can be improved by the CPU optimizer right now.</summary>
    public bool IsTokenOptimizePaused() => FindOptimizeTokenizer() == null;

    /// <summary>The tokenizer this machine is currently optimizing, or null if all tokenizers are already optimized.</summary>
    public Tokenizer? GetOptimizeTokenizer(Pc pc) =>
        pc.Job.Type == MachineJobType.TokenOptimize ? FindOptimizeTokenizer(pc.Job.TokenizerId) : null;

    /// <summary>Picks a tokenizer that can still be improved, keeping the preferred one while it qualifies.</summary>
    internal Tokenizer? FindOptimizeTokenizer(int? preferredId = null)
    {
        if (State.Tokenizers.Count == 0)
        {
            return null;
        }

        int start = preferredId is { } id ? State.Tokenizers.FindIndex(tokenizer => tokenizer.Id == id) : 0;
        if (start < 0)
        {
            start = 0;
        }

        for (int offset = 0; offset < State.Tokenizers.Count; offset++)
        {
            Tokenizer candidate = State.Tokenizers[(start + offset) % State.Tokenizers.Count];
            if (!IsTokenOptimizePaused(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary>Why this machine cannot run the CPU tokenizer optimizer, null if it can.</summary>
    public string? GetTokenOptimizeProblem(Pc pc)
    {
        if (!IsRunning(pc))
        {
            return GetPowerProblem(pc) ?? $"{GetMachineName(pc)} is switched off";
        }

        if (State.Tokenizers.Count == 0)
        {
            return "No tokenizer exists";
        }

        if (IsTokenOptimizePaused())
        {
            return State.Tokenizers.Count == 1 ? "The tokenizer is already optimized" : "All tokenizers are already optimized";
        }

        return pc.Job.Type != MachineJobType.Free && pc.Job.Type != MachineJobType.TokenOptimize ? GetBusyText(pc) : null;
    }

    public bool StartTokenOptimize(Pc pc)
    {
        if (GetTokenOptimizeProblem(pc) != null)
        {
            return false;
        }

        pc.Job = new MachineJob
        {
            Type = MachineJobType.TokenOptimize,
            TokenizerId = FindOptimizeTokenizer()?.Id ?? State.Tokenizers[0].Id,
        };
        return true;
    }

    private void StepTokenOptimizers(double seconds)
    {
        if (State.Tokenizers.Count == 0)
        {
            return;
        }

        foreach (Pc pc in State.Pcs)
        {
            if (pc.Job.Type != MachineJobType.TokenOptimize || !IsRunning(pc))
            {
                continue;
            }

            Tokenizer? tokenizer = FindOptimizeTokenizer(pc.Job.TokenizerId);
            if (tokenizer == null)
            {
                continue;
            }

            pc.Job.TokenizerId = tokenizer.Id;
            StepTokenOptimize(pc, pc.Job, tokenizer, seconds);
        }
    }

    private void StepTokenOptimize(Pc pc, MachineJob job, Tokenizer tokenizer, double seconds)
    {
        TokenKnowledge knowledge = UpdateKnowledge(tokenizer);
        knowledge.Age += seconds;
        if (knowledge.IsReady && !CanOptimizeTokenizer(tokenizer, knowledge.Analysis.Result))
        {
            AdvanceOptimizeTokenizer(job, tokenizer);
            return;
        }

        double needed = GetTokenOptimizeSeconds(pc);
        job.Seconds += seconds;
        if (job.Seconds < needed || !knowledge.IsReady)
        {
            return;
        }

        TokenAnalysis analysis = knowledge.Analysis.Result;
        if (!CanOptimizeTokenizer(tokenizer, analysis))
        {
            job.Seconds = needed;
            AdvanceOptimizeTokenizer(job, tokenizer);
            return;
        }

        job.Seconds -= needed;
        if (job.Seconds > needed)
        {
            job.Seconds = 0;
        }

        job.Attempts++;
        bool changed = TryOptimizeTokenizer(job, tokenizer, analysis);
        if (changed)
        {
            UpdateKnowledge(tokenizer);
            if (TokenPage?.Tokenizer == tokenizer)
            {
                TokenPage.ShowFoundToken();
            }
        }

        AdvanceOptimizeTokenizer(job, tokenizer);
    }

    private void AdvanceOptimizeTokenizer(MachineJob job, Tokenizer current)
    {
        if (State.Tokenizers.Count <= 1)
        {
            return;
        }

        int currentIndex = State.Tokenizers.IndexOf(current);
        if (currentIndex < 0)
        {
            job.TokenizerId = FindOptimizeTokenizer()?.Id;
            return;
        }

        // Move to the next tokenizer that still has useful improvements.
        int nextId = State.Tokenizers[(currentIndex + 1) % State.Tokenizers.Count].Id;
        job.TokenizerId = FindOptimizeTokenizer(nextId)?.Id;
    }

    private bool CanOptimizeTokenizer(Tokenizer tokenizer, TokenAnalysis analysis)
    {
        List<TokenCandidate> candidates = [.. GetFreeCandidates(tokenizer, analysis)];
        if (candidates.Count == 0)
        {
            return false;
        }

        if (GetTokenRoom(tokenizer) > 0 || analysis.Useless.Count > 0)
        {
            return true;
        }

        return FindImprovingSwap(tokenizer, analysis, candidates[0].Token) != null;
    }

    private string? FindImprovingSwap(Tokenizer tokenizer, TokenAnalysis analysis, string bestToken)
    {
        string? playerTarget = GetPlayerTarget(tokenizer);
        string? rarest = tokenizer.Tokens
            .Where(token => !token.Equals(playerTarget, StringComparison.OrdinalIgnoreCase))
            .OrderBy(token => analysis.Shares.TryGetValue(token, out double share) ? share : double.MaxValue)
            .ThenBy(token => token.Length)
            .FirstOrDefault();
        if (rarest == null)
        {
            return null;
        }

        TokenKnowledge knowledge = UpdateKnowledge(tokenizer);
        if (knowledge.SwapCheckKey == (rarest, bestToken))
        {
            return knowledge.SwapImproves ? rarest : null;
        }

        Dictionary<string, double> mix = tokenizer.DatasetIds.ToDictionary(id => id, _ => 1.0);
        double currentSpeed = TokenizerRules.MeasureMix(tokenizer.Tokens, mix);
        List<string> trial = [.. tokenizer.Tokens];
        trial.Remove(rarest);
        trial.Add(bestToken);
        double trialSpeed = TokenizerRules.MeasureMix(trial, mix);
        bool improves = trialSpeed > currentSpeed + MinOptimizeSpeedGain;
        knowledge.SwapCheckKey = (rarest, bestToken);
        knowledge.SwapImproves = improves;
        return improves ? rarest : null;
    }

    private bool TryOptimizeTokenizer(MachineJob job, Tokenizer tokenizer, TokenAnalysis analysis)
    {
        List<TokenCandidate> candidates = [.. GetFreeCandidates(tokenizer, analysis)];
        if (candidates.Count == 0)
        {
            return false;
        }

        string bestToken = candidates[0].Token;

        // 1. Free slot available: add the best candidate directly.
        if (GetTokenRoom(tokenizer) > 0)
        {
            tokenizer.Tokens.Add(bestToken);
            RecordOptimizeSwap(job, "", bestToken);
            return true;
        }

        // 2. Unused token available: replace it with the best candidate.
        if (analysis.Useless.Count > 0)
        {
            string useless = analysis.Useless[0];
            tokenizer.Tokens.Remove(useless);
            tokenizer.Tokens.Add(bestToken);
            RecordOptimizeSwap(job, useless, bestToken);
            return true;
        }

        // 3. Full and all tokens used: swap the lowest-share token only if it genuinely improves speed.
        if (FindImprovingSwap(tokenizer, analysis, bestToken) is not { } rarest)
        {
            return false;
        }

        tokenizer.Tokens.Remove(rarest);
        tokenizer.Tokens.Add(bestToken);
        RecordOptimizeSwap(job, rarest, bestToken);
        return true;
    }

    private void RecordOptimizeSwap(MachineJob job, string removed, string added)
    {
        job.Found++;
        job.LastToken = added;
        job.RecentSwaps.Insert(0, new TokenSwap(removed, added));
        if (job.RecentSwaps.Count > MaxRecentSwaps)
        {
            job.RecentSwaps.RemoveRange(MaxRecentSwaps, job.RecentSwaps.Count - MaxRecentSwaps);
        }

        Report(GameEventType.TokenFound, added);
    }
}
