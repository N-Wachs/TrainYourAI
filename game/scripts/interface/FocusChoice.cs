using Godot;
using TrainYourAI.Simulation.Data;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Texts;
using Rules = TrainYourAI.Simulation.Game;

namespace TrainYourAI.Game;

/// <summary>What RSI may practise: chosen by dataset/model kind (or all of them).</summary>
public partial class FocusChoice : Section
{
    private const float PillHeight = 34;

    private readonly PcInterface _host;
    private readonly float _width;
    private readonly Func<IReadOnlyList<string>> _getChosen;
    private readonly Func<List<string>, bool> _choose;
    private readonly bool _isLocked;

    /// <param name="getChosen">The chosen focus ids, empty for all.</param>
    /// <param name="choose">Called with the new choice, returns false if it is not possible.</param>
    /// <param name="isLocked">Only shows the choice.</param>
    public FocusChoice(PcInterface host, float width, Func<IReadOnlyList<string>> getChosen, Func<List<string>, bool> choose, bool isLocked = false)
        : base(() => GetKey(host.Game, getChosen()), section => ((FocusChoice)section).Build())
    {
        _host = host;
        _width = width;
        _getChosen = getChosen;
        _choose = choose;
        _isLocked = isLocked;
    }

    /// <summary>The used height, known after the first refresh.</summary>
    public float Height { get; private set; }

    private Rules Game => _host.Game;

    private static string GetKey(Rules game, IReadOnlyList<string> chosen) =>
        $"{string.Join(',', chosen)} {game.State.Run?.Kind} {game.State.Run?.Parameters} {string.Join(',', MachineLook.GetKnownKinds(game, chosen).Select(kind => kind.Id))}";

    private void Build()
    {
        IReadOnlyList<string> chosen = _getChosen();
        bool isAll = chosen.Count == 0;
        BuildHead(chosen, isAll);

        HashSet<string>? owned = Game.State.Run is { } run ? [.. Game.GetFocuses(run).Select(focus => focus.Id)] : null;
        string runName = MachineTexts.GetRunName(Game);
        var pills = new List<Control>();
        bool hasSkipped = false;

        foreach (ModelKind kind in MachineLook.GetKnownKinds(Game, chosen))
        {
            List<Focus> focuses = MachineLook.GetFocuses(Game, kind);
            bool isOn = focuses.Count > 0 && focuses.TrueForAll(focus => chosen.Contains(focus.Id));
            bool isSkipped = owned != null && !focuses.Exists(focus => owned.Contains(focus.Id));
            hasSkipped |= isSkipped;

            float nameWidth = Ui.Measure(kind.Name, 16, isOn ? 600 : 400) + 4;
            float pillWidth = 14 + 10 + 8 + nameWidth + 14;
            Color kindColor = UiStyle.GetKindColor(kind.Id);
            UiButton pill = Ui.AddButton(this, "", 0, 0, pillWidth, PillHeight, () => ToggleKind(focuses), ButtonLook.FieldCard, 16, radius: 10);
            pill.Disabled = _isLocked;
            pill.AccentColor = kindColor;
            pill.SetSelected(isOn);
            if (isSkipped)
            {
                pill.Modulate = new Color(1, 1, 1, 0.48f);
            }
            else if (isAll)
            {
                pill.Modulate = new Color(1, 1, 1, 0.92f);
            }

            Ui.AddDot(pill, 12, 12, 10, kindColor);
            Ui.AddText(pill, kind.Name, 30, 6, nameWidth, 16, isOn ? UiStyle.Text : isAll ? UiStyle.Text : UiStyle.SoftText, isOn ? 600 : 400);
            Ui.SetTip(pill, isSkipped
                ? $"{runName} does not practise {kind.Name} focuses, so it is skipped."
                : $"Practise all {kind.Name} focuses ({focuses.Count}).");
            pills.Add(pill);
        }

        float y = 40 + Ui.Flow(pills, 0, 40, _width, 8, 8);
        if (hasSkipped)
        {
            Ui.AddText(this, $"Dimmed kinds are not part of {runName} and will be skipped.", 0, y + 4, _width, 15, UiStyle.SoftText);
            y += 28;
        }

        Height = y;
    }

    private void BuildHead(IReadOnlyList<string> chosen, bool isAll)
    {
        TipLabel title = Ui.AddTipText(this, "Practises", "Choose which dataset kinds RSI may practise. It always picks the weakest focus among them.", 0, 2, 19, UiStyle.Text, 600);
        UiButton all = Ui.AddButton(this, "All", title.Size.X + 10, 0, 49, 32, () => Choose([]), ButtonLook.Normal, 17);
        all.SetSelected(isAll);
        all.Disabled = _isLocked;
        string text = "No training is running, starts with the next one";
        Color color = UiStyle.SoftText;
        if (Game.State.Run is { } run)
        {
            int count = Game.GetRsiFocuses(run, new MachineJob { FocusIds = [.. chosen] }).Count;
            text = count == 0 ? "The running model has none of them" : count == 1 ? "Always this focus" : $"Weakest of {count} focuses";
            color = count == 0 ? UiStyle.Gold : color;
        }

        float left = title.Size.X + 70;
        Ui.AddText(this, text, left, 5, _width - left, 16, color, 400, HorizontalAlignment.Right);
    }

    private void ToggleKind(List<Focus> focuses)
    {
        List<string> chosen = [.. _getChosen()];
        bool isOn = focuses.TrueForAll(focus => chosen.Contains(focus.Id));
        chosen.RemoveAll(id => focuses.Exists(focus => focus.Id == id));
        if (!isOn)
        {
            chosen.AddRange(focuses.Select(focus => focus.Id));
        }

        Choose(chosen);
    }

    private void Choose(List<string> chosen)
    {
        if (!_choose(chosen))
        {
            _host.PlaySound("denied");
        }
    }
}
