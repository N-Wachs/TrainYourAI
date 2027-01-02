using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Language;
using TrainYourAI.Simulation.Online;

namespace TrainYourAI.Simulation;

/// <summary>
/// Passive CPU-based tokenizer optimization. Needs no finished model and no VRAM, runs slowly across all tokenizers,
/// removes unused or low-efficiency tokens and replaces them with more efficient ones (accounting for weighted slot costs),
/// and skips or pauses when no tokenizer can be improved further.
/// </summary>
public sealed partial class Game
{
    private const double BaseOptimizeSeconds = 240;
    private const double MinOptimizeSeconds = 35;
    private const double MaxOptimizeSeconds = 240;
    private const double RareTokenShareThreshold = 0.0005;
    private const int MaxRecentSwaps = 6;
    private const double MinOptimizeSpeedGain = 0.0005;
    private const int MaxSwapEvictions = 20;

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
        IsTokenOptimizePaused(tokenizer, TokenLimit);

    /// <summary>True if no tokenizer can be improved by the CPU optimizer right now.</summary>
    public bool IsTokenOptimizePaused() => FindOptimizeTokenizer() == null;

    private bool IsTokenOptimizePaused(Tokenizer tokenizer, int limit) =>
        GetAnalysis(tokenizer, limit) is { } analysis && !CanOptimizeTokenizer(tokenizer, analysis, limit);

    /// <summary>The tokenizer this machine is currently optimizing, or null if all tokenizers are already optimized.</summary>
    public Tokenizer? GetOptimizeTokenizer(Pc pc) =>
        pc.Job.Type == MachineJobType.TokenOptimize ? FindOptimizeTokenizer(pc.Job.TokenizerId) : null;

    /// <summary>Picks a tokenizer that can still be improved, keeping the preferred one while it qualifies.</summary>
    internal Tokenizer? FindOptimizeTokenizer(int? preferredId = null) => FindOptimizeTokenizer(preferredId, TokenLimit);

    private Tokenizer? FindOptimizeTokenizer(int? preferredId, int limit)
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
            if (!IsTokenOptimizePaused(candidate, limit))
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

        if (Send(new StartTokenOptimize(State.Pcs.IndexOf(pc))))
        {
            return true;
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

        int limit = TokenLimit;
        foreach (Pc pc in State.Pcs)
        {
            if (pc.Job.Type != MachineJobType.TokenOptimize || !IsRunning(pc))
            {
                continue;
            }

            Tokenizer? tokenizer = FindOptimizeTokenizer(pc.Job.TokenizerId, limit);
            if (tokenizer == null)
            {
                continue;
            }

            pc.Job.TokenizerId = tokenizer.Id;
            StepTokenOptimize(pc, pc.Job, tokenizer, seconds, limit);
        }
    }

    private void StepTokenOptimize(Pc pc, MachineJob job, Tokenizer tokenizer, double seconds, int limit)
    {
        TokenKnowledge knowledge = UpdateKnowledge(tokenizer, limit);
        knowledge.Age += seconds;
        if (knowledge.IsReady && !CanOptimizeTokenizer(tokenizer, knowledge.Analysis.Result, limit))
        {
            AdvanceOptimizeTokenizer(job, tokenizer, limit);
            return;
        }

        double needed = GetTokenOptimizeSeconds(pc);
        job.Seconds += seconds;
        if (job.Seconds < needed || !knowledge.IsReady)
        {
            return;
        }

        TokenAnalysis analysis = knowledge.Analysis.Result;
        if (!CanOptimizeTokenizer(tokenizer, analysis, limit))
        {
            job.Seconds = needed;
            AdvanceOptimizeTokenizer(job, tokenizer, limit);
            return;
        }

        job.Seconds -= needed;
        if (job.Seconds > needed)
        {
            job.Seconds = 0;
        }

        job.Attempts++;
        double speedBefore = GetTokenizerSpeed(tokenizer);
        bool changed = TryOptimizeTokenizer(job, tokenizer, analysis, limit);
        if (changed)
        {
            // Only the own swaps count, the player and other machines can change the same tokenizer meanwhile.
            job.SpeedGains[tokenizer.Id] = job.SpeedGains.GetValueOrDefault(tokenizer.Id, 1) * GetTokenizerSpeed(tokenizer) / speedBefore;
            UpdateKnowledge(tokenizer, limit);
            GetTokenPage(tokenizer)?.ShowFoundToken();
        }

        AdvanceOptimizeTokenizer(job, tokenizer, limit);
    }

