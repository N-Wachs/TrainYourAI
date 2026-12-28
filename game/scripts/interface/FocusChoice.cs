using Godot;
using TrainYourAI.Simulation.Data;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Texts;
using Rules = TrainYourAI.Simulation.Game;

namespace TrainYourAI.Game;

/// <summary>What RSI may practise: any number of focuses, or all of them. The focuses stand in groups, one for every kind of model.</summary>
public partial class FocusChoice : Section
{
    private const float GroupWidth = 128;

    private readonly PcInterface _host;
    private readonly float _width;
    private readonly Func<IReadOnlyList<string>> _getChosen;
    private readonly Func<List<string>, bool> _choose;
    private readonly bool _isLocked;

    /// <param name="getChosen">The chosen focuses, empty for all.</param>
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
        bool hasSkipped = false;
        float y = 38;
        foreach (ModelKind kind in MachineLook.GetKnownKinds(Game, chosen))
        {
            List<Focus> focuses = MachineLook.GetFocuses(Game, kind);
            bool isGroupOn = focuses.TrueForAll(focus => chosen.Contains(focus.Id));
            UiButton group = Ui.AddButton(this, "", 0, y, GroupWidth, FocusChip.Height, () => ToggleGroup(focuses), ButtonLook.Quiet, 16);
            group.Disabled = _isLocked;
            Ui.AddDot(group, 4, 9, 11, UiStyle.GetKindColor(kind.Id));
            Ui.AddText(group, kind.Name, 24, 2, GroupWidth - 24, 16, isGroupOn ? UiStyle.Accent : UiStyle.Text);
            Ui.SetTip(group, $"Choose or remove all of {kind.Name}");
            var chips = new List<Control>();
            foreach (Focus focus in focuses)
            {
                bool isSkipped = owned?.Contains(focus.Id) == false;
                hasSkipped |= isSkipped;
                FocusLook look = chosen.Contains(focus.Id) ? FocusLook.On : isAll ? FocusLook.All : FocusLook.Off;
                var chip = new FocusChip(focus.Name, look, isSkipped, () => Toggle(focus.Id)) { Disabled = _isLocked };
                Ui.SetTip(chip, isSkipped ? $"{runName} does not have this focus, it is skipped" : focus.About);
                AddChild(chip);
                chips.Add(chip);
            }

            y += Ui.Flow(chips, GroupWidth + 8, y, _width - GroupWidth - 8, 5, 4) + 4;
        }

        if (hasSkipped)
        {
            var example = new FocusChip("Crossed out", FocusLook.Off, true, () => { }) { Position = new Vector2(0, y + 2), Disabled = true };
            AddChild(example);
            Ui.AddText(this, $"{runName} does not have these. They are skipped.", example.Size.X + 11, y + 4, _width - example.Size.X - 11, 16, UiStyle.SoftText);
            y += 32;
        }

        Height = y;
    }

    private void BuildHead(IReadOnlyList<string> chosen, bool isAll)
    {
        TipLabel title = Ui.AddTipText(this, "Practises", "Among the chosen focuses it always takes the weakest one of the model that is trained.", 0, 2, 19, UiStyle.Text, 600);
        UiButton all = Ui.AddButton(this, "All", title.Size.X + 10, 0, 49, 32, () => Choose([]), ButtonLook.Normal, 17);
        all.SetSelected(isAll);
        all.Disabled = _isLocked;
        string text = "No training is running, it starts with the next one";
        Color color = UiStyle.SoftText;
        if (Game.State.Run is { } run)
        {
            int count = Game.GetRsiFocuses(run, new MachineJob { FocusIds = [.. chosen] }).Count;
            text = count == 0 ? "The running model has none of them" : count == 1 ? "Always this one" : $"Always the weakest of these {count}";
            color = count == 0 ? UiStyle.Gold : color;
        }

        float left = title.Size.X + 70;
        Ui.AddText(this, text, left, 4, _width - left, 16, color, 400, HorizontalAlignment.Right);
    }

    private void Toggle(string id)
    {
        List<string> chosen = [.. _getChosen()];
        if (!chosen.Remove(id))
        {
            chosen.Add(id);
        }

        Choose(chosen);
    }

    private void ToggleGroup(List<Focus> focuses)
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
