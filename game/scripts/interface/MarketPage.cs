using Godot;
using TrainYourAI.Simulation;
using TrainYourAI.Simulation.Data;
using TrainYourAI.Simulation.Texts;
using TrainYourAI.Simulation.Training;
using Rules = TrainYourAI.Simulation.Game;

namespace TrainYourAI.Game;

/// <summary>Make a model smaller, release it and see what is on sale.</summary>
public partial class MarketPage : InterfacePage
{
    private const float ShopHeight = 578;
    private const float ResultWidth = 440;
    private const float Side = 22;
    private const float LayersWidth = PageWidth - 3 * Side - ResultWidth;

    private readonly Section _tabs;
    private readonly Section _workshop;
    private readonly Section _sales;
    private int _modelId;
    private int _firstTab;

    public MarketPage(PcInterface host) : base(host)
    {
        Ui.AddPanel(this, 0, 0, PageWidth, ShopHeight);
        _tabs = new Section(() => $"{GetCandidatesKey()} {Selected?.Id} {_firstTab}", BuildTabs);
        AddChild(_tabs);
        _workshop = new Section(() => $"{Selected?.Id} {Game.State.Models.Count > 0}", BuildWorkshop);
        AddChild(_workshop);
        _sales = new Section(() => string.Join(',', Game.State.Releases.Select(release => $"{release.Key} {release.Value.ModelId}")), BuildSales) { Position = new Vector2(0, ShopHeight + Gap) };
        AddChild(_sales);
    }

    private List<AiModel> Candidates => [.. Game.State.Models.Where(Game.CanRelease).OrderByDescending(model => model.Id)];

    private AiModel? Selected => Candidates is { Count: > 0 } models ? models.Find(model => model.Id == _modelId) ?? models[0] : null;

    public void ChooseModel(AiModel model)
    {
        _modelId = model.Id;
        _firstTab = Math.Max(0, Candidates.IndexOf(model) - 2);
    }

    public override void Refresh()
    {
        _tabs.Refresh();
        _workshop.Refresh();
        _sales.Refresh();
    }

    private string GetCandidatesKey() => string.Join(',', Candidates.Select(model => model.Id));

    private void BuildTabs(Section section) =>
        ModelTabs.Build(section, Side, 16, PageWidth - 2 * Side, Candidates, Selected, _firstTab, model => _modelId = model.Id, first => _firstTab = first);

    private void BuildWorkshop(Section section)
    {
        if (Selected is not { } model)
        {
            bool hasModels = Game.State.Models.Count > 0;
            Ui.AddDisplay(section, hasModels ? "All your models are released" : "Nothing to release yet", 0, 210, PageWidth, 28, null, HorizontalAlignment.Center);
            Ui.AddText(section, hasModels ? "Train the next one. A better model brings the full value again." : "Train a model first and finish it when you like its answers.", 0, 254, PageWidth, 19, UiStyle.SoftText, 400, HorizontalAlignment.Center);
            Ui.AddButton(section, "Go to training", PageWidth / 2 - 95, 302, 190, 48, () => Host.OpenPage(InterfacePageId.Training), ButtonLook.Main);
            return;
        }

        Ui.AddTipText(section, "Quantize the layers", "Quantizing stores every number with fewer bits. The model gets smaller, but some layers suffer from it.", Side, 70, 19, UiStyle.Text, 600);
        Ui.AddText(section, "Keep tall layers at 16 or 8 bit and compress short ones to 4 bit to fit smaller devices.", Side, 98, LayersWidth, 19, UiStyle.SoftText);
        const float gap = 8;
        const float width = (LayersWidth - (Rules.LayerCount - 1) * gap) / Rules.LayerCount;
        for (int index = 0; index < Rules.LayerCount; index++)
        {
            int layer = index;
            var button = new LayerButton(model.LayerSensitivity[index], () =>
            {
                int bits = model.LayerBits[layer];
                Game.SetLayerBits(model, layer, bits == 16 ? 8 : bits == 8 ? 4 : 16);
            }) { Position = new Vector2(Side + index * (width + gap), 136), Size = new Vector2(width, 366) };
            section.AddChild(button);
            section.Track(() => button.ShowBits(model.LayerBits[layer]));
        }

        Ui.AddText(section, "All layers", Side, 524, 80, 16, UiStyle.SoftText);
        float x = Side + 86;
        foreach (int bits in new[] { 16, 8, 4 })
        {
            Ui.AddButton(section, $"{bits} bit", x, 514, 86, 42, () =>
            {
                for (int layer = 0; layer < Rules.LayerCount; layer++)
                {
                    Game.SetLayerBits(model, layer, bits);
                }
            });
            x += 98;
        }

        BuildOffer(section, model);
    }

