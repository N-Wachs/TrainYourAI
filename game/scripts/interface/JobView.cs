using Godot;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Texts;
using TrainYourAI.Simulation.Training;
using Rules = TrainYourAI.Simulation.Game;

namespace TrainYourAI.Game;

/// <summary>The running job of a machine with its live values, and the buttons to stop or change it.</summary>
public partial class JobView : Control
{
    private const float Space = 10;
    private const float ButtonY = 694;
    private const float ButtonHeight = 56;

    private readonly PcInterface _host;
    private readonly Pc _pc;
    private readonly float _width;
    private readonly Section _content;

    public JobView(PcInterface host, Pc pc, float width)
    {
        _host = host;
        _pc = pc;
        _width = width;
        MouseFilter = MouseFilterEnum.Ignore;
        _content = new Section(GetKey, Build);
        AddChild(_content);
    }

    private Rules Game => _host.Game;

    private float FactWidth => (_width - 2 * Space) / 3;

    public void Refresh() => _content.Refresh();

    private string GetKey() => _pc.Job.Type switch
    {
        MachineJobType.Training => $"{MachineTexts.GetRunName(Game)} {Game.IsRunning(_pc)}",
        MachineJobType.Rsi => $"{Game.IsRunning(_pc)}",
        MachineJobType.TokenSearch => $"search {MachineTexts.GetSearchPause(Game)} {FindSearchTokenizer().Id} {Game.IsRunning(_pc)}",
        MachineJobType.TokenOptimize => $"opt {MachineTexts.GetOptimizePause(Game)} {FindOptimizeTokenizer().Id} {Game.IsRunning(_pc)}",
        MachineJobType.Contract => $"contract {_pc.Job.ContractId} {Game.IsRunning(_pc)}",

        // The page replaces this view as soon as the job has ended.
        MachineJobType.Free => "",
        _ => throw MachineLook.CreateUnknownJob(_pc.Job.Type),
    };

    private void Build(Section section)
    {
        float y = 57;
        if (!Game.IsRunning(_pc))
        {
            string what = _pc.Job.Type == MachineJobType.Training ? "training" : "job";
            string text = Game.State.IsFuseTripped ? $"No power. The {what} continues as soon as you flip the switch at the fuse box."
                : $"Switched off. The {what} continues as soon as you switch {Game.GetMachineName(_pc)} on in the garage.";
            Ui.AddText(section, text, 0, y + 3, _width, 17, UiStyle.Gold);
            y += 33;
        }

        switch (_pc.Job.Type)
        {
            case MachineJobType.Free:
                break;
            case MachineJobType.Training:
                BuildTraining(section, y);
                break;
            case MachineJobType.Rsi:
                BuildWithModel(section, y, BuildRsi);
                break;
            case MachineJobType.TokenSearch:
                BuildWithModel(section, y, BuildSearch);
                break;
            case MachineJobType.TokenOptimize:
                BuildOptimize(section, y);
                break;
            case MachineJobType.Contract:
                BuildWithModel(section, y, BuildContract);
                break;
            default:
                throw MachineLook.CreateUnknownJob(_pc.Job.Type);
        }
    }

    /// <summary>A job ends when its model is gone. Until then there is nothing to show.</summary>
    private void BuildWithModel(Section section, float y, Action<Section, float, AiModel> buildJob)
    {
        if (Game.GetJobModel(_pc) is { } model)
        {
            buildJob(section, y, model);
        }
    }

    /// <summary>Which model works here and whether it fits.</summary>
    private float BuildModel(Section section, float y, string name, string about, double parameters)
    {
        Ui.AddText(section, name, 0, y + 4, _width, 21, null, 600);
        float left = Ui.Measure(name, 21, 600) + 14;
        Ui.AddText(section, about, left, y + 7, _width - left, 19, UiStyle.SoftText);
        Label fit = MachineLook.AddFit(section, 0, y + 42, _width);
        section.Track(() => MachineLook.ShowFit(fit, Game, parameters, _pc));
        return y + 80;
    }
}
