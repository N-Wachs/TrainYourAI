using Godot;
using TrainYourAI.Simulation.Data;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Texts;

namespace TrainYourAI.Game;

/// <summary>All machines and their jobs, beside them everything about the chosen one.</summary>
public partial class MachinesPage : InterfacePage
{
    private const float ListWidth = 774;
    private const float CardHeight = 182;
    private const int MostPcs = 4;
    private const int MostServers = 2;

    private readonly Section _list;
    private readonly Section _panel;
    private readonly JobChoice _choice = new();
    private Pc? _chosen;

    public MachinesPage(PcInterface host) : base(host)
    {
        _list = new Section(GetListKey, BuildList);
        AddChild(_list);
        Ui.AddPanel(this, ListWidth + Gap, 0, PageWidth - ListWidth - Gap, PageHeight);
        _panel = new Section(GetPanelKey, BuildPanel) { Position = new Vector2(ListWidth + Gap, 0) };
        AddChild(_panel);
    }

    private Pc Chosen => _chosen != null && Game.State.Pcs.Contains(_chosen) ? _chosen : Game.State.Pcs[0];

    private List<Pc> Pcs => Game.State.Pcs.FindAll(pc => !pc.IsServer);

    private List<Pc> Servers => Game.State.Pcs.FindAll(pc => pc.IsServer);

    public void ChooseMachine(Pc pc)
    {
        if (pc != _chosen)
        {
            _chosen = pc;
            _choice.Reset();
        }
    }

    public override void Refresh()
    {
        _list.Refresh();
        _panel.Refresh();
    }

    // ---------- list ----------

    private string GetListKey() =>
        $"{Game.State.GarageLevel} {Game.State.BestParameters} {MachineTexts.GetRunName(Game)} {string.Join('|', Game.State.Pcs.Select(pc => MachineCard.GetKey(Game, pc)))}";

    private void BuildList(Section section)
    {
        // A bigger garage brings its racks along. They have a column of their own, also before the first one is there.
        bool isServerNext = Game.NextGarage is { ServerPlaces: > 0 } && Pcs.Count >= Game.Garage.PcPlaces;
        bool hasRacks = Servers.Count > 0 || (isServerNext && Pcs.Count >= MostPcs);
        float width = hasRacks ? (ListWidth - Gap) / 2 : ListWidth;
        float y = 0;
        foreach (Pc pc in Pcs)
        {
            AddCard(section, pc, 0, y, width, CardHeight);
            y += CardHeight + Gap;
        }

        if (Pcs.Count < MostPcs)
        {
            if (Game.NextPlace is { } place)
            {
                AddNext(section, $"Place for PC {Pcs.Count + 1}", MachineTexts.GetOffer(Game, place.UnlockedFrom, place.Price), 0, y, width, CardHeight);
            }
            else if (Game.NextGarage is { } garage)
            {
                AddNext(section, garage.Name, GetGarageText(garage), 0, y, width, CardHeight);
            }
        }

        if (!hasRacks)
        {
            return;
        }

        const float rackHeight = 2 * CardHeight + Gap;
        y = 0;
        foreach (Pc server in Servers)
        {
            AddCard(section, server, width + Gap, y, width, rackHeight);
            y += rackHeight + Gap;
        }

        if (Servers.Count < MostServers && Game.NextGarage is { } bigger)
        {
            AddNext(section, bigger.Name, GetGarageText(bigger), width + Gap, y, width, rackHeight);
        }
    }

    private string GetGarageText(GarageSize garage) => $"{MachineTexts.GetRoom(garage)}. {MachineTexts.GetOffer(Game, garage.UnlockedFrom, garage.Price)}";

    private void AddCard(Section section, Pc pc, float x, float y, float width, float height)
    {
        var card = new MachineCard(Game, pc, width, height, () => ChooseMachine(pc)) { Position = new Vector2(x, y) };
        section.AddChild(card);
        section.Track(() => card.Refresh(pc == Chosen));
    }

    /// <summary>What the player can buy next to get room for another machine.</summary>
    private void AddNext(Section section, string name, string text, float x, float y, float width, float height)
    {
        const float side = 20;
        Panel card = Ui.AddPanel(section, x, y, width, height, UiStyle.Background, 16, UiStyle.Line);
        float textHeight = Ui.GetTextHeight(text, width - 2 * side, 17);
        float top = (height - 27 - 6 - textHeight - 12 - 42) / 2;
        Ui.AddText(card, name, side, top, width - 2 * side, 19, null, 600);
        Ui.AddParagraph(card, text, side, top + 33, width - 2 * side, 17);
        Ui.AddButton(card, "Open the shop", side, top + 33 + textHeight + 12, 161, 42, () => Host.OpenShop(ShopPage.GarageCategory));
    }