    private void BuildOffer(Section section, AiModel model)
    {
        const float inside = ResultWidth - 40;
        Panel field = Ui.AddField(section, PageWidth - Side - ResultWidth, 70, ResultWidth, ShopHeight - 70 - 20);
        (Label size, UiBar sizeBar) = AddGauge(field, "Size", 18);
        (Label quality, UiBar qualityBar) = AddGauge(field, "Quality", 54);

        var rows = new List<(Control Row, Label Name)>();
        for (int index = 0; index < Rules.Devices.Count; index++)
        {
            (string name, double upTo, double buyers) = Rules.Devices[index];
            Panel row = Ui.AddPanel(field, 20, 100 + index * 44, inside, 38, UiStyle.Raised, 9);
            Label title = Ui.AddText(row, name, 12, 5, 130, 19, null, 600);
            Ui.AddText(row, $"{(upTo < 1 ? $"up to {Ui.Percent(upTo)} size, " : "")}{Ui.Number(buyers, "0.#")}x buyers", 140, 7, inside - 152, 16, UiStyle.SoftText, 400, HorizontalAlignment.Right);
            rows.Add((row, title));
        }

        Ui.AddText(field, "Starts with", 20, 262, 100, 19);
        Label value = Ui.AddDisplay(field, "", 122, 246, inside - 102, 36, UiStyle.Good);
        Label note = Ui.AddParagraph(field, "", 20, 302, inside, 17);
        note.Size = new Vector2(inside, 74);
        note.VerticalAlignment = VerticalAlignment.Top;
        UiButton release = Ui.AddButton(field, "Put on the market", 20, field.Size.Y - 20 - 58, inside, 58, () =>
        {
            if (Game.ReleaseModel(model))
            {
                Host.PlaySound("buy");
            }
        }, ButtonLook.Main, 21, "");
        section.Track(() =>
        {
            Offer offer = Game.GetOffer(model);
            Ui.Show(size, Ui.Percent(offer.Size));
            sizeBar.Value = offer.Size;
            Ui.Show(quality, Ui.Percent(offer.Quality));
            qualityBar.Value = offer.Quality;
            foreach ((Control row, Label name) in rows)
            {
                bool isReached = name.Text == offer.Devices;
                row.Modulate = new Color(1, 1, 1, isReached ? 1 : 0.45f);
                Ui.Show(name, name.Text, isReached ? UiStyle.Accent : UiStyle.Text);
            }

            bool canRelease = offer.Novelty > 0;
            Ui.Show(value, canRelease ? $"{NumberTexts.Money(offer.StartValue)} /s" : "nothing", canRelease ? UiStyle.Good : UiStyle.Bad);
            Ui.Show(note, GetOfferNote(model, offer));
            release.Disabled = !canRelease;
        });
    }

    private string GetOfferNote(AiModel model, Offer offer)
    {
        if (!Game.State.Releases.TryGetValue(model.Kind, out Release? release))
        {
            return $"Your first {Game.Data.GetModelKind(model.Kind).Name} model on the market.";
        }

        if (offer.Novelty <= 0)
        {
            return $"It is weaker than {release.ModelName}, which is on sale. Nobody would buy it.";
        }

        string text = $"Replaces {release.ModelName}, which earns {NumberTexts.Money(Game.GetIncome(model.Kind))} /s now.";
        return offer.Novelty < 0.99 ? text + $" Hardly bigger, so it only brings {Ui.Percent(offer.Novelty)} of the full value." : text;
    }

    private static (Label Text, UiBar Bar) AddGauge(Panel field, string name, float y)
    {
        Ui.AddText(field, name, 20, y, 74, 19, UiStyle.SoftText);
        Label text = Ui.AddText(field, "", 94, y, 60, 19, null, 600);
        return (text, Ui.AddBar(field, 160, y + 8, ResultWidth - 180, 12));
    }

    // ---------- on sale ----------

    private void BuildSales(Section section)
    {
        Ui.AddText(section, "On the market", 0, 0, 200, 19, null, 600);
        Label costs = Ui.AddText(section, "", 300, 0, PageWidth - 300, 16, UiStyle.SoftText, 400, HorizontalAlignment.Right);
        section.Track(() => Ui.Show(costs, $"The value sinks with time. A better model brings it back up. Electricity -{NumberTexts.Money(Game.ElectricityCost)} /s"));
        List<ModelKind> kinds = Game.Data.Balance.Kinds;
        const float gap = 8;
        const float side = 13;
        float width = (PageWidth - (kinds.Count - 1) * gap) / kinds.Count;
        float inside = width - 2 * side;
        for (int index = 0; index < kinds.Count; index++)
        {
            ModelKind kind = kinds[index];
            float x = index * (width + gap);
            if (!Game.State.Releases.TryGetValue(kind.Id, out Release? release))
            {
                Panel empty = Ui.AddField(section, x, 36, width, 142);
                empty.Modulate = new Color(1, 1, 1, 0.6f);
                Ui.AddText(empty, kind.Name, side, 9, inside, 19, null, 600);
                Ui.AddText(empty, "Nothing on sale", side, 38, inside, 16, UiStyle.SoftText);
                Ui.AddText(empty, kind.Value > 1 ? $"up to {Ui.Percent(kind.Value - 1)} more" : "", side, 62, inside, 16, UiStyle.SoftText);
                continue;
            }

            // The kind stands above it already, so the name only needs its number.
            string name = release.ModelName.StartsWith(kind.Name + " ", StringComparison.Ordinal) ? "No. " + release.ModelName[(kind.Name.Length + 1)..] : release.ModelName;
            Panel card = Ui.AddPanel(section, x, 36, width, 142);
            card.MouseFilter = MouseFilterEnum.Pass;
            Ui.AddText(card, kind.Name, side, 9, inside, 19, UiStyle.GetKindColor(kind.Id), 600);
            Ui.AddText(card, $"{name}, {NumberTexts.Parameters(release.Parameters)}", side, 35, inside, 16, UiStyle.SoftText);
            Label income = Ui.AddDisplay(card, "", side, 57, inside, 24, UiStyle.Good);
            UiBar bar = Ui.AddBar(card, side, 96, inside);
            Label share = Ui.AddText(card, "", side, 111, inside, 16, UiStyle.SoftText);
            section.Track(() =>
            {
                Ui.Show(income, $"{NumberTexts.Money(Game.GetIncome(kind.Id))} /s");
                double left = Game.GetValueShare(release.Age);
                bar.Value = left;
                bool isTrend = Game.State.Trend?.Kind == kind.Id;
                bar.SetColor(isTrend ? UiStyle.Gold : UiStyle.Accent);
                Ui.Show(share, isTrend ? $"Trend: 2x for {Math.Ceiling(Game.State.Trend!.SecondsLeft)} s" : $"{Ui.Percent(left)} of the start", isTrend ? UiStyle.Gold : UiStyle.SoftText);
                Ui.SetTip(card, $"{release.ModelName}: {Ui.Percent(left)} of its start value.{(isTrend ? " Trend: everybody wants this kind, it earns twice as much." : "")}");
            });
        }
    }
}