    private void AdvanceOptimizeTokenizer(MachineJob job, Tokenizer current, int limit)
    {
        if (State.Tokenizers.Count <= 1)
        {
            return;
        }

        int currentIndex = State.Tokenizers.IndexOf(current);
        if (currentIndex < 0)
        {
            job.TokenizerId = FindOptimizeTokenizer(null, limit)?.Id;
            return;
        }

        // Move to the next tokenizer that still has useful improvements.
        int nextId = State.Tokenizers[(currentIndex + 1) % State.Tokenizers.Count].Id;
        job.TokenizerId = FindOptimizeTokenizer(nextId, limit)?.Id;
    }

    /// <summary>
    /// Asked by every machine in every frame, so the answer is kept until something it depends on changes.
    /// Changed tokens or texts always bring new knowledge without an answer.
    /// </summary>
    private bool CanOptimizeTokenizer(Tokenizer tokenizer, TokenAnalysis analysis, int limit)
    {
        TokenKnowledge knowledge = UpdateKnowledge(tokenizer, limit);
        string? target = GetPlayerTarget(tokenizer);
        if (knowledge.OptimizeCheck is { } check
            && ReferenceEquals(check.Analysis, analysis)
            && check.Limit == limit
            && check.Target == target)
        {
            return check.CanOptimize;
        }

        bool canOptimize = CheckOptimizeTokenizer(tokenizer, analysis, limit);
        knowledge.OptimizeCheck = new OptimizeCheck(analysis, limit, target, canOptimize);
        return canOptimize;
    }

    private bool CheckOptimizeTokenizer(Tokenizer tokenizer, TokenAnalysis analysis, int limit)
    {
        List<TokenCandidate> candidates = [.. GetFreeCandidates(tokenizer, analysis)];
        if (candidates.Count == 0)
        {
            return false;
        }

        int free = GetTokenRoom(tokenizer, limit);
        int uselessSlots = GetUselessSlots(tokenizer, analysis);
        if (candidates.Any(candidate => candidate.Cost <= free + uselessSlots))
        {
            return true;
        }

        return FindImprovingSwap(tokenizer, analysis, candidates, limit) != null;
    }

    private (List<string> Removed, TokenCandidate Added)? FindImprovingSwap(
        Tokenizer tokenizer, TokenAnalysis analysis, List<TokenCandidate> candidates, int limit)
    {
        string? playerTarget = GetPlayerTarget(tokenizer);
        int free = GetTokenRoom(tokenizer, limit);

        // Pick the best efficiency-per-slot candidate that could plausibly fit within the tokenizer's total limit.
        TokenCandidate? bestCandidate = candidates
            .Where(candidate => candidate.Cost <= limit)
            .OrderByDescending(candidate => candidate.Saved / Math.Max(1, candidate.Cost))
            .ThenByDescending(candidate => candidate.Saved)
            .Cast<TokenCandidate?>()
            .FirstOrDefault();
        if (bestCandidate is not { } best)
        {
            return null;
        }

        // Gather the lowest efficiency-per-slot existing tokens until we free enough slots for best.Cost.
        List<string> removable = [.. tokenizer.Tokens
            .Where(token => !token.Equals(playerTarget, StringComparison.OrdinalIgnoreCase))
            .OrderBy(token => analysis.Shares.GetValueOrDefault(token, 1) / Math.Max(1, GetTokenCost(tokenizer, token)))
            .ThenBy(token => analysis.Shares.GetValueOrDefault(token, 1))
            .ThenByDescending(token => GetTokenCost(tokenizer, token))
            .ThenBy(token => token.Length)];

        var evict = new List<string>();
        int freed = free;
        foreach (string token in removable)
        {
            if (freed >= best.Cost || evict.Count >= MaxSwapEvictions)
            {
                break;
            }

            evict.Add(token);
            freed += GetTokenCost(tokenizer, token);
        }

        if (evict.Count == 0 || freed < best.Cost)
        {
            return null;
        }

        string removedKey = string.Join('|', evict);
        TokenKnowledge knowledge = UpdateKnowledge(tokenizer, limit);
        if (knowledge.SwapCheckKey == (removedKey, best.Token))
        {
            return knowledge.SwapImproves ? (evict, best) : null;
        }

        Dictionary<string, double> mix = tokenizer.DatasetIds.ToDictionary(id => id, _ => 1.0);
        double currentSpeed = TokenizerRules.MeasureMix(tokenizer.Tokens, mix);
        List<string> trial = [.. tokenizer.Tokens];
        foreach (string token in evict)
        {
            trial.Remove(token);
        }

        trial.Add(best.Token);
        double trialSpeed = TokenizerRules.MeasureMix(trial, mix);
        bool improves = trialSpeed > currentSpeed + MinOptimizeSpeedGain;
        knowledge.SwapCheckKey = (removedKey, best.Token);
        knowledge.SwapImproves = improves;
        return improves ? (evict, best) : null;
    }

