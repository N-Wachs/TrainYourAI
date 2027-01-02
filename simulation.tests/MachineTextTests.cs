using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Language;
using TrainYourAI.Simulation.Texts;
using TrainYourAI.Simulation.Training;

namespace TrainYourAI.Simulation.Tests;

/// <summary>The texts about machines, the same as in the drafts in ui_drafts/update_1.</summary>
public class MachineTextTests
{
    private readonly Game _game = TestGames.Create();

    [Theory]
    [InlineData(6e6, "6 GB")]
    [InlineData(5.2e6, "5.2 GB")]
    [InlineData(20e9, "20 TB")]
    [InlineData(82.5e9, "82.5 TB")]
    [InlineData(100e9, "100 TB")]
    [InlineData(0, "0 KB")]
    public void MemoryHasNoZerosAtTheEnd(double parameters, string expected) => Assert.Equal(expected, MachineTexts.Memory(parameters));

    [Theory]
    [InlineData(9000, "9,000")]
    [InlineData(100_000, "100K")]
    [InlineData(16e6, "16M")]
    [InlineData(379.5e9, "379.5B")]
    public void ParametersHaveNoZerosAtTheEnd(double parameters, string expected) => Assert.Equal(expected, MachineTexts.Parameters(parameters));

    [Theory]
    [InlineData(250, "$250")]
    [InlineData(12.5, "$12.50")]
    [InlineData(20_000, "$20,000")]
    [InlineData(1_500_000, "$1.5M")]
    public void PricesAreShort(double price, string expected) => Assert.Equal(expected, MachineTexts.Price(price));

    [Fact]
    public void FitMentionsTheRamOnlyWhenItIsNeeded()
    {
        // 10 MB VRAM and 10 MB RAM
        Pc pc = _game.State.Pcs[0];
        Assert.Equal("Needs 5.2 MB. PC 1 has 10 MB VRAM. Fits", MachineTexts.GetFit(_game, 5_200, pc));
        Assert.Equal("Needs 10 MB. PC 1 has 10 MB VRAM. Fits", MachineTexts.GetFit(_game, 10_000, pc));
        Assert.Equal("Needs 18 MB. PC 1 has 10 MB VRAM + 10 MB RAM. Fits, but slower", MachineTexts.GetFit(_game, 18_000, pc));
        Assert.Equal("Needs 21 MB. PC 1 has 10 MB VRAM + 10 MB RAM. Does not fit", MachineTexts.GetFit(_game, 21_000, pc));
    }

    [Fact]
    public void LineShowsMemoryAndEveryJob()
    {
        AiModel model = TestGames.Train(_game, 9000);
        Pc pc = TestGames.AddMachine(_game, 1);
        Assert.Equal("PC 2 - VRAM 37.5 MB, RAM 10 MB - Free", MachineTexts.GetLine(_game, pc));

        Assert.True(_game.StartRsi(model, pc, []));
        Assert.Equal("PC 2 - VRAM 37.5 MB, RAM 10 MB - RSI: General 1", MachineTexts.GetLine(_game, pc));

        _game.StopJob(pc);
        Assert.True(_game.StartTokenSearch(model, pc));
        Assert.Equal("PC 2 - VRAM 37.5 MB, RAM 10 MB - Token search: General 1", MachineTexts.GetLine(_game, pc));

        TestGames.Start(_game, 12_000);
        Assert.Equal("PC 1 - VRAM 10 MB, RAM 10 MB - Training: General 2", MachineTexts.GetLine(_game, _game.State.Pcs[0]));
    }

    [Fact]
    public void LineShowsWhyAMachineDoesNotWork()
    {
        AiModel model = TestGames.Train(_game, 9000);
        Pc pc = TestGames.AddMachine(_game, 1);
        _game.StartRsi(model, pc, []);
        _game.SwitchPc(pc, false);
        Assert.EndsWith("- Switched off, RSI: General 1 waits", MachineTexts.GetLine(_game, pc), StringComparison.Ordinal);
        Assert.Equal("Switched off", MachineTexts.GetStatus(_game, pc));
        Assert.Equal("Waits until it is switched on", MachineTexts.GetRsiProgress(_game, pc));

        _game.StopJob(pc);
        Assert.EndsWith("- Switched off", MachineTexts.GetLine(_game, pc), StringComparison.Ordinal);

        _game.SwitchPc(pc, true);
        _game.State.IsFuseTripped = true;
        Assert.EndsWith("- No power", MachineTexts.GetLine(_game, pc), StringComparison.Ordinal);
    }

    /// <summary>Together the pieces are exactly the text, and only what the player should notice has a kind.</summary>
    [Fact]
    public void StateComesInPieces()
    {
        AiModel model = TestGames.Train(_game, 9000);
        Pc pc = TestGames.AddMachine(_game, 1);
        void Check(params StatePiece[] expected)
        {
            Assert.Equal(expected, MachineTexts.GetStatePieces(_game, pc));
            Assert.Equal(string.Concat(expected.Select(piece => piece.Text)), MachineTexts.GetState(_game, pc));
        }

        Check(new StatePiece("Free", StateKind.Good));
        _game.SwitchPc(pc, false);
        Check(new StatePiece("Switched off", StateKind.Bad));
        _game.SwitchPc(pc, true);
        Assert.True(_game.StartRsi(model, pc, []));
        Check(new StatePiece("RSI: General 1", StateKind.Neutral));
        _game.State.IsFuseTripped = true;
        Check(new StatePiece("No power", StateKind.Bad), new StatePiece(", RSI: General 1 waits", StateKind.Neutral));
        _game.State.IsFuseTripped = false;
        _game.StopJob(pc);

        Tokenizer tokenizer = _game.State.Tokenizers[0];
        _game.State.Pcs.Remove(_game.State.Pcs[0]);
        tokenizer.Tokens = [.. TestGames.Data.DatasetTexts.Values.First().SelectMany(line => line.Split(' ')).Where(word => word.Length > 1).Distinct().Take(200)];
        Assert.True(_game.StartTokenSearch(model, pc));
        while (!_game.IsTokenSearchPaused(tokenizer))
        {
            Thread.Sleep(10);
        }

        Check(new StatePiece("Token search: General 1, ", StateKind.Neutral), new StatePiece("paused, the tokenizer is full", StateKind.Warning));
        pc.Parts.Remove(PartKinds.Case);
        Check(new StatePiece("1 of 8 parts missing", StateKind.Neutral));
    }

