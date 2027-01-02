using System.Text.Json;
using System.Text.Json.Serialization;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Language;

namespace TrainYourAI.Simulation.Online;

/// <summary>
/// Something a guest wants to do. Only the host changes the game, so a guest sends this instead. Everything is named by ids and
/// indexes, and a command that only makes sense in a certain situation says which one, because another player can be faster.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "$")]
[JsonDerivedType(typeof(BuyPart), "buy")]
[JsonDerivedType(typeof(BuyDataset), "buyDataset")]
[JsonDerivedType(typeof(BuyFuse), "buyFuse")]
[JsonDerivedType(typeof(BuyCooling), "buyCooling")]
[JsonDerivedType(typeof(BuyPlace), "buyPlace")]
[JsonDerivedType(typeof(BuyGarage), "buyGarage")]
[JsonDerivedType(typeof(Unpack), "unpack")]
[JsonDerivedType(typeof(InstallPart), "install")]
[JsonDerivedType(typeof(RemovePart), "remove")]
[JsonDerivedType(typeof(SellPart), "sell")]
[JsonDerivedType(typeof(SwitchPc), "switch")]
[JsonDerivedType(typeof(ResetFuse), "resetFuse")]
[JsonDerivedType(typeof(StartRsi), "startRsi")]
[JsonDerivedType(typeof(ChangeRsi), "changeRsi")]
[JsonDerivedType(typeof(StartTokenSearch), "startSearch")]
[JsonDerivedType(typeof(StartTokenOptimize), "startOptimize")]
[JsonDerivedType(typeof(StartContract), "startContract")]
[JsonDerivedType(typeof(StopJob), "stopJob")]
[JsonDerivedType(typeof(SetLayerBits), "setBits")]
[JsonDerivedType(typeof(ReleaseModel), "release")]
[JsonDerivedType(typeof(DeleteModel), "deleteModel")]
[JsonDerivedType(typeof(StartTraining), "train")]
[JsonDerivedType(typeof(ChooseFocus), "focus")]
[JsonDerivedType(typeof(SendPrompt), "prompt")]
[JsonDerivedType(typeof(RatePick), "ratePick")]
[JsonDerivedType(typeof(RateOrder), "rateOrder")]
[JsonDerivedType(typeof(RateGoodOrBad), "rateGood")]
[JsonDerivedType(typeof(RateMistake), "rateMistake")]
[JsonDerivedType(typeof(PlaceAnswer), "placeAnswer")]
[JsonDerivedType(typeof(TakeAnswerBack), "takeAnswerBack")]
[JsonDerivedType(typeof(StartTest), "test")]
[JsonDerivedType(typeof(FinishTraining), "finish")]
[JsonDerivedType(typeof(KeepModel), "keep")]
[JsonDerivedType(typeof(DiscardModel), "discard")]
[JsonDerivedType(typeof(CreateTokenizer), "createTokenizer")]
[JsonDerivedType(typeof(CopyTokenizer), "copyTokenizer")]
[JsonDerivedType(typeof(DeleteTokenizer), "deleteTokenizer")]
[JsonDerivedType(typeof(ToggleDataset), "toggleDataset")]
[JsonDerivedType(typeof(DeleteToken), "deleteToken")]
[JsonDerivedType(typeof(OpenPage), "openPage")]
[JsonDerivedType(typeof(ShowNewText), "newText")]
[JsonDerivedType(typeof(CancelToken), "cancelToken")]
[JsonDerivedType(typeof(ClickPlace), "clickPlace")]
[JsonDerivedType(typeof(ChoosePair), "choosePair")]
[JsonDerivedType(typeof(ChooseWord), "chooseWord")]
public abstract record GameCommand
{
    private static readonly JsonSerializerOptions Options = new()
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        MaxDepth = 16,
    };

    public byte[] Write() => JsonSerializer.SerializeToUtf8Bytes(this, Options);

    /// <summary>Null if somebody has sent something that is no command.</summary>
    public static GameCommand? Read(ReadOnlySpan<byte> bytes)
    {
        try
        {
            return JsonSerializer.Deserialize<GameCommand>(bytes, Options);
        }
        catch (Exception error) when (error is JsonException or NotSupportedException)
        {
            return null;
        }
    }
}

// ---------- shop and garage ----------

public sealed record BuyPart(PartId Part) : GameCommand;

public sealed record BuyDataset(string Id) : GameCommand;

/// <param name="Level">The level before, so two clicks do not buy two levels.</param>
public sealed record BuyFuse(int Level) : GameCommand;

public sealed record BuyCooling(int Level) : GameCommand;

/// <param name="Machines">How many machines there were before.</param>
public sealed record BuyPlace(int Machines) : GameCommand;

