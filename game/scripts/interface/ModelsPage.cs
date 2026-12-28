using Godot;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Texts;
using TrainYourAI.Simulation.Training;

namespace TrainYourAI.Game;

/// <summary>All finished models and the storage they need.</summary>
public partial class ModelsPage : InterfacePage
{
    private const float RowHeight = 84;
    private const float ListWidth = PageWidth - 16;
    private const float ParametersX = 372;

    private readonly Section _storage;
    private readonly Section _list;
    private int? _modelToDelete;

    public ModelsPage(PcInterface host) : base(host)
    {
        Ui.AddPanel(this, 0, 0, PageWidth, 126);
        _storage = new Section(GetModelsKey, BuildStorage);
        AddChild(_storage);
        _list = new Section(() => $"{GetModelsKey()} {_modelToDelete} {string.Join(',', Game.State.Releases.Values.Select(release => release.ModelId))} {string.Join(',', Game.State.Pcs.Select(pc => $"{pc.Job.Type} {pc.Job.ModelId}"))}", BuildList);
        Ui.AddScroll(this, 0, 126 + Gap, PageWidth, PageHeight - 126 - Gap, _list);
    }

    public override void Open() => _modelToDelete = null;

    public override void Refresh()
    {
        _storage.Refresh();
        _list.Refresh();
    }

    private string GetModelsKey() => string.Join(',', Game.State.Models.Select(model => model.Id)) + $" {Game.State.Run?.Parameters} {Game.StorageTotal}";

    private void BuildStorage(Section section)
    {
        Ui.AddTipText(section, "Storage", "All SSDs of all machines together. A model needs 1 KB for each parameter, so 1M parameters need 1 GB.", 24, 16, 17);
        Ui.AddDisplay(section, MachineTexts.Memory(Game.StorageUsed), 24, 38, 220, 30);
        float width = UiStyle.DisplayFont.GetStringSize(MachineTexts.Memory(Game.StorageUsed), HorizontalAlignment.Left, -1, 30).X;
        Ui.AddText(section, $"of {MachineTexts.Memory(Game.StorageTotal)} used, {MachineTexts.Memory(Game.StorageFree)} free", 24 + width + 12, 46, 420, 19, UiStyle.SoftText);
        Ui.AddButton(section, "Get an SSD", PageWidth - 24 - 150, 28, 150, 44, () => Host.OpenShop("ssd"));

        var parts = Game.State.Models.OrderByDescending(model => model.Parameters)
            .Select(model => (model.Parameters / Game.StorageTotal, UiStyle.GetKindColor(model.Kind))).ToList();
        if (Game.State.Run is { } run)
        {
            parts.Add((run.Parameters / Game.StorageTotal, UiStyle.SoftText));
        }

        section.AddChild(new StorageBar(parts) { Position = new Vector2(24, 88), Size = new Vector2(PageWidth - 48, 18) });
    }

    private void BuildList(Section section)
    {
        if (Game.State.Models.Count == 0)
        {
            Ui.AddDisplay(section, "No finished models yet", 0, 230, PageWidth, 28, null, HorizontalAlignment.Center);
            Ui.AddText(section, "Train one, finish it when you like its answers, and keep it.", 0, 274, PageWidth, 19, UiStyle.SoftText, 400, HorizontalAlignment.Center);
            Ui.AddButton(section, "Go to training", PageWidth / 2 - 95, 322, 190, 48, () => Host.OpenPage(InterfacePageId.Training), ButtonLook.Main);
            return;
        }

        float y = 0;
        foreach (AiModel model in Game.State.Models.OrderByDescending(model => model.Id))
        {
            Panel row = Ui.AddPanel(section, 0, y, ListWidth, RowHeight);
            Ui.AddPanel(row, 0, 18, 5, RowHeight - 36, UiStyle.GetKindColor(model.Kind), 2);
            if (_modelToDelete == model.Id)
            {
                BuildQuestion(row, model);
            }
            else
            {
                BuildRow(section, row, model);
            }

            y += RowHeight + 10;
        }

        section.CustomMinimumSize = new Vector2(ListWidth, y);
    }

