using TrainYourAI.Simulation.Data;

namespace TrainYourAI.Simulation.Training;

/// <summary>A finished model. It belongs together with the copy of its tokenizer and never changes again.</summary>
public sealed class AiModel
{
    public int Id { get; set; }

    public string Name { get; set; } = "";

    public string Kind { get; set; } = GameData.GeneralKind;

    public double Parameters { get; set; }

    /// <summary>How much of its ability the model has reached, 0 to 1.</summary>
    public double Quality { get; set; }

    public Dictionary<string, double> Skills { get; set; } = [];

    /// <summary>Share of each dataset, together 1.</summary>
    public Dictionary<string, double> Mix { get; set; } = [];

    public string TokenizerName { get; set; } = "";

    /// <summary>The copy of its tokenizer.</summary>
    public List<string> Tokens { get; set; } = [];

    /// <summary>Average letters per token in the texts of its datasets.</summary>
    public double LettersPerToken { get; set; } = 1;

    /// <summary>How much each layer suffers from fewer bits.</summary>
    public double[] LayerSensitivity { get; set; } = [];

    /// <summary>16, 8 or 4 for each layer, chosen before the release.</summary>
    public int[] LayerBits { get; set; } = [];

    public bool WasReleased { get; set; }
}

public enum TaskType
{
    PickBest,
    SortAnswers,
    GoodOrBad,
    FindMistake,
}

/// <param name="Grade">2 is good, 1 is medium, 0 is bad.</param>
public sealed record Answer(string Text, int Grade);

/// <summary>One thing to rate. The model first has to write its answers.</summary>
public sealed class RatingTask
{
    public required TaskType Type { get; init; }

    public required string Prompt { get; init; }

    /// <summary>Three answers, or one for GoodOrBad and FindMistake.</summary>
    public required List<Answer> Answers { get; init; }

    /// <summary>For FindMistake: which word of the answer is wrong.</summary>
    public int MistakeWord { get; init; } = -1;

    /// <summary>Each answer in the real tokens of the tokenizer of this model, set when the prompt is sent.</summary>
    public List<List<string>> AnswerTokens { get; set; } = [];

    /// <summary>For SortAnswers: the indexes of the answers that already have a place, the best one first.</summary>
    public List<int> Order { get; set; } = [];

    /// <summary>All answers are written at the same time, token by token.</summary>
    public double WrittenTokens { get; set; }

    public bool IsWritten => AnswerTokens.Count > 0 && WrittenTokens >= AnswerTokens.Max(tokens => tokens.Count);

    public IEnumerable<string> GetWrittenTokens(int answer) => AnswerTokens[answer].Take((int)WrittenTokens);

    public string GetWrittenText(int answer) => string.Concat(GetWrittenTokens(answer));
}

/// <summary>What a test found out.</summary>
public sealed class TestResult
{
    public double Index { get; set; }

    /// <summary>In percent, in the order of the tests of the run.</summary>
    public List<double> Scores { get; set; } = [];

    /// <summary>Number of ratings when the test was made.</summary>
    public int RatingCount { get; set; }
}

public sealed class TrainingRun
{
    public int Id { get; set; }

    public string Kind { get; set; } = GameData.GeneralKind;

    public double Parameters { get; set; }

    public Dictionary<string, double> Mix { get; set; } = [];

    public string TokenizerName { get; set; } = "";

    /// <summary>Copy of the tokenizer, the model really writes with these tokens.</summary>
    public List<string> Tokens { get; set; } = [];

    public double LettersPerToken { get; set; } = 1;

    public double Seconds { get; set; }

    public int RatingCount { get; set; }

    /// <summary>Good ratings in a row. Only for the pride of the player.</summary>
    public int Streak { get; set; }

    public double General { get; set; }

    public Dictionary<string, double> Skills { get; set; } = [];

    /// <summary>What is practised at the moment, null while the player chooses.</summary>
    public string? FocusId { get; set; }

    public int RatingsLeft { get; set; }

    public List<string> Tests { get; set; } = [];

    public TestResult? LastTest { get; set; }

    public TestResult? PreviousTest { get; set; }

    /// <summary>All AI Indexes so far with the number of ratings, for the curve.</summary>
    public List<TestResult> TestHistory { get; set; } = [];

    public double TestSecondsLeft { get; set; }

    public double TestSecondsTotal { get; set; }

    /// <summary>The machine that trains the model.</summary>
    public int PcIndex { get; set; }

    /// <summary>Seconds that RSI has read the current answers.</summary>
    public double HelperReading { get; set; }

    public bool IsTesting => TestSecondsLeft > 0;

    /// <summary>Goes up when the focus, the prompts or the task change. So a click that comes too late is noticed.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public int Turn { get; set; }

    // Not saved: after loading there are simply new suggestions.
    [System.Text.Json.Serialization.JsonIgnore]
    public RatingTask? Task { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public List<RatingTask> Suggestions { get; set; } = [];
}
