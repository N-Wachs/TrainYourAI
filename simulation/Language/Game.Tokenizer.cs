using System.Runtime.CompilerServices;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Language;
using TrainYourAI.Simulation.Online;

namespace TrainYourAI.Simulation;

public sealed partial class Game
{
    public const int MaxTokenizers = 12;

    /// <summary>From this slot limit on whole words can be marked in one go.</summary>
    public const int WordMarkLimit = 80;

    /// <summary>So long a tokenizer may be over its limit. Trying out datasets or moving parts must not cost tokens at once.</summary>
    public const double TrimDelaySeconds = 20;

    /// <summary>So long a GPU or RAM may lie in the garage on its way into another machine before tokens are lost.</summary>
    public const double RebuildSeconds = 300;

    private const double SearchPerTokenRate = 0.1;

    /// <summary>For every tokenizer over its limit (by id) for how many seconds already.</summary>
    private readonly Dictionary<int, double> _overLimitSeconds = [];

    private int _lastTokenLimit;
    private double _secondsSinceLessMemory = double.PositiveInfinity;

    private readonly ConditionalWeakTable<Tokenizer, UsedSlots> _usedSlots = [];

    /// <summary>The number of the player who sits at this computer. Guests have other numbers at the host.</summary>
    private const int OwnPlayer = 0;

    /// <summary>One page for every tokenizer somebody looks at, by the id of the tokenizer. Players with the same one share it.</summary>
    private readonly Dictionary<int, TokenPage> _pages = [];

    /// <summary>For every player who has opened a page the id of the tokenizer.</summary>
    private readonly Dictionary<int, int> _viewedTokenizers = [];

    private TokenPage? OwnPage => _viewedTokenizers.TryGetValue(OwnPlayer, out int id) ? _pages.GetValueOrDefault(id) : null;

    /// <summary>The open page of this tokenizer, null if nobody looks at it.</summary>
    public TokenPage? GetTokenPage(Tokenizer tokenizer) => _pages.GetValueOrDefault(tokenizer.Id);

    /// <summary>All memory of the PCs decides how many token slots fit into a tokenizer.</summary>
    public int TokenLimit => TokenizerRules.GetTokenLimit(GetVram(State.Pcs) + GetRam(State.Pcs));

    /// <summary>Current unlocked tokenizer generation (Gen 1 Subword, Gen 2 Phrase, Gen 3 Macro).</summary>
    public TokenizerGen TokenizerGen => TokenizerRules.GetGen(TokenLimit);

    public bool CanMarkWords => TokenLimit >= WordMarkLimit;

    /// <summary>Slot cost (1 to 20) of this token in the given tokenizer's dataset mix.</summary>
    public int GetTokenCost(Tokenizer tokenizer, string token) => TokenizerRules.GetTokenCost(token, tokenizer.DatasetIds);

    /// <summary>Total slots currently occupied by all tokens in this tokenizer.</summary>
    public int GetUsedSlots(Tokenizer tokenizer)
    {
        // Asked many times per frame, so it is only added up again after a change of the tokens or the texts.
        TokenIndex index = TokenIndex.Get(tokenizer.Tokens);
        if (_usedSlots.TryGetValue(tokenizer, out UsedSlots? known)
            && known.Index == index
            && known.DatasetIds.SequenceEqual(tokenizer.DatasetIds))
        {
            return known.Count;
        }

        int count = TokenizerRules.GetUsedSlots(tokenizer.Tokens, tokenizer.DatasetIds);
        _usedSlots.AddOrUpdate(tokenizer, new UsedSlots(index, [.. tokenizer.DatasetIds], count));
        return count;
    }

    /// <summary>Free slots left in this tokenizer (can be negative if memory dropped or datasets changed).</summary>
    public int GetFreeSlots(Tokenizer tokenizer) => TokenLimit - GetUsedSlots(tokenizer);

    /// <summary>Places per second that the computer finds by itself, more with a better CPU.</summary>
    public double SearchSpeed
    {
        get
        {
            int best = RunningPcs.SelectMany(pc => pc.GetParts(PartKinds.Cpu)).Select(cpu => Parts.Get(cpu).Search).DefaultIfEmpty(0).Max();
            return best * SearchPerTokenRate * (1 + best * 0.3);
        }
    }

    /// <returns>The new one, null if there is no room. Also null for a copy, there it comes with the next update.</returns>
    public Tokenizer? CreateTokenizer()
    {
        if (State.Tokenizers.Count >= MaxTokenizers)
        {
            return null;
        }

        if (Send(new CreateTokenizer()))
        {
            return null;
        }

        int id = NextId();
        var tokenizer = new Tokenizer { Id = id, DatasetIds = [State.DatasetIds[^1]] };
        State.Tokenizers.Add(tokenizer);
        RenameTokenizers();
        return tokenizer;
    }

    public Tokenizer? CopyTokenizer(Tokenizer original)
    {
        if (State.Tokenizers.Count >= MaxTokenizers || Send(new CopyTokenizer(original.Id)) || CreateTokenizer() is not { } copy)
        {
            return null;
        }

        copy.Tokens = [.. original.Tokens];
        copy.DatasetIds = [.. original.DatasetIds];
        RenameTokenizers();
        return copy;
    }

