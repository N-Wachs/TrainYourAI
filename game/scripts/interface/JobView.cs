using Godot;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Language;
using TrainYourAI.Simulation.Texts;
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

    private Tokenizer FindTokenizer() =>
        _pc.Job.Type == MachineJobType.TokenOptimize
            ? Game.GetOptimizeTokenizer(_pc) ?? Game.State.Tokenizers[0]
            : Game.GetSearchTokenizer(_pc) ?? Game.State.Tokenizers.Find(tokenizer => tokenizer.Id == _pc.Job.TokenizerId) ?? Game.State.Tokenizers[0];

    private string GetKey() => _pc.Job.Type switch
    {
        MachineJobType.Training => $"{MachineTexts.GetRunName(Game)} {Game.IsRunning(_pc)}",
        MachineJobType.TokenSearch => $"search {MachineTexts.GetSearchPause(Game)} {FindTokenizer().Id} {Game.IsRunning(_pc)}",
        MachineJobType.TokenOptimize => $"opt {MachineTexts.GetOptimizePause(Game)} {FindTokenizer().Id} {Game.IsRunning(_pc)}",
        MachineJobType.Contract => $"contract {_pc.Job.ContractId} {Game.IsRunning(_pc)}",
        _ => $"{Game.IsRunning(_pc)}",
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

        if (_pc.Job.Type == MachineJobType.Training)
        {
            BuildTraining(section, y);
        }
        else if (_pc.Job.Type == MachineJobType.TokenOptimize)
        {
            BuildOptimize(section, y, FindTokenizer());
        }
        else if (Game.GetJobModel(_pc) is { } model)
        {
            if (_pc.Job.Type == MachineJobType.Contract)
            {
                BuildContract(section, y, model);
                return;
            }

            if (_pc.Job.Type == MachineJobType.Rsi)
            {
                Ui.AddText(section, model.Name, 0, y + 4, _width, 21, null, 600);
                float left = Ui.Measure(model.Name, 21, 600) + 14;
                Ui.AddText(section, $"{MachineTexts.Parameters(model.Parameters)} parameters", left, y + 7, _width - left, 19, UiStyle.SoftText);
                BuildRsi(section, y + 44, model);
            }
            else
            {
                y = BuildModel(section, y, model.Name, $"{MachineTexts.Parameters(model.Parameters)} parameters", model.Parameters);
                BuildSearch(section, y, model, FindTokenizer());
            }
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
