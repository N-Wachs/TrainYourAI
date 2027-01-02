using Godot;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Language;
using TrainYourAI.Simulation.Texts;
using Rules = TrainYourAI.Simulation.Game;

namespace TrainYourAI.Game;

/// <summary>One machine in the list: memory, watts, status and its job.</summary>
public partial class MachineCard : UiButton
{
    private const float Side = 20;

    private readonly Rules _game;
    private readonly Pc _pc;
    private readonly List<Panel> _empty = [];

    private Label _title = null!;
    private Label _now = null!;
    private Label? _token;
    private UiBar? _bar;

    public MachineCard(Rules game, Pc pc, float width, float height, Action choose) : base("", choose, ButtonLook.Card)
    {
        _game = game;
        _pc = pc;
        Radius = 16;
        Size = new Vector2(width, height);
    }

    public override void _Ready()
    {
        base._Ready();
        if (!_pc.IsComplete)
        {
            // Only an edge, because there is nothing that works yet. Inside of the edge of a chosen card there is a bit less space.
            _empty.Add(Ui.AddPanel(this, 0, 0, Size.X, Size.Y, UiStyle.Background, 16, UiStyle.Line));
            _empty.Add(Ui.AddPanel(this, 3, 3, Size.X - 6, Size.Y - 6, UiStyle.Background, 13));
        }

        BuildHead();
        BuildJob();
    }

    /// <summary>Everything that needs a new card when it changes. Dynamic progress, tokenizer rotation and last tokens update in Refresh so progress bars stay independent.</summary>
    public static string GetKey(Rules game, Pc pc) => string.Join(' ',
        MachineTexts.GetStatus(game, pc), pc.Job.Type, pc.Job.ModelId, pc.Job.ContractId, GetPause(game, pc), game.GetVram([pc]), game.GetRam([pc]),
        MachineTexts.GetMissing(game, pc), string.Join(',', pc.Bays.Select(module => $"{module?.Kind}{module?.Brand}")));

    public void Refresh(bool isChosen)
    {
        SetSelected(isChosen);
        for (int index = 0; index < _empty.Count; index++)
        {
            _empty[index].Visible = isChosen == (index == 1);
        }

        bool isPaused = GetPause(_game, _pc) != null;
        Ui.Show(_title, GetTitle());
        Ui.Show(_now, GetProgress());
        if (_token != null)
        {
            bool showToken = _pc.Job.LastToken != null && !isPaused && _game.IsRunning(_pc) && _game.GetJobProblem(_pc) == null;
            _token.Visible = showToken;
            if (showToken)
            {
                Ui.Show(_token, _pc.Job.LastToken!);
                _token.Position = new Vector2(Side + Ui.Measure(_now.Text, 17) + 6, _token.Position.Y);
                _token.Size = new Vector2(Size.X - Side - _token.Position.X, _token.Size.Y);
            }
        }

        if (_bar != null)
        {
            _bar.Value = !_game.IsRunning(_pc) || isPaused ? 0 : MachineLook.GetJobShare(_game, _pc);
        }
    }

    private void BuildHead()
    {
        bool isOff = _pc.IsComplete && !_game.IsRunning(_pc);
        float badge = Size.X - Side - MachineLook.GetBadgeWidth(_game, _pc);
        Ui.AddDisplay(this, _game.GetMachineName(_pc), Side, 14, badge - Side - 8, 23, isOff ? UiStyle.SoftText : null);
        MachineLook.AddBadge(this, _game, _pc, badge, 16);
        if (!_pc.IsComplete)
        {
            return;
        }

        float x = AddMemory("VRAM", _game.GetVram([_pc]), Side);
        AddMemory("RAM", _game.GetRam([_pc]), x + 16);
        Ui.AddText(this, Ui.Watts(_game.IsRunning(_pc) ? _game.GetPcWatts(_pc) : 0), Size.X - Side - 100, 47, 100, 17, UiStyle.SoftText, 400, HorizontalAlignment.Right);
    }

    private float AddMemory(string name, double memory, float x)
    {
        float width = Ui.Measure(name, 17) + 6;
        Ui.AddText(this, name, x, 47, width, 17, UiStyle.SoftText);
        string text = MachineTexts.Memory(memory);
        float textWidth = Ui.Measure(text, 17, 600) + 2;
        Ui.AddText(this, text, x + width, 47, textWidth, 17, null, 600);
        return x + width + textWidth;
    }