    /// <summary>Models that were made with it keep their own copy.</summary>
    public bool DeleteTokenizer(Tokenizer tokenizer)
    {
        if (State.Tokenizers.Count <= 1 || !State.Tokenizers.Contains(tokenizer))
        {
            return false;
        }

        if (Send(new DeleteTokenizer(tokenizer.Id)))
        {
            return true;
        }

        State.Tokenizers.Remove(tokenizer);
        _pages.Remove(tokenizer.Id);
        RenameTokenizers();
        return true;
    }

    /// <summary>Adds or removes a dataset the texts come from. At least one stays.</summary>
    public void ToggleTokenizerDataset(Tokenizer tokenizer, string datasetId)
    {
        if (Send(new ToggleDataset(tokenizer.Id, datasetId, !tokenizer.DatasetIds.Contains(datasetId))))
        {
            return;
        }

        if (tokenizer.DatasetIds.Contains(datasetId))
        {
            if (tokenizer.DatasetIds.Count > 1)
            {
                tokenizer.DatasetIds.Remove(datasetId);
            }
        }
        else if (OwnsDataset(datasetId))
        {
            tokenizer.DatasetIds.Add(datasetId);
        }

        RenameTokenizers();
        GetTokenPage(tokenizer)?.ShowNewText();
    }

    public TokenPage OpenTokenPage(Tokenizer tokenizer)
    {
        if (!IsCopy)
        {
            return OpenTokenPage(OwnPlayer, tokenizer);
        }

        if (_viewedTokenizers.GetValueOrDefault(OwnPlayer) != tokenizer.Id)
        {
            _viewedTokenizers[OwnPlayer] = tokenizer.Id;
            Send(new OpenPage(tokenizer.Id));
        }

        return GetCopiedPage(tokenizer);
    }

    /// <summary>The host calls this when a guest has left.</summary>
    public void RemovePlayer(int player)
    {
        _viewedTokenizers.Remove(player);
        CloseUnusedPages();
    }

    private TokenPage OpenTokenPage(int player, Tokenizer tokenizer)
    {
        _viewedTokenizers[player] = tokenizer.Id;
        CloseUnusedPages();
        if (GetTokenPage(tokenizer) is { } open)
        {
            return open;
        }

        var page = new TokenPage(
            Data,
            tokenizer,
            _random,
            () => TokenizerGen,
            token => GetTokenCost(tokenizer, token),
            () => GetFreeSlots(tokenizer));
        page.Completed += token => Report(GameEventType.TokenCompleted, token);
        _pages[tokenizer.Id] = page;
        return page;
    }

    /// <summary>For a copy: the page is empty until its text comes from the host.</summary>
    private TokenPage GetCopiedPage(Tokenizer tokenizer)
    {
        if (GetTokenPage(tokenizer) is not { } page)
        {
            page = TokenPage.CreateCopy(
                Data, tokenizer, _random, () => TokenizerGen, token => GetTokenCost(tokenizer, token), () => GetFreeSlots(tokenizer), _send!);
            _pages[tokenizer.Id] = page;
        }

        return page;
    }

    private void CloseUnusedPages()
    {
        foreach (int id in _pages.Keys.Where(id => !_viewedTokenizers.ContainsValue(id)).ToArray())
        {
            _pages.Remove(id);
        }
    }

    public void ClickToken(TokenPlace place) => OwnPage?.Click(place, GetFreeSlots(OwnPage.Tokenizer) > 0);

    /// <summary>Marks the whole word at this place. False if that is not possible, then nothing changes.</summary>
    public bool ClickWord(TokenPlace place) =>
        CanMarkWords && OwnPage is { } page && GetFreeSlots(page.Tokenizer) > 0 && page.ChooseWord(place.Word);

    public void DeleteToken(Tokenizer tokenizer, string token)
    {
        if (Send(new DeleteToken(tokenizer.Id, token)))
        {
            return;
        }

        if (tokenizer.Tokens.Remove(token))
        {
            GetTokenPage(tokenizer)?.Refresh();
        }
    }

    /// <summary>How much faster a model answers with this tokenizer, measured with the datasets it was trained on.</summary>
    public double GetTokenizerSpeed(Tokenizer tokenizer) =>
        TokenizerRules.MeasureMix(tokenizer.Tokens, tokenizer.DatasetIds.ToDictionary(id => id, _ => 1.0));

    /// <summary>
    /// Migration for existing saves after slot-cost or limit changes: trims any over-limit tokenizer by removing
    /// unused tokens first, then the lowest efficiency-per-slot tokens until it fits within <see cref="TokenLimit"/>.
    /// </summary>
    internal void TrimTokenizersToLimit()
    {
        int limit = TokenLimit;
        foreach (Tokenizer tokenizer in State.Tokenizers)
        {
            TrimTokenizer(tokenizer, limit);
        }
    }

