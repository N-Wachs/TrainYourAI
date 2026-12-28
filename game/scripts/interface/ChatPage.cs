using Godot;
using TrainYourAI.Simulation.Language;
using TrainYourAI.Simulation.Texts;
using TrainYourAI.Simulation.Training;

namespace TrainYourAI.Game;

/// <summary>Ask a finished model something. The answer comes with its real speed.</summary>
public partial class ChatPage : InterfacePage
{
    private const float MessagesHeight = PageHeight - 124 - Gap;
    private const float BubbleWidth = 900;
    private const int TextSize = 21;
    private const int MostMessages = 20;

    private readonly Section _bar;
    private readonly ScrollContainer _scroll;
    private readonly VBoxContainer _messages;
    private readonly Label _empty;
    private int _modelId;
    private int _firstTab;

    private Label? _typing;
    private Label? _typingNote;
    private ColorRect? _cursor;
    private TokenLayer? _typingLayer;
    private TokenPainter? _painter;
    private int _tokenCount;
    private Panel? _typingBubble;
    private string _note = "";
    private double _written;
    private double _speed;

    public ChatPage(PcInterface host) : base(host)
    {
        Ui.AddField(this, 0, 0, PageWidth, MessagesHeight);
        _scroll = new ScrollContainer { Position = new Vector2(28, 14), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        AddChild(_scroll);
        _scroll.Size = new Vector2(PageWidth - 42, MessagesHeight - 28);
        _messages = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.End, MouseFilter = MouseFilterEnum.Ignore };
        _messages.AddThemeConstantOverride("separation", 12);
        _scroll.AddChild(_messages);
        _empty = Ui.AddText(this, "Nobody has asked your AI anything yet.", 0, MessagesHeight / 2 - 16, PageWidth, 21, UiStyle.SoftText, 400, HorizontalAlignment.Center);
        Ui.AddPanel(this, 0, MessagesHeight + Gap, PageWidth, 124);
        _bar = new Section(() => $"{string.Join(',', Models.Select(model => model.Id))} {Selected?.Id} {_firstTab}", BuildBar) { Position = new Vector2(0, MessagesHeight + Gap) };
        AddChild(_bar);
    }

    private List<AiModel> Models => [.. Game.State.Models.OrderByDescending(model => model.Id)];

    private AiModel? Selected => Game.State.Models.Find(model => model.Id == _modelId) ?? Models.FirstOrDefault();

    public void ChooseModel(AiModel model)
    {
        _modelId = model.Id;
        _firstTab = Math.Max(0, Models.IndexOf(model) - 1);
    }

    public override void Refresh() => _bar.Refresh();

    public override void _Process(double delta)
    {
        if (_typing == null)
        {
            return;
        }

        _written += _speed * delta;
        _typing.VisibleCharacters = _painter!.CountLetters((int)_written);
        _typingLayer!.ShowTokens((int)_written);
        _cursor!.Visible = Time.GetTicksMsec() % 1000 < 500;
        if (_typing.VisibleCharacters > 0)
        {
            Rect2 last = _typing.GetCharacterBounds(_typing.VisibleCharacters - 1);
            _cursor.Position = _typing.Position + new Vector2(last.End.X + 3, last.Position.Y + 4);
        }
        if (_written >= _tokenCount)
        {
            _typingNote!.Text = _note;
            _cursor!.QueueFree();
            _cursor = null;
            _typing = null;
            _typingBubble = null;
            _typingLayer = null;
            Host.RefreshSoon();
        }
    }

    private void BuildBar(Section section)
    {
        const float buttonWidth = 320;
        const float tabsWidth = PageWidth - buttonWidth - 70;
        if (Selected != null)
        {
            ModelTabs.Build(section, 20, 18, tabsWidth, Models, Selected, _firstTab, model => _modelId = model.Id, first => _firstTab = first);
        }

        Label info = Ui.AddText(section, "", 22, 76, tabsWidth - 180, 17, UiStyle.SoftText);
        UiButton ask = Ui.AddButton(section, "Ask AI", PageWidth - buttonWidth - 20, 26, buttonWidth, 72, AskModel, ButtonLook.Main, 25);
        section.AddChild(new TokenSwitch(Host) { Position = new Vector2(20 + tabsWidth - 160, 74) });
        section.Track(() =>
        {
            double tokens = Selected == null ? 0 : GetSpeed(Selected);
            ask.Disabled = tokens <= 0 || _typing != null;
            Ui.Show(ask, Selected == null ? "Train a model first" : _typing != null ? "Answering" : "Ask AI");
            Ui.Show(info, Selected == null ? "Your finished models answer here."
                : tokens <= 0 ? GetProblem(Selected)
                : $"{Ui.Rate(tokens)} tok/s on {Game.GetMachineName(Game.FindBestMachine(Selected.Parameters, Game.RunningPcs)!)} with {Ui.Number(Selected.LettersPerToken)} letters each = {Ui.Rate(tokens * Selected.LettersPerToken)} letters per second");
        });
    }

