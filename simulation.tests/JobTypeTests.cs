using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Texts;
using TrainYourAI.Simulation.Training;

namespace TrainYourAI.Simulation.Tests;

/// <summary>Every rule and every text knows every job. Whoever adds a job sees here what was forgotten.</summary>
public class JobTypeTests
{
    private readonly Game _game = TestGames.Create();
    private readonly AiModel _model;
    private readonly Pc _pc;

    public JobTypeTests()
    {
        _model = TestGames.Train(_game, 9000);
        _model.WasReleased = true;
        _pc = TestGames.AddMachine(_game, 1);
    }

    public static IEnumerable<object[]> Types => Enum.GetValues<MachineJobType>().Select(type => new object[] { type });

    [Theory]
    [MemberData(nameof(Types))]
    public void EveryJobHasItsTexts(MachineJobType type)
    {
        Start(type);
        bool isFree = type == MachineJobType.Free;
        string name = MachineTexts.GetJobName(_pc);
        Assert.NotEmpty(name);
        Assert.Equal(Enum.GetValues<MachineJobType>().Length, Enum.GetValues<MachineJobType>().Select(GetName).Distinct().Count());
        Assert.Equal(name, MachineTexts.GetStatus(_game, _pc));
        Assert.StartsWith(isFree ? name : $"{name}: ", MachineTexts.GetJob(_game, _pc), StringComparison.Ordinal);
        Assert.StartsWith(MachineTexts.GetJob(_game, _pc), MachineTexts.GetState(_game, _pc), StringComparison.Ordinal);
        Assert.EndsWith(MachineTexts.GetState(_game, _pc), MachineTexts.GetLine(_game, _pc), StringComparison.Ordinal);
        Assert.Equal(isFree, MachineTexts.GetBusy(_game, _pc).Length == 0);
        Assert.Null(MachineTexts.GetPause(_game, _pc));
        Assert.Equal(_pc.Job.ModelId == null ? "" : type switch
        {
            MachineJobType.Rsi => "RSI on PC 2",
            MachineJobType.TokenSearch => "Token search on PC 2",
            MachineJobType.Contract => "Hosting on PC 2",
            _ => "?",
        }, MachineTexts.GetWorkplaces(_game, _model));
    }

    [Theory]
    [MemberData(nameof(Types))]
    public void EveryJobHasItsRules(MachineJobType type)
    {
        Start(type);
        Assert.Equal(type == MachineJobType.Rsi ? "Waits for the next training" : null, _game.GetJobProblem(_pc));

        // Another job is only possible on a free machine.
        string? problem = _game.GetContractProblem(_game.State.Contracts[0], _pc);
        Assert.Equal(type switch
        {
            MachineJobType.Free => null,
            MachineJobType.Training => "PC 2 is busy with the training",
            MachineJobType.Rsi => "PC 2 is busy with RSI",
            MachineJobType.TokenSearch => "PC 2 is busy with a token search",
            MachineJobType.TokenOptimize => "PC 2 is busy with CPU token optimization",
            MachineJobType.Contract => "PC 2 is busy with a hosting contract",
            _ => "?",
        }, problem);

        _game.Step(0.1);
        Assert.Equal(type, _pc.Job.Type);
        _game.StopJob(_pc);
        Assert.Equal(type == MachineJobType.Training ? type : MachineJobType.Free, _pc.Job.Type);
    }

    /// <summary>It must never count as another job.</summary>
    [Fact]
    public void AnUnknownJobIsNoticed()
    {
        _pc.Job = new MachineJob { Type = (MachineJobType)99, ModelId = _model.Id };
        Action[] calls =
        [
            () => _game.GetJobProblem(_pc),
            () => _game.StopJob(_pc),
            () => _game.GetStartProblem(9000, TestGames.FirstMix(_game), _pc),
            () => MachineTexts.GetJobName(_pc),
            () => MachineTexts.GetJob(_game, _pc),
            () => MachineTexts.GetState(_game, _pc),
            () => MachineTexts.GetBusy(_game, _pc),
            () => MachineTexts.GetPause(_game, _pc),
            () => MachineTexts.GetWorkplaces(_game, _model),
        ];
        Assert.All(calls, call => Assert.Throws<ArgumentOutOfRangeException>(call));
    }

    /// <summary>A save game of a newer version can still be played, only the job is gone.</summary>
    [Fact]
    public void AnUnknownJobInASaveGameEnds()
    {
        _pc.Job = new MachineJob { Type = (MachineJobType)99 };
        Assert.Equal(MachineJobType.Free, Game.Load(TestGames.Data, _game.Save()).State.Pcs[1].Job.Type);
    }

    private static string GetName(MachineJobType type) => MachineTexts.GetJobName(new Pc { Job = new MachineJob { Type = type } });

    private void Start(MachineJobType type)
    {
        _game.State.GarageLevel = Game.ContractUnlockGarage;
        HostingContract[] contracts = [.. Enumerable.Range(1, 2).Select(number => new HostingContract
        {
            Id = 1000 + number,
            Company = "Vektor Logistics",
            ModelId = _model.Id,
            MinTokensPerSecond = 1,
            Duration = 300,
            Payout = 100,
            ExpiresIn = 300,
        })];
        _game.State.Contracts.AddRange(contracts);
        Assert.True(type switch
        {
            MachineJobType.Free => true,
            MachineJobType.Training => _game.StartTraining(9000, TestGames.FirstMix(_game), _game.State.Tokenizers[0], _pc),
            MachineJobType.Rsi => _game.StartRsi(_model, _pc, []),
            MachineJobType.TokenSearch => _game.StartTokenSearch(_model, _pc),
            MachineJobType.TokenOptimize => _game.StartTokenOptimize(_pc),
            MachineJobType.Contract => _game.StartContract(contracts[1], _pc),
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "no test for this job"),
        });
        Assert.Equal(type, _pc.Job.Type);
    }
}
