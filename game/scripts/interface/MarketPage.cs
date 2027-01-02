using Godot;
using TrainYourAI.Simulation;
using TrainYourAI.Simulation.Data;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Texts;
using TrainYourAI.Simulation.Training;
using Rules = TrainYourAI.Simulation.Game;

namespace TrainYourAI.Game;

/// <summary>Make a model smaller, release it, see what is on sale, and manage company hosting contracts.</summary>
public partial class MarketPage : InterfacePage
{
    private const float TopBarHeight = 54;
    private const float ContentY = TopBarHeight + Gap;
    private const float ContentHeight = PageHeight - ContentY;
    private const float ShopHeight = 510;
    private const float ResultWidth = 440;
    private const float Side = 22;
    private const float LayersWidth = PageWidth - 3 * Side - ResultWidth;

    private readonly Section _topBar;
    private readonly Control _releasesRoot;
    private readonly Section _tabs;
    private readonly Section _workshop;
    private readonly Section _sales;
    private readonly Section _contractsView;

    private bool _showsContracts;
    private int _modelId;
    private int _firstTab;

    public MarketPage(PcInterface host) : base(host)
    {
        Ui.AddPanel(this, 0, 0, PageWidth, TopBarHeight);
        _topBar = new Section(() => $"{_showsContracts} {Game.AreContractsUnlocked} {Game.State.Contracts.Count}", BuildTopBar);
        AddChild(_topBar);

        _releasesRoot = new Control { Position = new Vector2(0, ContentY), Size = new Vector2(PageWidth, ContentHeight), MouseFilter = MouseFilterEnum.Ignore };
        AddChild(_releasesRoot);
        Ui.AddPanel(_releasesRoot, 0, 0, PageWidth, ShopHeight);
        _tabs = new Section(() => $"{GetCandidatesKey()} {Selected?.Id} {_firstTab}", BuildTabs);
        _releasesRoot.AddChild(_tabs);
        _workshop = new Section(() => $"{Selected?.Id} {Game.State.Models.Count > 0}", BuildWorkshop);
        _releasesRoot.AddChild(_workshop);
        _sales = new Section(() => string.Join(',', Game.State.Releases.Select(release => $"{release.Key} {release.Value.ModelId}")), BuildSales)
        {
            Position = new Vector2(0, ShopHeight + Gap),
        };
        _releasesRoot.AddChild(_sales);

        _contractsView = new Section(GetContractsKey, BuildContracts)
        {
            Position = new Vector2(0, ContentY),
            Visible = false,
        };
        AddChild(_contractsView);
    }

    private List<AiModel> Candidates => [.. Game.State.Models.Where(Game.CanRelease).OrderByDescending(model => model.Id)];

    private AiModel? Selected => Candidates is { Count: > 0 } models ? models.Find(model => model.Id == _modelId) ?? models[0] : null;

    public void ChooseModel(AiModel model)
    {
        _showsContracts = false;
        _modelId = model.Id;
        _firstTab = Math.Max(0, Candidates.IndexOf(model) - 2);
    }

    public void ShowContracts() => _showsContracts = true;

    public override string Selection => _showsContracts ? "view:contracts" : $"view:releases {ModelTabs.GetPlaceName(Selected)}";

    public override void Refresh()
    {
        _topBar.Refresh();
        _releasesRoot.Visible = !_showsContracts;
        _contractsView.Visible = _showsContracts;
        if (_showsContracts)
        {
            _contractsView.Refresh();
        }
        else
        {
            _tabs.Refresh();
            _workshop.Refresh();
            _sales.Refresh();
        }
    }

    // ---------- top bar ----------