    private void TrimTokenizer(Tokenizer tokenizer, int limit)
    {
        int used = GetUsedSlots(tokenizer);
        while (used > limit && tokenizer.Tokens.Count > 0)
        {
            Dictionary<string, double> shares = TokenizerRules.MeasureShares(tokenizer.Tokens, tokenizer.DatasetIds);
            var costs = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (string token in tokenizer.Tokens)
            {
                costs.TryAdd(token, GetTokenCost(tokenizer, token));
            }

            // 1. Drop unused tokens first (highest slot cost first).
            List<string> useless = [.. tokenizer.Tokens
                .Where(token => shares.GetValueOrDefault(token) <= 0)
                .OrderByDescending(token => costs[token])
                .ThenBy(token => token.Length)];
            if (useless.Count > 0)
            {
                foreach (string token in useless)
                {
                    if (used <= limit)
                    {
                        break;
                    }

                    if (tokenizer.Tokens.Remove(token))
                    {
                        used -= costs[token];
                    }
                }

                continue;
            }

            // 2. Drop the worst efficiency-per-slot tokens in small batches so shares stay accurate.
            int excess = used - limit;
            int batchSlots = Math.Max(1, excess / 8);
            int removedSlots = 0;
            List<string> weakest = [.. tokenizer.Tokens
                .OrderBy(token => shares.GetValueOrDefault(token) / Math.Max(1, costs[token]))
                .ThenBy(token => shares.GetValueOrDefault(token))
                .ThenByDescending(token => costs[token])
                .ThenBy(token => token.Length)];
            foreach (string token in weakest)
            {
                if (used <= limit || (removedSlots >= batchSlots && removedSlots > 0))
                {
                    break;
                }

                if (tokenizer.Tokens.Remove(token))
                {
                    int cost = costs[token];
                    used -= cost;
                    removedSlots += cost;
                }
            }
        }
    }

    /// <summary>
    /// A token costs more slots with other datasets, and less memory means fewer slots. So a full tokenizer can get over its limit
    /// without a new token. After a part was taken out there is more time, if it still lies in the garage to be installed again.
    /// </summary>
    private void StepTokenLimits(double seconds)
    {
        int limit = TokenLimit;
        _secondsSinceLessMemory = limit < _lastTokenLimit ? 0 : _secondsSinceLessMemory + seconds;
        _lastTokenLimit = limit;
        int allowed = _secondsSinceLessMemory < RebuildSeconds ? GetLimitWithSpareParts() : limit;
        foreach (Tokenizer tokenizer in State.Tokenizers)
        {
            if (GetUsedSlots(tokenizer) <= allowed)
            {
                _overLimitSeconds.Remove(tokenizer.Id);
                continue;
            }

            double time = _overLimitSeconds.GetValueOrDefault(tokenizer.Id) + seconds;
            _overLimitSeconds[tokenizer.Id] = time;
            if (time < TrimDelaySeconds)
            {
                continue;
            }

            _overLimitSeconds.Remove(tokenizer.Id);
            int before = tokenizer.Tokens.Count;
            TrimTokenizer(tokenizer, limit);
            GetTokenPage(tokenizer)?.Refresh();
            Report(GameEventType.TokensTrimmed, tokenizer.Name, before - tokenizer.Tokens.Count);
        }
    }

    private int GetLimitWithSpareParts() => TokenizerRules.GetTokenLimit(GetVram(State.Pcs) + GetRam(State.Pcs)
        + State.Inventory.Where(part => part.Kind is PartKinds.Gpu or PartKinds.Ram).Sum(part => Parts.Get(part).Memory));

    private void StepTokenizer(double seconds)
    {
        foreach (TokenPage page in _pages.Values)
        {
            page.Step(seconds, SearchSpeed);
        }
    }

    private void RenameTokenizers()
    {
        var groups = new Dictionary<string, List<Tokenizer>>();
        foreach (Tokenizer tokenizer in State.Tokenizers)
        {
            string baseName = GetTokenizerBaseName(tokenizer);
            if (!groups.TryGetValue(baseName, out List<Tokenizer>? list))
            {
                list = [];
                groups[baseName] = list;
            }

            list.Add(tokenizer);
        }

        foreach ((string baseName, List<Tokenizer> list) in groups)
        {
            if (list.Count == 1)
            {
                list[0].Name = baseName;
            }
            else
            {
                for (int index = 0; index < list.Count; index++)
                {
                    list[index].Name = $"{baseName} {index + 1}";
                }
            }
        }
    }

    private string GetTokenizerBaseName(Tokenizer tokenizer)
    {
        string? kind = null;
        foreach (string id in tokenizer.DatasetIds)
        {
            string current = Data.GetDataset(id).Kind;
            if (kind == null)
            {
                kind = current;
            }
            else if (kind != current)
            {
                return "General";
            }
        }

        return kind switch
        {
            "story" => "Story",
            "languages" => "Languages",
            "homework" => "Homework",
            "assistant" => "Assistant",
            "code" => "Code",
            "researcher" => "Research",
            "medicine" => "Medicine",
            _ => "General",
        };
    }

    /// <summary>The occupied slots of a tokenizer and the tokens and texts they were added up for.</summary>
    private sealed record UsedSlots(TokenIndex Index, string[] DatasetIds, int Count);
}