    private void BuildRow(Section section, Panel row, AiModel model)
    {
        bool isOnSale = Game.State.Releases.Values.Any(release => release.ModelId == model.Id);
        Ui.AddText(row, model.Name, 24, 13, ParametersX - 34, 21, null, 600);
        string market = isOnSale ? "On the market" : model.WasReleased ? "No longer on sale" : "Not released yet";
        float marketWidth = Ui.Measure(market, 16) + 2;
        Ui.AddText(row, market, 24, 44, marketWidth, 16, isOnSale ? UiStyle.Good : UiStyle.SoftText);
        if (MachineTexts.GetWorkplaces(Game, model) is { Length: > 0 } places)
        {
            MachineJobType job = Game.State.Pcs.Find(pc => pc.Job.ModelId == model.Id)!.Job.Type;
            float left = 24 + marketWidth + 14;
            Label works = Ui.AddText(row, places, left, 44, ParametersX - left - 10, 16, MachineLook.GetJobColor(job));
            works.MouseFilter = MouseFilterEnum.Pass;
            Ui.SetTip(works, places);
        }

        AddValue(row, ParametersX, 84, "Parameters", MachineTexts.Parameters(model.Parameters));
        AddValue(row, 464, 72, "AI Index", Ui.Number(Game.GetIndex(model)), UiStyle.Accent);
        AddSpeed(section, row, model);
        Label tokenizer = AddValue(row, 672, 172, model.TokenizerName, $"{Ui.Number(model.LettersPerToken, "0.00")} letters per token");
        tokenizer.AddThemeFontSizeOverride("font_size", 17);
        string mix = string.Join(", ", model.Mix.OrderByDescending(entry => entry.Value).Select(entry => $"{Game.Data.GetDataset(entry.Key).Name} {Ui.Percent(entry.Value)}"));
        Label texts = AddValue(row, 854, 240, "Learned from", mix);
        texts.AddThemeFontSizeOverride("font_size", 17);
        texts.MouseFilter = MouseFilterEnum.Pass;
        Ui.SetTip(texts, mix);

        float right = ListWidth - 20;
        right -= AddRowButton(row, "Delete", right, () => _modelToDelete = model.Id) + 8;
        right -= AddRowButton(row, "Chat", right, () => Host.OpenChat(model)) + 8;
        if (Game.CanRelease(model))
        {
            AddRowButton(row, "Release", right, () => Host.OpenMarket(model), Game.GetNovelty(model) > 0 ? ButtonLook.Gold : ButtonLook.Normal);
        }
    }

    /// <summary>On the best of the running machines, a model always runs on a single one.</summary>
    private void AddSpeed(Section section, Panel row, AiModel model)
    {
        Label name = Ui.AddText(row, "", 546, 14, 118, 15, UiStyle.SoftText);
        Label speed = Ui.AddText(row, "", 546, 38, 118, 20, null, 600);
        speed.MouseFilter = MouseFilterEnum.Pass;
        section.Track(() =>
        {
            Pc? best = Game.FindBestMachine(model.Parameters, Game.RunningPcs);
            Pc? shown = best ?? Game.RunningPcs.MaxBy(pc => Game.GetMemoryLimit(pc));
            Ui.Show(name, best == null ? "Answers with" : $"On {Game.GetMachineName(best)}");
            Ui.Show(speed, best != null ? $"{Ui.Rate(Game.GetTokensPerSecond(model.Parameters, best))} tok/s" : shown != null ? "Does not fit" : "no machine", best == null ? UiStyle.SoftText : UiStyle.Text);
            Ui.SetTip(speed, shown == null ? "" : MachineTexts.GetFit(Game, model.Parameters, shown));
        });
    }

    private void BuildQuestion(Panel row, AiModel model)
    {
        string kind = Game.State.Releases.FirstOrDefault(release => release.Value.ModelId == model.Id).Key;
        string loss = kind != null ? $" It is on the market, you lose {NumberTexts.Money(Game.GetIncome(kind))} per second." : " This cannot be undone.";
        string job = Game.State.Pcs.Exists(pc => pc.Job.ModelId == model.Id) ? " Its job ends." : "";
        Ui.AddText(row, $"Delete {model.Name} for good?{loss}{job}", 24, 28, 1130, 20, kind != null ? UiStyle.Bad : UiStyle.Text, 600);
        float right = ListWidth - 20;
        right -= AddRowButton(row, "Delete it", right, () =>
        {
            Game.DeleteModel(model);
            _modelToDelete = null;
        }, ButtonLook.Danger) + 8;
        AddRowButton(row, "Keep it", right, () => _modelToDelete = null);
    }

    private static float AddRowButton(Panel row, string text, float right, Action action, ButtonLook look = ButtonLook.Normal)
    {
        float width = Ui.GetButtonWidth(text, 17);
        Ui.AddButton(row, text, right - width, 21, width, 42, action, look, 17);
        return width;
    }

    private static Label AddValue(Panel row, float x, float width, string name, string value, Color? color = null)
    {
        Ui.AddText(row, name, x, 14, width, 15, UiStyle.SoftText);
        return Ui.AddText(row, value, x, 38, width, 20, color, 600);
    }
}