    private void BuildJob()
    {
        if (_pc.IsServer)
        {
            AddChild(new RackPicture(_pc, _game.IsRunning(_pc)) { Position = new Vector2(Side, 87), Size = new Vector2(Size.X - 2 * Side, 172) });
        }

        bool hasBar = _pc.IsComplete && _pc.Job.Type != MachineJobType.Free;
        float nowY = Size.Y - (hasBar ? 60 : 42);
        Color color = _pc.IsComplete && !_game.IsRunning(_pc) ? UiStyle.SoftText : UiStyle.Text;
        string title = GetTitle();
        float width = Size.X - 2 * Side;
        if (_pc.IsServer && Ui.Measure(title, 19, 600) > width)
        {
            _title = Ui.AddParagraph(this, title, Side, nowY - 54, width, 19, color, 600);
        }
        else
        {
            _title = Ui.AddText(this, title, Side, nowY - 28, width, 19, color, 600);
        }

        _now = Ui.AddText(this, "", Side, nowY, width, 17, UiStyle.SoftText);
        if (_pc.Job.Type is MachineJobType.TokenSearch or MachineJobType.TokenOptimize)
        {
            _token = Ui.AddText(this, "", Side, nowY + 1, 100, 16, null, 600);
            _token.AddThemeFontOverride("font", UiStyle.CodeFont);
            _token.Visible = false;
        }

        if (hasBar)
        {
            _bar = Ui.AddBar(this, Side, Size.Y - 28, width, 10, MachineLook.GetJobColor(_pc.Job.Type));
            _bar.IsTimer = _pc.Job.Type != MachineJobType.Training;
        }
    }

    private string GetTitle()
    {
        if (!_pc.IsComplete)
        {
            return MachineTexts.GetMissing(_game, _pc);
        }

        return _pc.Job.Type switch
        {
            MachineJobType.Free => "No job",
            MachineJobType.Training => $"{MachineTexts.GetRunName(_game)}, {MachineTexts.Parameters(_game.State.Run?.Parameters ?? 0)} parameters",
            // While it is off the badge does not say which job it has.
            MachineJobType.Rsi => _game.IsRunning(_pc) ? _game.GetJobModel(_pc)?.Name ?? "" : MachineTexts.GetJob(_game, _pc),
            MachineJobType.TokenSearch => _game.IsRunning(_pc) ? GetTokenizerName(_game, _pc) : $"{MachineTexts.GetJobName(_pc)}: {GetTokenizerName(_game, _pc)}",
            MachineJobType.TokenOptimize => _game.IsRunning(_pc) ? $"All tokenizers ({GetTokenizerName(_game, _pc)})" : $"{MachineTexts.GetJobName(_pc)}: {GetTokenizerName(_game, _pc)}",
            MachineJobType.Contract => $"{_pc.Job.ContractCompany} - {_game.GetJobModel(_pc)?.Name ?? ""}",
            _ => throw MachineLook.CreateUnknownJob(_pc.Job.Type),
        };
    }

    private static string GetTokenizerName(Rules game, Pc pc) => pc.Job.Type switch
    {
        MachineJobType.Free or MachineJobType.Training or MachineJobType.Rsi or MachineJobType.Contract => "",
        MachineJobType.TokenSearch => game.GetSearchTokenizer(pc)?.Name
            ?? (game.State.Tokenizers.Count == 1 ? game.State.Tokenizers[0].Name : "All tokenizers"),
        MachineJobType.TokenOptimize => game.GetOptimizeTokenizer(pc)?.Name ?? "All tokenizers",
        _ => throw MachineLook.CreateUnknownJob(pc.Job.Type),
    };

    private string GetProgress()
    {
        if (!_pc.IsComplete)
        {
            return _pc.IsServer ? "Push the modules into the rack" : "Install the parts in the garage";
        }

        if (_pc.Job.Type == MachineJobType.Free)
        {
            return _game.State.IsFuseTripped ? "Flip the switch at the fuse box"
                : !_pc.IsOn ? "Switch it on in the garage"
                : _game.State.Models.Count > 0 ? "Click to give it one" : "Ready for a training";
        }

        if (!_game.IsRunning(_pc))
        {
            return MachineTexts.GetWaiting(_game);
        }

        if (_pc.Job.Type == MachineJobType.Rsi)
        {
            return MachineTexts.GetRsiProgress(_game, _pc);
        }

        if (GetPause(_game, _pc) is { } pause)
        {
            return $"Paused, {pause}";
        }

        if (_game.GetJobProblem(_pc) is { } problem)
        {
            return problem;
        }

        switch (_pc.Job.Type)
        {
            case MachineJobType.Training:
                return _game.State.Run is not { } run ? ""
                    : $"{MachineTexts.Count(run.RatingCount, "rating")}, {(run.LastTest is { } test ? $"AI Index {Ui.Number(test.Index)}" : "not tested yet")}";
            case MachineJobType.Contract:
                double left = Math.Max(0, _pc.Job.ContractDuration - _pc.Job.ContractElapsed);
                return $"{MachineTexts.Duration(left)} left - {MachineTexts.Price(_pc.Job.ContractPayout)}";
            case MachineJobType.TokenOptimize:
                return _pc.Job.LastToken == null ? "Scanning tokenizers..." : FormattableString.Invariant($"{_pc.Job.Found:N0} swapped, last");
            case MachineJobType.TokenSearch:
                return _pc.Job.LastToken == null ? "Nothing found yet" : FormattableString.Invariant($"{_pc.Job.Found:N0} found, last");
            default:
                // A free machine and RSI already have their text from above.
                throw MachineLook.CreateUnknownJob(_pc.Job.Type);
        }
    }

    private static string? GetPause(Rules game, Pc pc) => pc.Job.Type switch
    {
        MachineJobType.TokenSearch => MachineTexts.GetSearchPause(game),
        MachineJobType.TokenOptimize => MachineTexts.GetOptimizePause(game),
        _ => null,
    };
}