    private void BuildTopBar(Section section)
    {
        const float pad = 4;
        const float relW = 216;
        string contractLabel = Game.AreContractsUnlocked
            ? $"Company Contracts ({Game.State.Contracts.Count})"
            : "Company Contracts (Locked)";
        float conW = Ui.Measure(contractLabel, 17, 600) + 34;

        Panel sw = Ui.AddPanel(section, 14, 7, relW + conW + 12, 40, UiStyle.Field, 11, UiStyle.Line);
        UiButton relBtn = Ui.AddButton(sw, "Releases & Quantizing", pad, pad, relW, 32, () => _showsContracts = false, ButtonLook.Quiet, 17, place: "view:releases");
        UiButton conBtn = Ui.AddButton(sw, contractLabel, pad + relW + 4, pad, conW, 32, () => _showsContracts = true, ButtonLook.Quiet, 17, place: "view:contracts");
        relBtn.SetSelected(!_showsContracts);
        conBtn.SetSelected(_showsContracts);

        Label summary = Ui.AddText(section, "", PageWidth - 460, 16, 440, 17, UiStyle.SoftText, 400, HorizontalAlignment.Right);
        section.Track(() =>
        {
            int active = Game.State.Pcs.Count(pc => pc.Job.Type == MachineJobType.Contract);
            int free = Game.State.Pcs.Count(Game.IsFree);
            Ui.Show(summary, $"Active contracts: {active}  -  Free machines: {free}");
        });
    }

    // ---------- releases & quantizing ----------

    private string GetCandidatesKey() => string.Join(',', Candidates.Select(model => model.Id));

    private void BuildTabs(Section section) =>
        ModelTabs.Build(section, Side, 14, PageWidth - 2 * Side, Candidates, Selected, _firstTab, model => _modelId = model.Id, first => _firstTab = first);