    [Fact]
    public void MissingPartsAreCountedForAPcAndNamedForAServer()
    {
        var pc = new Pc();
        Pc server = Pc.CreateServer();
        _game.State.Pcs.AddRange([pc, server]);
        Assert.Equal("8 of 8 parts missing", MachineTexts.GetMissing(_game, pc));
        Assert.Equal("PC 2 - no case yet, order one in the shop", MachineTexts.GetLine(_game, pc));
        pc.Parts[PartKinds.Case] = new PartId(PartKinds.Case, 0, 0);
        Assert.Equal("PC 2 - 7 of 8 parts missing", MachineTexts.GetLine(_game, pc));

        Assert.Equal("Server 1 - Power unit, network unit and GPU module missing", MachineTexts.GetLine(_game, server));
        server.Parts[PartKinds.Psu] = new PartId(PartKinds.Psu, 0, 0, PartForms.Server);
        Assert.Equal("Network unit and GPU module missing", MachineTexts.GetMissing(_game, server));
        server.Bays[0] = new PartId(PartKinds.Gpu, 0, 0, PartForms.Server);
        Assert.Equal("Network unit missing", MachineTexts.GetMissing(_game, server));
        server.Parts[PartKinds.Network] = new PartId(PartKinds.Network, 0, 0, PartForms.Server);
        Assert.Equal("", MachineTexts.GetMissing(_game, server));
    }

    [Fact]
    public void PausedSearchSaysWhy()
    {
        AiModel model = TestGames.Train(_game, 9000);
        Tokenizer tokenizer = _game.State.Tokenizers[0];
        Pc pc = _game.State.Pcs[0];
        // All of them are used in the texts, so none can be replaced.
        tokenizer.Tokens = ["th", "he", "in", "an", "er", "on", "re", "ou", "at", "en"];
        Assert.True(_game.StartTokenSearch(model, pc));
        Assert.True(MachineTexts.IsFull(_game, tokenizer));
        for (int attempt = 0; attempt < 200 && !_game.IsTokenSearchPaused(tokenizer); attempt++)
        {
            Thread.Sleep(10);
        }

        Assert.EndsWith("- Token search: General 1, paused, the tokenizer is full", MachineTexts.GetLine(_game, pc), StringComparison.Ordinal);
    }

    [Fact]
    public void RsiSaysWhatItPractisesOrWaitsFor()
    {
        AiModel model = TestGames.Train(_game, 9000);
        Pc pc = TestGames.AddMachine(_game, 1);
        _game.StartRsi(model, pc, ["spelling"]);
        Assert.Equal("Waits for the next training", MachineTexts.GetRsiProgress(_game, pc));

        TestGames.Start(_game, 9000);
        Assert.Equal("Waits for a model with its focuses", MachineTexts.GetRsiProgress(_game, pc));

        _game.StartRsi(model, pc, ["syllables"]);
        TestGames.Wait(_game, 0.3);
        Assert.Equal("Syllables: waits for answers", MachineTexts.GetRsiProgress(_game, pc));
        _game.CurrentTask!.WrittenTokens = 1e6;
        Assert.Equal("Syllables: reads answers", MachineTexts.GetRsiProgress(_game, pc));
        Assert.Equal("RSI on PC 2", MachineTexts.GetWorkplaces(_game, model));

        _game.SwitchPc(_game.State.Pcs[0], false);
        Assert.Equal("The training is paused", MachineTexts.GetRsiProgress(_game, pc));
    }

    [Fact]
    public void BusyMachinesSayWhatToDo()
    {
        AiModel model = TestGames.Train(_game, 9000);
        Pc pc = _game.State.Pcs[0];
        Assert.Equal("", MachineTexts.GetBusy(_game, pc));
        _game.StartRsi(model, pc, []);
        Assert.Equal("PC 1 is busy: RSI with General 1. Stop the job on the Machines page first.", MachineTexts.GetBusy(_game, pc));
        _game.SwitchPc(pc, false);
        Assert.Equal("PC 1 is switched off. Switch it on in the garage.", MachineTexts.GetBusy(_game, pc));
        _game.State.Pcs.Add(new Pc());
        Assert.Equal("PC 2 is not complete. 8 of 8 parts missing.", MachineTexts.GetBusy(_game, _game.State.Pcs[1]));
    }

    [Fact]
    public void PlacesAndGaragesAreOffered()
    {
        Assert.Equal("From 100K parameters on, for $250", MachineTexts.GetOffer(_game, 1e5, 250));
        _game.State.BestParameters = 1e5;
        Assert.Equal("Available for $250", MachineTexts.GetOffer(_game, 1e5, 250));
        Assert.Equal(["Room for 2 PCs", "Room for 4 PCs", "4 PCs and 1 server rack", "4 PCs and 2 server racks"], TestGames.Data.Balance.Garages.Select(MachineTexts.GetRoom));
    }
}