    // ---------- chosen machine ----------

    private string GetPanelKey()
    {
        Pc pc = Chosen;
        return $"{Game.State.Pcs.IndexOf(pc)} {MachineTexts.GetStatus(Game, pc)} {pc.Job.Type} {pc.Job.ModelId} {pc.Job.TokenizerId} {MachineTexts.GetMissing(Game, pc)} {Game.State.Models.Count > 0} {Game.State.IsFuseTripped}";
    }

    private void BuildPanel(Section section)
    {
        const float side = 22;
        const float inside = PageWidth - ListWidth - Gap - 2 * side;
        Pc pc = Chosen;
        string name = Game.GetMachineName(pc);
        Ui.AddDisplay(section, name, side, 15, 300, 26);
        float nameWidth = UiStyle.DisplayFont.GetStringSize(name, HorizontalAlignment.Left, -1, 26).X;
        MachineLook.AddBadge(section, Game, pc, side + nameWidth + 12, 20);
        if (!pc.IsComplete)
        {
            string missing = MachineTexts.GetMissing(Game, pc);
            BuildNote(section, $"{name} is not complete", pc.IsServer
                ? $"{missing}. Order what is missing in the shop and push it into the rack."
                : $"{missing.Replace("parts missing", "parts are missing", StringComparison.Ordinal)}. Order them in the shop and install them in the garage.",
                "Open the shop", () => Host.OpenShop(pc.IsServer ? PartKinds.Gpu : pc.MissingKinds.First()));
            return;
        }

        Label watts = Ui.AddText(section, "", side + inside - 260, 21, 260, 19, UiStyle.SoftText, 400, HorizontalAlignment.Right);
        section.Track(() => Ui.Show(watts, $"{Ui.Watts(Game.IsRunning(pc) ? Game.GetPcWatts(pc) : 0)} of {Ui.Watts(Game.Parts.Get(pc.Parts[PartKinds.Psu]).Provides)}"));

        if (pc.Job.Type != MachineJobType.Free)
        {
            var job = new JobView(Host, pc, inside) { Position = new Vector2(side, 0) };
            section.AddChild(job);
            section.Track(job.Refresh);
        }
        else if (!Game.IsRunning(pc))
        {
            string? problem = Game.State.IsFuseTripped ? null : Game.GetPowerProblem(pc);
            BuildNote(section, Game.State.IsFuseTripped ? $"{name} has no power" : $"{name} is switched off",
                Game.State.IsFuseTripped ? "Flip the switch at the fuse box beside the garage door, then it can get a job."
                : problem != null ? $"{problem}. Get a stronger one in the shop." : "Press the power button at its case, then it can get a job.",
                problem != null ? "Open the shop" : null, () => Host.OpenShop(PartKinds.Psu));
        }
        else if (Game.State.Models.Count == 0)
        {
            BuildNote(section, "No finished model yet", "Finish your first training. Then the model can work here: it rates answers for the next one (RSI) or searches for tokens.",
                "Go to Training", () => Host.OpenPage(InterfacePageId.Training));
        }
        else
        {
            var job = new NewJobView(Host, pc, _choice, inside) { Position = new Vector2(side, 0) };
            section.AddChild(job);
            section.Track(job.Refresh);
        }
    }

    /// <summary>A text in the middle of the panel, with a button if the player can do something about it here.</summary>
    private static void BuildNote(Section section, string title, string text, string? button, Action action)
    {
        const float width = PageWidth - ListWidth - Gap;
        const float textWidth = 500;
        float textHeight = Ui.GetTextHeight(text, textWidth, 19);
        float y = (PageHeight - 34 - 12 - textHeight - (button == null ? 0 : 65)) / 2;
        Ui.AddText(section, title, 0, y, width, 24, null, 600, HorizontalAlignment.Center);
        Ui.AddParagraph(section, text, (width - textWidth) / 2, y + 46, textWidth).HorizontalAlignment = HorizontalAlignment.Center;
        if (button != null)
        {
            float buttonWidth = Ui.GetButtonWidth(button, 19);
            Ui.AddButton(section, button, (width - buttonWidth) / 2, y + 46 + textHeight + 22, buttonWidth, 43, action, ButtonLook.Main);
        }
    }
}
