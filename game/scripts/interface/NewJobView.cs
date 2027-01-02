using Godot;
using TrainYourAI.Simulation.Hardware;
using Rules = TrainYourAI.Simulation.Game;

namespace TrainYourAI.Game;

/// <summary>Gives a free machine a job: RSI, model token search, CPU token optimizer, or company hosting contract.</summary>
public partial class NewJobView : Control
{
    public const string AccuracyTip = "How often it chooses the best of three answers. Guessing would be 33 %.";
    public const string QualityTip = "How good the found tokens are and how often an attempt finds one. Your biggest model reaches 80 %; smaller models find rarer, weaker tokens.";

    private const float ButtonY = 696;
    private const float WarningY = 664;

    private readonly PcInterface _host;
    private readonly Pc _pc;
    private readonly JobChoice _choice;
    private readonly float _width;
    private readonly Section _content;
    private RsiGoalChoice? _goals;

    public NewJobView(PcInterface host, Pc pc, JobChoice choice, float width)
    {
        _host = host;
        _pc = pc;
        _choice = choice;
        _width = width;
        MouseFilter = MouseFilterEnum.Ignore;
        _content = new Section(GetKey, Build);
        AddChild(_content);
    }

    private Rules Game => _host.Game;

    private MachineJobType SelectedType => _choice.Type ?? MachineJobType.TokenOptimize;

    public void Refresh()
    {
        if (_choice.Type == null)
        {
            _choice.Type = Game.State.Models.Count == 0
                ? MachineJobType.TokenOptimize
                : Game.RsiMachine == null
                    ? MachineJobType.Rsi
                    : Game.AreContractsUnlocked && Game.State.Contracts.Count > 0 && !_pc.IsServer
                        ? MachineJobType.Contract
                        : MachineJobType.TokenOptimize;
        }

        _content.Refresh();
    }

    private string GetKey() => string.Join(' ',
        SelectedType,
        PickQualityModel()?.Id,
        PickSpeedModel()?.Id,
        string.Join(',', Game.State.Contracts.Select(contract => contract.Id)),
        Game.State.Tokenizers.Count,
        Game.AreContractsUnlocked,
        MachineLook.GetKnownKinds(Game, []).Count);

    private void Build(Section section)
    {
        _goals = null;
        float y = BuildTabs(section);
        switch (SelectedType)
        {
            case MachineJobType.Rsi:
                BuildModelJob(section, y, BuildRsi, "Start RSI", model => Game.GetRsiProblem(model, _pc));
                break;
            case MachineJobType.TokenSearch:
                BuildModelJob(section, y, BuildSearch, "Start token search", GetSearchProblem);
                break;
            case MachineJobType.TokenOptimize:
                BuildOptimize(section, y);
                break;
            case MachineJobType.Contract:
                BuildContract(section, y);
                break;
            default:
                throw MachineLook.CreateUnknownJob(SelectedType);
        }
    }

    private float BuildTabs(Section section)
    {
        Panel bar = Ui.AddPanel(section, 0, 56, _width, 44, UiStyle.Field, 12, UiStyle.Line);
        (MachineJobType Type, string Name)[] tabs =
        [
            (MachineJobType.Rsi, "RSI"),
            (MachineJobType.TokenSearch, "Token search"),
            (MachineJobType.TokenOptimize, "Optimize"),
            (MachineJobType.Contract, "Contract"),
        ];
        const float pad = 4;
        const float gap = 5;
        float tabWidth = (_width - 2 * pad - (tabs.Length - 1) * gap) / tabs.Length;
        for (int index = 0; index < tabs.Length; index++)
        {
            (MachineJobType type, string name) = tabs[index];
            UiButton button = Ui.AddButton(bar, name, pad + index * (tabWidth + gap), pad, tabWidth, 36, () => _choice.Type = type, ButtonLook.Quiet, 16, place: JobChoice.GetPlaceName(type));
            button.AccentColor = MachineLook.GetJobColor(type);
            button.SetSelected(SelectedType == type);
            if (type == MachineJobType.Contract && !Game.AreContractsUnlocked)
            {
                Ui.SetTip(button, "Company hosting contracts unlock once you move into Garage 2.");
            }
        }

        string desc = SelectedType switch
        {
            MachineJobType.Rsi => "A finished model rates answers for your active training.",
            MachineJobType.TokenSearch => "A finished model uses VRAM to find new tokens quickly.",
            MachineJobType.TokenOptimize => "Passively replaces rare tokens with better ones across all tokenizers.",
            MachineJobType.Contract => "Host a published model for 5-10 min. Needs enough memory and tok/s.",
            _ => throw MachineLook.CreateUnknownJob(SelectedType),
        };
        Ui.AddText(section, desc, 0, 108, _width, 16, UiStyle.SoftText);
        return 140;
    }

    // ---------- start ----------

    private string GetWarning()
    {
        if (Game.RunningPcs.Count > 1)
        {
            return "";
        }

        string only = Game.State.Pcs.Count == 1 ? "is your only machine" : "is the only machine that runs";
        return $"{Game.GetMachineName(_pc)} {only}. While it has this job, you cannot train on it.";
    }

    private void Start()
    {
        // The number in the field counts even without Enter.
        _goals?.Commit();

        // Another player could have been faster, the job of this machine must not be replaced.
        bool isStarted = Game.IsFree(_pc) && SelectedType switch
        {
            MachineJobType.TokenOptimize => Game.StartTokenOptimize(_pc),
            MachineJobType.Contract => ChosenContract != null && Game.StartContract(ChosenContract, _pc),
            MachineJobType.Rsi => ChosenModel != null && Game.StartRsi(ChosenModel, _pc, _choice.FocusIds, _choice.TestEvery, _choice.TargetIndex),
            MachineJobType.TokenSearch => ChosenModel != null && Game.StartTokenSearch(ChosenModel, _pc),
            _ => throw MachineLook.CreateUnknownJob(SelectedType),
        };
        if (!isStarted)
        {
            _host.PlaySound("denied");
        }
    }
}