public sealed record BuyGarage(int Level) : GameCommand;

public sealed record Unpack : GameCommand;

/// <param name="Slot">Slot or bay, -1 if the host shall choose one.</param>
/// <param name="Old">What the player saw in this place.</param>
public sealed record InstallPart(int Pc, PartId Part, int Slot, PartId? Old) : GameCommand;

public sealed record RemovePart(int Pc, int Slot, PartId Part) : GameCommand;

public sealed record SellPart(PartId Part) : GameCommand;

public sealed record SwitchPc(int Pc, bool IsOn) : GameCommand;

public sealed record ResetFuse : GameCommand;

// ---------- jobs, models and market ----------

public sealed record StartRsi(int Model, int Pc, List<string> Focuses, int TestEvery, double TargetIndex) : GameCommand;

/// <summary>Only what the player has changed, null for everything else. So two players do not undo the changes of each other.</summary>
public sealed record ChangeRsi(int Pc, int Model, List<string>? Focuses, int? TestEvery, double? TargetIndex) : GameCommand;

public sealed record StartTokenSearch(int Model, int Pc) : GameCommand;

public sealed record StartTokenOptimize(int Pc) : GameCommand;

public sealed record StartContract(int Contract, int Pc) : GameCommand;

/// <param name="Type">The job the player saw. Another one that was started meanwhile goes on.</param>
public sealed record StopJob(int Pc, MachineJobType Type, int? Model, int? Contract) : GameCommand;

public sealed record SetLayerBits(int Model, int Layer, int Bits) : GameCommand;

public sealed record ReleaseModel(int Model) : GameCommand;

public sealed record DeleteModel(int Model) : GameCommand;

// ---------- training ----------

public sealed record StartTraining(double Parameters, Dictionary<string, double> Mix, int Tokenizer, int Pc) : GameCommand;

/// <summary>Belongs to one turn of a training. The first click of all players counts, the others come too late.</summary>
public abstract record TurnCommand(int Run, int Turn) : GameCommand;

public sealed record ChooseFocus(int Run, int Turn, string Focus) : TurnCommand(Run, Turn);

public sealed record SendPrompt(int Run, int Turn, int Index) : TurnCommand(Run, Turn);

public sealed record RatePick(int Run, int Turn, int Index) : TurnCommand(Run, Turn);

public sealed record RateOrder(int Run, int Turn, List<int> Order) : TurnCommand(Run, Turn);

public sealed record RateGoodOrBad(int Run, int Turn, bool IsGood) : TurnCommand(Run, Turn);

public sealed record RateMistake(int Run, int Turn, int Word) : TurnCommand(Run, Turn);

/// <param name="Placed">How many answers had a place before.</param>
public sealed record PlaceAnswer(int Run, int Turn, int Index, int Placed) : TurnCommand(Run, Turn);

public sealed record TakeAnswerBack(int Run, int Turn, int Placed) : TurnCommand(Run, Turn);

public sealed record StartTest(int Run) : GameCommand;

public sealed record FinishTraining(int Run) : GameCommand;

public sealed record KeepModel(int Model) : GameCommand;

public sealed record DiscardModel(int Model) : GameCommand;

// ---------- tokenizers ----------

public sealed record CreateTokenizer : GameCommand;

public sealed record CopyTokenizer(int Tokenizer) : GameCommand;

public sealed record DeleteTokenizer(int Tokenizer) : GameCommand;

/// <param name="IsUsed">What the player wants, so two clicks do not cancel each other out.</param>
public sealed record ToggleDataset(int Tokenizer, string Dataset, bool IsUsed) : GameCommand;

public sealed record DeleteToken(int Tokenizer, string Token) : GameCommand;

/// <summary>From now on the player looks at the text of this tokenizer.</summary>
public sealed record OpenPage(int Tokenizer) : GameCommand;

/// <param name="Text">Number of the text the player wants to replace.</param>
public sealed record ShowNewText(int Tokenizer, int Text) : GameCommand;

public sealed record CancelToken(int Tokenizer, string Target) : GameCommand;

/// <param name="Target">What the player was searching for.</param>
/// <param name="IsHit">False for a wrong place, that only ends the combo.</param>
public sealed record ClickPlace(int Tokenizer, TokenPlace Place, string Target, bool IsHit) : GameCommand;

/// <param name="IsPhrase">Two words instead of two tokens in one word.</param>
public sealed record ChoosePair(int Tokenizer, TokenPlace Place, string First, string Second, bool IsPhrase) : GameCommand;

public sealed record ChooseWord(int Tokenizer, int Index, string Word) : GameCommand;