    private double GetSpeed(AiModel model) => Game.GetTokensPerSecond(model.Parameters, Game.RunningPcs);

    /// <summary>Why no machine can answer, with the one that comes closest.</summary>
    private string GetProblem(AiModel model) => Game.State.IsFuseTripped ? "No power. Flip the switch at the fuse box beside the garage door."
        : Game.RunningPcs.MaxBy(pc => Game.GetMemoryLimit(pc)) is { } biggest ? MachineTexts.GetFit(Game, model.Parameters, biggest) : "No machine is running. Switch one on in the garage.";

    private void AskModel()
    {
        if (Selected is not { } model || _typing != null)
        {
            return;
        }

        (string question, string answer) = Game.Ask(model);
        _empty.Visible = false;
        while (_messages.GetChildCount() >= MostMessages)
        {
            Node oldest = _messages.GetChild(0);
            _messages.RemoveChild(oldest);
            oldest.QueueFree();
        }

        AddBubble(question, "", UiStyle.Accent, UiStyle.AccentText, true);
        double tokens = GetSpeed(model);
        _note = $"{model.Name}, {MachineTexts.Parameters(model.Parameters)} parameters, {Ui.Rate(tokens)} tok/s";
        _speed = Math.Max(0.5, tokens);
        _written = 0;
        (_typingBubble, _typing, _typingNote) = AddBubble(answer, _note, UiStyle.Raised, UiStyle.Text, false);
        _typing.VisibleCharacters = 0;
        List<string> split = TokenizerRules.SplitText(answer, model.Tokens);
        Label label = _typing;
        _tokenCount = split.Count;
        _painter = new TokenPainter(split, letter => label.GetCharacterBounds(letter));
        _typingLayer = new TokenLayer(Host, _painter) { Position = label.Position };
        _typingBubble.AddChild(_typingLayer);
        _typingBubble.MoveChild(_typingLayer, 0);
        _typingNote!.Text = $"{model.Name} writes with {Ui.Rate(tokens)} tok/s";
        _cursor = new ColorRect { Color = UiStyle.Accent, Size = new Vector2(10, TextSize), Position = _typing.Position + new Vector2(0, 4), MouseFilter = MouseFilterEnum.Ignore };
        _typingBubble.AddChild(_cursor);
        ScrollToEnd();
    }

    private (Panel Bubble, Label Text, Label? Note) AddBubble(string text, string note, Color color, Color textColor, bool isQuestion)
    {
        float width = Math.Min(BubbleWidth, Math.Max(Ui.Measure(text, TextSize), Ui.Measure(note, 15)) + 4);
        float height = Ui.GetTextHeight(text, width, TextSize);
        var row = new Control { CustomMinimumSize = new Vector2(0, height + (note.Length > 0 ? 52 : 26)), MouseFilter = MouseFilterEnum.Ignore };
        _messages.AddChild(row);
        Panel bubble = Ui.AddPanel(row, isQuestion ? PageWidth - 56 - width - 44 : 0, 0, width + 44, row.CustomMinimumSize.Y, color, 20);
        Label label = Ui.AddParagraph(bubble, text, 22, 12, width, TextSize, textColor);
        label.VisibleCharactersBehavior = TextServer.VisibleCharactersBehavior.CharsAfterShaping;
        Label? small = note.Length > 0 ? Ui.AddText(bubble, note, 22, height + 18, width, 15, UiStyle.SoftText) : null;
        Ui.Appear(bubble, 14, isQuestion ? 0 : 0.12);
        return (bubble, label, small);
    }

    private async void ScrollToEnd()
    {
        // The new height is known after the container has arranged its children.
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (IsInstanceValid(_scroll))
        {
            _scroll.ScrollVertical = (int)_scroll.GetVScrollBar().MaxValue;
        }
    }
}
