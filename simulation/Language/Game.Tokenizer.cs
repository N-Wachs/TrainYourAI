using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Language;

namespace TrainYourAI.Simulation;

public sealed partial class Game
{
    public const int MaxTokenizers = 12;

    /// <summary>From this limit on whole words can be marked in one go.</summary>
    public const int WordMarkLimit = 100;

    private const double SearchPerTokenRate = 0.1;

    /// <summary>The open page of the tokenizer app, null if the player has not started one.</summary>
    public TokenPage? TokenPage { get; private set; }

    /// <summary>All memory of the running PCs decides how many tokens fit into a tokenizer.</summary>
    public int TokenLimit => TokenizerRules.GetTokenLimit(GetVram(State.Pcs) + GetRam(State.Pcs));

    public bool CanMarkWords => TokenLimit >= WordMarkLimit;

    /// <summary>Places per second that the computer finds by itself, more with a better CPU.</summary>
    public double SearchSpeed
    {
        get
        {
            int best = RunningPcs.SelectMany(pc => pc.GetParts(PartKinds.Cpu)).Select(cpu => Parts.Get(cpu).Search).DefaultIfEmpty(0).Max();
            return best * SearchPerTokenRate * (1 + best * 0.3);
        }
    }

    public Tokenizer? CreateTokenizer()
    {
        if (State.Tokenizers.Count >= MaxTokenizers)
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
        if (CreateTokenizer() is not { } copy)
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
        if (State.Tokenizers.Count <= 1 || !State.Tokenizers.Remove(tokenizer))
        {
            return false;
        }

        if (TokenPage?.Tokenizer == tokenizer)
        {
            TokenPage = null;
        }

        RenameTokenizers();
        return true;
    }

    /// <summary>Adds or removes a dataset the texts come from. At least one stays.</summary>
    public void ToggleTokenizerDataset(Tokenizer tokenizer, string datasetId)
    {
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
        if (TokenPage?.Tokenizer == tokenizer)
        {
            TokenPage.ShowNewText();
        }
    }

    public TokenPage OpenTokenPage(Tokenizer tokenizer)
    {
        if (TokenPage?.Tokenizer != tokenizer)
        {
            TokenPage = new TokenPage(Data, tokenizer, _random);
            TokenPage.Completed += token => Report(GameEventType.TokenCompleted, token);
        }

        return TokenPage;
    }

    public void ClickToken(TokenPlace place) => TokenPage?.Click(place, TokenPage.Tokenizer.Tokens.Count < TokenLimit);

    /// <summary>Marks the whole word at this place. False if that is not possible, then nothing changes.</summary>
    public bool ClickWord(TokenPlace place) =>
        CanMarkWords && TokenPage != null && TokenPage.Tokenizer.Tokens.Count < TokenLimit && TokenPage.ChooseWord(place.Word);

    public void DeleteToken(Tokenizer tokenizer, string token)
    {
        if (tokenizer.Tokens.Remove(token) && TokenPage?.Tokenizer == tokenizer)
        {
            TokenPage.Refresh();
        }
    }

    /// <summary>How much faster a model answers with this tokenizer, measured with the datasets it was trained on.</summary>
    public double GetTokenizerSpeed(Tokenizer tokenizer) =>
        TokenizerRules.MeasureMix(tokenizer.Tokens, tokenizer.DatasetIds.ToDictionary(id => id, _ => 1.0));

    private void StepTokenizer(double seconds) => TokenPage?.Step(seconds, SearchSpeed);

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
}