    private void BuildWorkshop(Section section)
    {
        if (Selected is not { } model)
        {
            bool hasModels = Game.State.Models.Count > 0;
            Ui.AddDisplay(section, hasModels ? "All your models are released" : "Nothing to release yet", 0, 176, PageWidth, 28, null, HorizontalAlignment.Center);
            Ui.AddText(section, hasModels ? "Train the next one. A better model brings the full value again." : "Train a model first and finish it when you like its answers.", 0, 220, PageWidth, 19, UiStyle.SoftText, 400, HorizontalAlignment.Center);
            Ui.AddButton(section, "Go to training", PageWidth / 2 - 95, 268, 190, 48, () => Host.OpenPage(InterfacePageId.Training), ButtonLook.Main);
            return;
        }

        Ui.AddTipText(section, "Quantize the layers", "Quantizing stores every number with fewer bits. The model gets smaller, but some layers suffer from it.", Side, 64, 19, UiStyle.Text, 600);
        Ui.AddText(section, "Keep tall layers at 16 or 8 bit and compress short ones to 4 bit to fit smaller devices.", Side, 92, LayersWidth, 18, UiStyle.SoftText);
        const float gap = 8;
        const float width = (LayersWidth - (Rules.LayerCount - 1) * gap) / Rules.LayerCount;
        for (int index = 0; index < Rules.LayerCount; index++)
        {
            int layer = index;
            var button = new LayerButton(model.LayerSensitivity[index], () =>
            {
                int bits = model.LayerBits[layer];
                Game.SetLayerBits(model, layer, bits == 16 ? 8 : bits == 8 ? 4 : 16);
            }) { Position = new Vector2(Side + index * (width + gap), 126), Size = new Vector2(width, 314) };
            section.AddChild(button);
            section.Track(() => button.ShowBits(model.LayerBits[layer]));
        }

        Ui.AddText(section, "All layers", Side, 462, 80, 16, UiStyle.SoftText);
        float x = Side + 86;
        foreach (int bits in new[] { 16, 8, 4 })
        {
            Ui.AddButton(section, $"{bits} bit", x, 452, 86, 40, () =>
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
        Panel field = Ui.AddField(section, PageWidth - Side - ResultWidth, 64, ResultWidth, ShopHeight - 64 - 18);
        (Label size, UiBar sizeBar) = AddGauge(field, "Size", 14);
        (Label quality, UiBar qualityBar) = AddGauge(field, "Quality", 48);

        var rows = new List<(Control Row, Label Name)>();
        for (int index = 0; index < Rules.Devices.Count; index++)
        {
            (string name, double upTo, double buyers) = Rules.Devices[index];
            Panel row = Ui.AddPanel(field, 20, 88 + index * 40, inside, 34, UiStyle.Raised, 9);
            Label title = Ui.AddText(row, name, 12, 4, 130, 18, null, 600);
            Ui.AddText(row, $"{(upTo < 1 ? $"up to {Ui.Percent(upTo)} size, " : "")}{Ui.Number(buyers, "0.#")}x buyers", 140, 6, inside - 152, 15, UiStyle.SoftText, 400, HorizontalAlignment.Right);
            rows.Add((row, title));
        }

        Ui.AddText(field, "Starts with", 20, 224, 100, 19);
        Label value = Ui.AddDisplay(field, "", 122, 210, inside - 102, 34, UiStyle.Good);
        Label note = Ui.AddParagraph(field, "", 20, 260, inside, 16);
        note.Size = new Vector2(inside, 74);
        note.VerticalAlignment = VerticalAlignment.Top;
        UiButton release = Ui.AddButton(field, "Put on the market", 20, field.Size.Y - 18 - 54, inside, 54, () =>
        {
            if (Game.ReleaseModel(model))
            {
                Host.PlaySound("buy");
            }
        }, ButtonLook.Main, 20, "");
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
        Ui.AddText(field, name, 20, y, 74, 18, UiStyle.SoftText);
        Label text = Ui.AddText(field, "", 94, y, 60, 18, null, 600);
        return (text, Ui.AddBar(field, 160, y + 7, ResultWidth - 180, 12));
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

    // ---------- company contracts ----------

    private string GetContractsKey()
    {
        string offers = string.Join(',', Game.State.Contracts.Select(c => c.Id));
        string active = string.Join(',', Game.State.Pcs.Where(pc => pc.Job.Type == MachineJobType.Contract).Select(pc => $"{Game.GetMachineName(pc)}:{pc.Job.ContractId}"));
        string free = string.Join(',', Game.State.Pcs.Where(Game.IsFree).Select(Game.GetMachineName));
        return $"{Game.AreContractsUnlocked} {offers} | {active} | {free}";
    }

    private void BuildContracts(Section section)
    {
        if (!Game.AreContractsUnlocked)
        {
            Panel locked = Ui.AddPanel(section, 0, 0, PageWidth, ContentHeight);
            Ui.AddDisplay(locked, "Company Contracts unlock in Garage 2", 0, 260, PageWidth, 28, null, HorizontalAlignment.Center);
            Ui.AddText(locked, "Move into the bigger garage to host your published models for companies.", 0, 306, PageWidth, 19, UiStyle.SoftText, 400, HorizontalAlignment.Center);
            Ui.AddButton(locked, "Open the shop", PageWidth / 2 - 95, 356, 190, 48, () => Host.OpenShop(ShopPage.GarageCategory), ButtonLook.Main);
            return;
        }

        const float rightWidth = 474;
        const float leftWidth = PageWidth - rightWidth - Gap;

        // Left: open offers
        Panel leftPanel = Ui.AddPanel(section, 0, 0, leftWidth, ContentHeight);
        Ui.AddDisplay(leftPanel, "Open requests", 22, 16, 300, 24);
        Ui.AddText(leftPanel, "Hosted at released quantized size", leftWidth - 360, 21, 338, 16, UiStyle.SoftText, 400, HorizontalAlignment.Right);

        if (Game.State.Contracts.Count == 0)
        {
            bool hasPublished = Game.State.Models.Any(model => model.WasReleased);
            Ui.AddText(leftPanel, hasPublished ? "Waiting for new requests..." : "No published models on SSD", 0, 290, leftWidth, 22, null, 600, HorizontalAlignment.Center);
            Ui.AddText(leftPanel, hasPublished ? "Companies send new hosting contracts every minute." : "Release a model on the Market and keep it on SSD.", 0, 326, leftWidth, 17, UiStyle.SoftText, 400, HorizontalAlignment.Center);
        }
        else
        {
            const float pad = 22;
            const float cardGap = 12;
            const float cardHeight = 204;
            float cardWidth = (leftWidth - 2 * pad - cardGap) / 2;
            var grid = new Section(() => "", rows =>
            {
                for (int index = 0; index < Game.State.Contracts.Count; index++)
                {
                    int col = index % 2;
                    int row = index / 2;
                    BuildOfferCard(rows, Game.State.Contracts[index], col * (cardWidth + cardGap), row * (cardHeight + cardGap), cardWidth, cardHeight);
                }

                int rowCount = (Game.State.Contracts.Count + 1) / 2;
                rows.CustomMinimumSize = new Vector2(leftWidth - 2 * pad, Math.Max(0, rowCount * (cardHeight + cardGap) - cardGap));
            });
            Ui.AddScroll(leftPanel, pad, 58, leftWidth - 2 * pad + 12, ContentHeight - 74, grid);
            section.Track(grid.Refresh);
        }

        // Right: active hosting
        Panel rightPanel = Ui.AddPanel(section, leftWidth + Gap, 0, rightWidth, ContentHeight);
        List<Pc> activePcs = [.. Game.State.Pcs.Where(pc => pc.Job.Type == MachineJobType.Contract)];
        Ui.AddDisplay(rightPanel, "Active hosting", 22, 16, 260, 24);
        Ui.AddText(rightPanel, $"{activePcs.Count} running", rightWidth - 150, 21, 128, 16, UiStyle.SoftText, 400, HorizontalAlignment.Right);

        if (activePcs.Count == 0)
        {
            Ui.AddParagraph(rightPanel, "No active contracts. Accept a request on the left or assign one from the Machines page.",
                36, 290, rightWidth - 72, 17).HorizontalAlignment = HorizontalAlignment.Center;
            return;
        }

        const float activeHeight = 132;
        const float activeStep = 142;
        var activeList = new Section(() => "", rows =>
        {
            for (int index = 0; index < activePcs.Count; index++)
            {
                BuildActiveCard(rows, activePcs[index], index * activeStep, rightWidth - 44, activeHeight);
            }

            rows.CustomMinimumSize = new Vector2(rightWidth - 44, activePcs.Count * activeStep - 10);
        });
        Ui.AddScroll(rightPanel, 22, 58, rightWidth - 32, ContentHeight - 74, activeList);
        section.Track(activeList.Refresh);
    }

    private void BuildOfferCard(Section section, HostingContract contract, float x, float y, float width, float height)
    {
        AiModel? model = Game.State.Models.Find(other => other.Id == contract.ModelId);
        if (model == null)
        {
            return;
        }

        Panel card = Ui.AddField(section, x, y, width, height);
        Ui.AddText(card, contract.Company, 16, 12, width - 160, 18, null, 600);
        Ui.AddText(card, contract.Task, 16, 35, width - 160, 15, UiStyle.SoftText);
        Ui.AddText(card, MachineTexts.Price(contract.Payout), width - 150, 12, 134, 20, UiStyle.Good, 600, HorizontalAlignment.Right);
        Ui.AddText(card, MachineTexts.GetContractRate(contract), width - 150, 37, 134, 15, UiStyle.SoftText, 400, HorizontalAlignment.Right);

        double size = Game.GetReleasedParameters(model);
        Panel specs = Ui.AddPanel(card, 16, 64, width - 32, 74, UiStyle.Face, 10);
        float half = (specs.Size.X - 24) / 2;
        Ui.AddText(specs, "Model", 12, 6, half, 13, UiStyle.SoftText);
        Ui.AddDot(specs, 12, 27, 9, UiStyle.GetKindColor(model.Kind));
        Ui.AddText(specs, model.Name, 27, 22, half - 18, 15, null, 600);

        Ui.AddText(specs, "Quantized size", 12 + half + 6, 6, half, 13, UiStyle.SoftText);
        Ui.AddText(specs, MachineTexts.Memory(size), 12 + half + 6, 22, half, 15, null, 600);

        Ui.AddText(specs, "Duration", 12, 40, half, 13, UiStyle.SoftText);
        Ui.AddText(specs, $"{Math.Round(contract.Duration / 60):0} min", 12, 55, half, 15, null, 600);

        Ui.AddText(specs, "Speed needed", 12 + half + 6, 40, half, 13, UiStyle.SoftText);
        Ui.AddText(specs, $"{contract.MinTokensPerSecond:0} tok/s", 12 + half + 6, 55, half, 15, UiStyle.Orange, 600);

        // The speed changes with the heat, the parts and the work of the machines, so the button builds itself again.
        var start = new Section(() => $"{DescribeHost(contract, size)} {FindBestHost(contract, size) != null}", part =>
        {
            bool isPossible = FindBestHost(contract, size) != null;
            UiButton assign = Ui.AddButton(part, DescribeHost(contract, size), 16, height - 52, width - 32, 38, () =>
            {
                bool isStarted = FindBestHost(contract, size) is { } host && Game.StartContract(contract, host);
                Host.PlaySound(isStarted ? "buy" : "denied");
            }, isPossible ? ButtonLook.Main : ButtonLook.Normal, 16);
            assign.Disabled = !isPossible;
        });
        card.AddChild(start);
        section.Track(start.Refresh);
    }

    /// <summary>The fastest free PC that can do it, a server only if no PC can.</summary>
    private Pc? FindBestHost(HostingContract contract, double size) => Game.State.Pcs
        .Where(pc => Game.IsFree(pc) && Game.GetContractProblem(contract, pc) == null)
        .OrderBy(pc => pc.IsServer ? 1 : 0)
        .ThenByDescending(pc => Game.GetTokensPerSecond(size, pc))
        .FirstOrDefault();

    private string DescribeHost(HostingContract contract, double size)
    {
        if (FindBestHost(contract, size) is { } host)
        {
            return FormattableString.Invariant($"Host on {Game.GetMachineName(host)} ({Game.GetTokensPerSecond(size, host):0} tok/s)");
        }

        bool isFastMachineBusy = Game.State.Pcs.Any(pc =>
            Game.IsRunning(pc) && Game.GetFit(size, pc).Fits && Game.GetTokensPerSecond(size, pc) + 0.01 >= contract.MinTokensPerSecond);
        return isFastMachineBusy ? "All fast machines busy" : "No PC fast enough";
    }

    private void BuildActiveCard(Section section, Pc pc, float y, float width, float height)
    {
        MachineJob job = pc.Job;
        AiModel? model = Game.GetJobModel(pc);
        Panel card = Ui.AddPanel(section, 0, y, width, height, UiStyle.Field, 14, new Color(UiStyle.Orange, 0.45f));
        Ui.AddText(card, job.ContractCompany, 16, 12, width - 130, 18, null, 600);
        Panel badge = Ui.AddPanel(card, width - 108, 10, 92, 26, new Color(UiStyle.Orange, 0.16f), 8);
        Ui.AddText(badge, Game.GetMachineName(pc), 0, 2, 92, 15, UiStyle.Orange, 600, HorizontalAlignment.Center);

        Label modelLabel = Ui.AddText(card, model == null ? "" : $"{model.Name} ({MachineTexts.Memory(Game.GetReleasedParameters(model))})", 16, 42, width - 180, 15, UiStyle.SoftText);
        Label speedLabel = Ui.AddText(card, "", width - 170, 42, 154, 15, UiStyle.Good, 600, HorizontalAlignment.Right);
        UiBar bar = Ui.AddBar(card, 16, 72, width - 32, 9, UiStyle.Orange);
        bar.IsTimer = true;
        Label leftLabel = Ui.AddText(card, "", 16, 94, width - 170, 15, UiStyle.SoftText);
        Ui.AddText(card, MachineTexts.Price(job.ContractPayout), width - 156, 94, 140, 16, UiStyle.Good, 600, HorizontalAlignment.Right);

        section.Track(() =>
        {
            double remaining = Math.Max(0, job.ContractDuration - job.ContractElapsed);
            bar.Value = MachineLook.GetContractShare(pc);
            Ui.Show(leftLabel, $"{MachineTexts.Duration(remaining)} left");
            if (model != null)
            {
                double tps = Game.GetContractTokensPerSecond(model, pc);
                bool ok = Game.IsRunning(pc) && tps + 0.01 >= job.ContractMinTps;
                Ui.Show(speedLabel, FormattableString.Invariant($"{tps:0} / {job.ContractMinTps:0} tok/s"), ok ? UiStyle.Good : UiStyle.Bad);
            }
        });
    }
}