    private bool TryOptimizeTokenizer(MachineJob job, Tokenizer tokenizer, TokenAnalysis analysis, int limit)
    {
        List<TokenCandidate> candidates = [.. GetFreeCandidates(tokenizer, analysis)];
        if (candidates.Count == 0)
        {
            return false;
        }

        int free = GetTokenRoom(tokenizer, limit);

        // 1. Free slots available: add the best fitting candidate directly.
        TokenCandidate? direct = candidates
            .Where(candidate => candidate.Cost <= free)
            .OrderByDescending(candidate => candidate.Saved / Math.Max(1, candidate.Cost))
            .ThenByDescending(candidate => candidate.Saved)
            .Cast<TokenCandidate?>()
            .FirstOrDefault();
        if (direct is { } directPick)
        {
            tokenizer.Tokens.Add(directPick.Token);
            RecordOptimizeSwap(job, "", directPick.Token);
            return true;
        }

        // 2. Unused tokens available: replace enough unused tokens to fit the best candidate.
        int uselessSlots = GetUselessSlots(tokenizer, analysis);
        if (uselessSlots > 0)
        {
            TokenCandidate? replacePick = candidates
                .Where(candidate => candidate.Cost <= free + uselessSlots)
                .OrderByDescending(candidate => candidate.Saved / Math.Max(1, candidate.Cost))
                .ThenByDescending(candidate => candidate.Saved)
                .Cast<TokenCandidate?>()
                .FirstOrDefault();
            if (replacePick is { } pick)
            {
                int room = free;
                var removed = new List<string>();
                foreach (string useless in analysis.Useless.OrderByDescending(item => GetTokenCost(tokenizer, item)))
                {
                    if (room >= pick.Cost)
                    {
                        break;
                    }

                    if (tokenizer.Tokens.Remove(useless))
                    {
                        removed.Add(useless);
                        room += GetTokenCost(tokenizer, useless);
                    }
                }

                tokenizer.Tokens.Add(pick.Token);
                string removedLabel = removed.Count == 1 ? removed[0] : $"{removed[0]} +{removed.Count - 1}";
                RecordOptimizeSwap(job, removedLabel, pick.Token);
                return true;
            }
        }

        // 3. Full and all tokens used: swap the lowest efficiency-per-slot token(s) only if it genuinely improves speed.
        if (FindImprovingSwap(tokenizer, analysis, candidates, limit) is not { } swap)
        {
            return false;
        }

        foreach (string removed in swap.Removed)
        {
            tokenizer.Tokens.Remove(removed);
        }

        tokenizer.Tokens.Add(swap.Added.Token);
        string label = swap.Removed.Count == 1 ? swap.Removed[0] : $"{swap.Removed[0]} +{swap.Removed.Count - 1}";
        RecordOptimizeSwap(job, label, swap.Added.Token);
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

    /// <summary>Whether a tokenizer can be improved, and what this answer depends on besides its tokens and texts.</summary>
    private sealed record OptimizeCheck(TokenAnalysis Analysis, int Limit, string? Target, bool CanOptimize);
}
