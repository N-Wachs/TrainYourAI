using System.Runtime.CompilerServices;
using Godot;
using TrainYourAI.Simulation.Data;
using TrainYourAI.Simulation.Texts;
using TrainYourAI.Simulation.Training;
using Rules = TrainYourAI.Simulation.Game;

namespace TrainYourAI.Game;

/// <summary>
/// The heart of the game: choose what to practise, send a prompt, watch the model write and rate its answers.
/// Whether a rating was right is never shown.
/// </summary>
public partial class RatingView : Control
{
    public const float ViewWidth = 1050;

    private const float Side = 24;
    private const float Inside = ViewWidth - 2 * Side;
    private const float ContentY = 104;
    private const float ContentEnd = 750;
    private const double LeaveSeconds = 0.24;
    private const double SampleSeconds = 4;

    private readonly PcInterface _host;
    private readonly TrainingRun _run;
    private readonly Section _header;
    private readonly Section _content;
    private readonly List<AnswerCard> _cards = [];
    private readonly List<UiButton> _verdicts = [];

    /// <summary>The places that the cards show right now. The real order is in the task, in a lobby all players share it.</summary>
    private readonly List<int> _shownOrder = [];

    /// <summary>So long a rating may take to arrive at the host, then the question is shown again.</summary>
    private const double AnswerSeconds = 2;

    private RatingDots _dots = null!;
    private UiButton? _undo;
    private Label? _instruction;
    private Label? _speed;
    private ColorRect? _cursor;
    private Label? _sample;
    private string? _rater;
    private bool _isChoosingFocus;
    private double _leaving;
    private double _sinceLeft;

    /// <summary>A guest sees his place only after the answer of the host. A click before that is kept for afterwards.</summary>
    private double _waitsForPlace;
    private int _nextClick = -1;
    private int _attempt;
    private double _sampleAge;
    private float _answersTop;
    private float _answersY;

    public RatingView(PcInterface host, TrainingRun run)
    {
        _host = host;
        _run = run;
        Size = new Vector2(ViewWidth, InterfacePage.PageHeight);
        MouseFilter = MouseFilterEnum.Ignore;
        _header = new Section(GetHeaderKey, BuildHeader);
        _content = new Section(() => $"{GetContentKey()} {_attempt}", BuildContent);
    }

    private Rules Game => _host.Game;

    private RatingTask? Task => _run.Task;

    /// <summary>True while a finished model rates (RSI), then the player only watches.</summary>
    private bool IsHelped => _rater != null;

    public override void _Ready()
    {
        Ui.AddPanel(this, 0, 0, ViewWidth, InterfacePage.PageHeight);
        AddChild(_header);
        AddChild(_content);
        _dots = new RatingDots { Position = new Vector2(Side, 74), Size = new Vector2(200, 20) };
        AddChild(_dots);
        AddChild(new TokenSwitch(_host) { Position = new Vector2(ViewWidth - 176 - 170, 66) });
    }

    public void Refresh()
    {
        _rater = Game.IsRsiRating && Game.RsiMachine is { } pc ? Game.GetJobModel(pc)?.Name : null;
        _header.Refresh();
        _dots.Show(_run.FocusId == null ? 0 : Rules.RatingsPerFocus - _run.RatingsLeft, _run.FocusId != null);

        // The old answers leave before the next step appears.
        if (_leaving <= 0)
        {
            _content.Refresh();
        }
    }

    public override void _Process(double delta)
    {
        if (_leaving > 0)
        {
            _leaving -= delta;
            _sinceLeft = 0;
            if (_leaving <= 0)
            {
                _content.Refresh();
            }

            return;
        }

        _waitsForPlace -= delta;
        if (_waitsForPlace <= 0)
        {
            _nextClick = -1;
        }

        if (_sinceLeft >= 0 && (_sinceLeft += delta) > AnswerSeconds)
        {
            // In a lobby somebody else was faster, for example with taking back an answer.
            _sinceLeft = -1;
            _attempt++;
            _content.Refresh();
        }

        if (Task is { } task)
        {
            ShowOrder(task);
            foreach (AnswerCard card in _cards)
            {
                card.ShowTokens(task.WrittenTokens, task.IsWritten);
            }

            foreach (UiButton button in _verdicts.Where(button => button.Disabled == task.IsWritten))
            {
                button.Disabled = !button.Disabled;
                button.Modulate = new Color(1, 1, 1, button.Disabled ? 0.4f : 1);
            }

            ShowInstruction(task);
        }

        _sampleAge += delta;
        if (_sample != null && _sampleAge > SampleSeconds)
        {
            _sampleAge = 0;
            _sample.Text = Game.SaySample(_run);
        }
    }

    // ---------- header ----------

    private string GetHeaderKey() => $"{_run.FocusId} {IsHelped} {_isChoosingFocus}";

    private void BuildHeader(Section section)
    {
        string place = Game.TrainingMachine is { } pc ? $" on {Game.GetMachineName(pc)}" : "";
        string model = $"{MachineTexts.GetRunName(Game)}{place}, {MachineTexts.Parameters(_run.Parameters)} parameters";
        if (_run.FocusId is { } id)
        {
            Focus focus = Game.Data.GetFocus(id);
            Label name = Ui.AddDisplay(section, focus.Name, Side, 14, 400, 30);
            float nameWidth = UiStyle.DisplayFont.GetStringSize(focus.Name, HorizontalAlignment.Left, -1, 30).X;
            Ui.AddText(section, focus.About, Side + nameWidth + 16, 23, 480 - nameWidth / 2, 19, UiStyle.SoftText);
            Ui.AddText(section, model, Side + 140, 70, 440, 17, UiStyle.SoftText);
        }
        else
        {
            Ui.AddDisplay(section, "What should it practise next?", Side, 14, 700, 30);
            Ui.AddText(section, model + ". Every choice brings 5 ratings.", Side, 58, 760, 17, UiStyle.SoftText);
        }
    }

    // ---------- content ----------

    private string GetContentKey()
    {
        if (GetStop() is { } stop)
        {
            return stop;
        }

        if (_run.IsTesting)
        {
            return "test";
        }

        if (Task is { } task)
        {
            return $"task {RuntimeHelpers.GetHashCode(task)} {IsHelped}";
        }

        if (_run.FocusId == null || _isChoosingFocus)
        {
            return $"focus {_run.TestHistory.Count} {IsHelped}";
        }

        return _run.Suggestions.Count == 0 ? "wait" : $"prompts {RuntimeHelpers.GetHashCode(_run.Suggestions)} {IsHelped}";
    }

    /// <summary>Why the training stands still, null if it runs.</summary>
    private string? GetStop()
    {
        if (Game.State.IsFuseTripped)
        {
            return "The fuse has tripped. Flip the switch at the fuse box beside the garage door.";
        }

        if (Game.TrainingMachine is not { } pc || Game.IsRunning(pc))
        {
            return Game.TrainingMachine is { } trains && GetTokensPerSecond() <= 0 ? MachineTexts.GetFit(Game, _run.Parameters, trains) : null;
        }

        string name = Game.GetMachineName(pc);
        return pc.IsComplete ? $"{name} is switched off. Switch it on in the garage to continue." : $"{name} is not complete. {MachineTexts.GetMissing(Game, pc)}.";
    }

    private double GetTokensPerSecond() => Game.GetTokensPerSecond(_run.Parameters, Game.TrainingPcs(_run));

    private void BuildContent(Section section)
    {
        _cards.Clear();
        _verdicts.Clear();
        _shownOrder.Clear();
        _sinceLeft = -1;
        _waitsForPlace = 0;
        _nextClick = -1;
        _undo = null;
        _instruction = null;
        _speed = null;
        _cursor = null;
        _sample = null;
        string key = GetContentKey();
        if (GetStop() is { } stop)
        {
            BuildNotice(section, "The training stands still", stop);
        }
        else if (key == "test")
        {
            BuildTesting(section);
        }
        else if (Task is { } task)
        {
            _isChoosingFocus = false;
            BuildTask(section, task);
        }
        else if (key.StartsWith("focus", StringComparison.Ordinal))
        {
            BuildFocuses(section);
        }
        else if (key != "wait")
        {
            BuildPrompts(section);
        }
    }

    private static void BuildNotice(Section section, string title, string text)
    {
        Ui.AddDisplay(section, title, Side, 340, Inside, 30, null, HorizontalAlignment.Center);
        Ui.AddText(section, text, Side, 388, Inside, 19, UiStyle.SoftText, 400, HorizontalAlignment.Center);
    }

    private void BuildTesting(Section section)
    {
        Ui.AddDisplay(section, "The model takes its tests", Side, 320, Inside, 30, null, HorizontalAlignment.Center);
        Label left = Ui.AddText(section, "", Side, 368, Inside, 19, UiStyle.SoftText, 400, HorizontalAlignment.Center);
        UiBar bar = Ui.AddBar(section, ViewWidth / 2 - 220, 416, 440, 12);
        bar.ShowFlow = true;
        section.Track(() =>
        {
            bar.Value = 1 - _run.TestSecondsLeft / Math.Max(0.01, _run.TestSecondsTotal);
            Ui.Show(left, $"You can go on in {Math.Ceiling(_run.TestSecondsLeft)} s");
        });
    }

    private void BuildFocuses(Section section)
    {
        IReadOnlyList<Focus> focuses = Game.GetFocuses(_run);
        const int columns = 3;
        const float gap = 14;
        int rows = (focuses.Count + columns - 1) / columns;
        float width = (Inside - (columns - 1) * gap) / columns;
        float height = rows > 3 ? 122 : rows > 2 ? 142 : 170;
        float top = rows > 2 ? ContentY : rows == 2 ? 160 : 230;
        for (int index = 0; index < focuses.Count; index++)
        {
            Focus focus = focuses[index];
            UiButton card = Ui.AddButton(section, "", Side + index % columns * (width + gap), top + index / columns * (height + gap), width, height, () =>
            {
                _isChoosingFocus = false;
                Game.ChooseFocus(focus.Id);
            }, ButtonLook.RaisedCard);
            card.Disabled = IsHelped;
            bool isOwn = Game.Data.GetModelKind(_run.Kind).Focuses.Contains(focus.Id);
            Ui.AddText(card, focus.Name, 20, 18, width - 40, 22, isOwn ? UiStyle.Gold : UiStyle.Text, 600);
            Ui.AddText(card, focus.About, 20, 53, width - 34, 16, UiStyle.SoftText);
            AddTestScore(card, focus, height - 36);
            Ui.Appear(card, 16, index * 0.025);
        }

        float bottom = top + rows * (height + gap);
        if (_run.FocusId != null)
        {
            Ui.AddButton(section, "Back to the prompts", Side, InterfacePage.PageHeight - 66, 0, 42, () => _isChoosingFocus = false);
        }
        else if (bottom < 610)
        {
            Panel field = Ui.AddField(section, Side, InterfacePage.PageHeight - 146, Inside, 122);
            Ui.AddText(field, IsHelped ? $"{_rater} chooses by itself. The new model says right now" : "It says right now", 18, 10, 500, 16, UiStyle.SoftText);
            _sample = Ui.AddParagraph(field, Game.SaySample(_run), 18, 36, Inside - 36, 19, UiStyle.Text);
            _sample.Size = new Vector2(Inside - 36, 80);
            _sample.VerticalAlignment = VerticalAlignment.Top;
            _sample.MaxLinesVisible = 3;
            _sampleAge = 0;
        }
    }

    /// <summary>The last result of the test that belongs to a focus, so weak points can be found.</summary>
    private void AddTestScore(UiButton card, Focus focus, float y)
    {
        int index = _run.Tests.FindIndex(name => Game.Data.Balance.Tests.First(test => test.Name == name).Focus == focus.Id);
        if (index < 0)
        {
            return;
        }

        string name = _run.Tests[index];
        Ui.AddText(card, name, 20, y, 170, 16, UiStyle.SoftText);
        if (_run.LastTest is { } last)
        {
            Ui.AddBar(card, 172, y + 7, card.Size.X - 172 - 62, 8, null, UiStyle.Field).Value = last.Scores[index] / 100;
            Ui.AddText(card, Ui.Number(last.Scores[index], "0"), card.Size.X - 60, y, 40, 16, null, 600, HorizontalAlignment.Right);
        }
        else
        {
            Ui.AddText(card, "not tested", card.Size.X - 120, y, 100, 16, UiStyle.SoftText, 400, HorizontalAlignment.Right);
        }
    }

    private void BuildPrompts(Section section)
    {
        const float width = 700;
        const float height = 92;
        IReadOnlyList<RatingTask> suggestions = Game.SuggestedPrompts;
        Label title = Ui.AddText(section, IsHelped ? $"{_rater} chooses a prompt" : "Send one of these prompts", Side, 176, Inside, 22, UiStyle.SoftText, 400, HorizontalAlignment.Center);
        Ui.Appear(title, 8);
        for (int index = 0; index < suggestions.Count; index++)
        {
            int number = index;
            RatingTask suggestion = suggestions[index];
            UiButton bubble = Ui.AddButton(section, "", (ViewWidth - width) / 2, 230 + index * (height + 16), width, height, () => { }, ButtonLook.RaisedCard, radius: 22);
            bubble.Pressed += () => LeaveWith(bubble, new Vector2(ViewWidth - Side - width, ContentY), () => Game.SendPrompt(number));
            bubble.Disabled = IsHelped;
            int size = GetFittingSize(suggestion.Prompt, width - 48, 22, 1);
            Ui.AddText(bubble, suggestion.Prompt, 24, 14, width - 48, size, null, 600);
            Ui.AddText(bubble, GetTypeName(suggestion.Type), 24, 52, width - 48, 17, UiStyle.SoftText);
            Ui.Appear(bubble, 18, 0.03 + index * 0.05);
        }

        if (!IsHelped)
        {
            Ui.AddButton(section, "Practise something else", Side, InterfacePage.PageHeight - 66, 0, 42, () => _isChoosingFocus = true);
        }
    }

    private void BuildTask(Section section, RatingTask task)
    {
        int size = GetFittingSize(task.Prompt, 720, 22, 2);
        float textWidth = Math.Min(720, Ui.Measure(task.Prompt, size) + 3);
        float textHeight = Ui.GetTextHeight(task.Prompt, textWidth, size);
        Panel question = Ui.AddPanel(section, ViewWidth - Side - textWidth - 44, ContentY, textWidth + 44, textHeight + 26, UiStyle.Accent, 20);
        Ui.AddParagraph(question, task.Prompt, 22, 13, textWidth, size, UiStyle.AccentText);

        bool isCode = _run.FocusId is "syntax";
        const float verdictHeight = 84;
        const float space = 18;
        _answersTop = ContentY + question.Size.Y + 56;
        switch (task.Type)
        {
            case TaskType.PickBest or TaskType.SortAnswers:
            {
                const float gap = 16;
                float width = (Inside - (task.Answers.Count - 1) * gap) / task.Answers.Count;
                (int fontSize, float height) = FitAnswers(task, width, isCode, 230, ContentEnd - _answersTop);
                PlaceAnswers(height);
                for (int index = 0; index < task.Answers.Count; index++)
                {
                    int number = index;
                    AnswerCard card = AddCard(section, task, index, Side + index * (width + gap), width, height, isCode, fontSize, () => ChooseAnswer(task, number));
                    Ui.Appear(card, 18, index * 0.05);
                }

                if (task.Type == TaskType.SortAnswers)
                {
                    _undo = Ui.AddButton(section, "Undo", ViewWidth - Side - 100, _answersY - 58, 100, 36, UndoOrder);
                    _undo.Visible = false;
                }

                break;
            }

            case TaskType.GoodOrBad:
            {
                (int fontSize, float height) = FitAnswers(task, Inside, isCode, 130, ContentEnd - _answersTop - space - verdictHeight);
                PlaceAnswers(height + space + verdictHeight);
                AnswerCard card = AddCard(section, task, 0, Side, Inside, height, isCode, fontSize, null);
                Ui.Appear(card, 18);
                AddVerdict(section, card, "Good", Pictures.ThumbUp, UiStyle.Good, Side, true);
                AddVerdict(section, card, "Bad", Pictures.ThumbDown, UiStyle.Bad, ViewWidth / 2 + 8, false);
                break;
            }

            default:
            {
                float height = AnswerCard.GetWordsHeight(task.Answers[0].Text, Inside);
                PlaceAnswers(height);
                AnswerCard card = AddCard(section, task, 0, Side, Inside, height, isCode, AnswerCard.LargestText, null);
                card.ShowWords(word => LeaveAfter(card, () => Game.RateMistake(word)));
                Ui.Appear(card, 18);
                break;
            }
        }

        _instruction = Ui.AddText(section, "", Side, _answersY - 46, Inside - 130, 21, UiStyle.SoftText, 600);
        if (IsHelped)
        {
            float end = ViewWidth - Side - (task.Type == TaskType.SortAnswers ? 116 : 0);
            Ui.AddText(section, "You can still rate yourself, your click counts first.", end - 420, _answersY - 43, 420, 16, UiStyle.SoftText, 400, HorizontalAlignment.Right);
        }

        _speed = Ui.AddDisplay(section, "", Side + 216, _answersY - 52, 300, 30, UiStyle.Accent);
        _cursor = new ColorRect { Color = UiStyle.Accent, Size = new Vector2(12, 25), Position = new Vector2(0, _answersY - 43), MouseFilter = MouseFilterEnum.Ignore };
        section.AddChild(_cursor);
    }

    /// <summary>Short answers lie a bit lower, so the space below them does not look forgotten.</summary>
    private void PlaceAnswers(float height) => _answersY = _answersTop + Math.Max(0, (ContentEnd - _answersTop - height) * 0.35f);

    private AnswerCard AddCard(Section section, RatingTask task, int answer, float x, float width, float height, bool isCode, int fontSize, Action? clicked)
    {
        var card = new AnswerCard(_host, task.Answers[answer].Text, task.AnswerTokens[answer], isCode, fontSize, clicked) { Position = new Vector2(x, _answersY), Size = new Vector2(width, height) };
        section.AddChild(card);
        _cards.Add(card);
        return card;
    }

    /// <summary>The largest text size with which all answers fit completely.</summary>
    private static (int FontSize, float Height) FitAnswers(RatingTask task, float width, bool isCode, float least, float most)
    {
        for (int size = isCode ? AnswerCard.LargestText - 3 : AnswerCard.LargestText; ; size--)
        {
            float height = task.Answers.Max(answer => AnswerCard.GetNeededHeight(answer.Text, width, isCode, size));
            if (height <= most || size <= AnswerCard.SmallestText)
            {
                return (size, Math.Max(least, height));
            }
        }
    }

    private void AddVerdict(Section section, AnswerCard card, string text, Texture2D picture, Color color, float x, bool isGood)
    {
        UiButton button = Ui.AddButton(section, "", x, card.Position.Y + card.Size.Y + 18, Inside / 2 - 8, 84, () => { }, ButtonLook.RaisedCard, 24, "", 20);
        button.Pressed += () => LeaveAfter(card, () => Game.RateGoodOrBad(isGood), button);
        var icon = new TextureRect
        {
            Texture = picture, Position = new Vector2(Inside / 4 - 88, 20), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, Modulate = color,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        button.AddChild(icon);
        icon.Size = new Vector2(44, 44);
        Ui.AddDisplay(button, text, Inside / 4 - 28, 21, 130, 30, color);
        button.Disabled = true;
        button.Modulate = new Color(1, 1, 1, 0.4f);
        _verdicts.Add(button);
    }

    // ---------- rating ----------

    private void ChooseAnswer(RatingTask task, int index)
    {
        if (task.Type == TaskType.PickBest)
        {
            LeaveAfter(_cards[index], () => Game.RatePick(index));
            return;
        }

        if (task.Order.Contains(index))
        {
            return;
        }

        if (_waitsForPlace > 0)
        {
            _nextClick = index;
            return;
        }

        if (task.Order.Count < task.Answers.Count - 1)
        {
            _waitsForPlace = Game.IsCopy ? AnswerSeconds : 0;
            _host.PlaySound("click");
            Game.PlaceAnswer(index);
            return;
        }

        LeaveAfter(null, () => Game.PlaceAnswer(index));
    }

    /// <summary>In a lobby also the clicks of the others.</summary>
    private void ShowOrder(RatingTask task)
    {
        if (_undo == null || _shownOrder.SequenceEqual(task.Order))
        {
            return;
        }

        _shownOrder.Clear();
        _shownOrder.AddRange(task.Order);
        for (int index = 0; index < _cards.Count; index++)
        {
            _cards[index].ShowPlace(_shownOrder.IndexOf(index) + 1);
        }

        _undo.Visible = _shownOrder.Count > 0;
        _waitsForPlace = 0;
        if (_nextClick >= 0)
        {
            int next = _nextClick;
            _nextClick = -1;
            ChooseAnswer(task, next);
        }
    }

    private void UndoOrder()
    {
        if (_leaving <= 0)
        {
            Game.TakeAnswerBack();
        }
    }

    /// <summary>The same movement for every rating, so it does not tell whether it was right.</summary>
    private void LeaveAfter(AnswerCard? chosen, Action rate, UiButton? button = null)
    {
        if (_leaving > 0 || Task is not { IsWritten: true })
        {
            return;
        }

        _leaving = LeaveSeconds;
        foreach (AnswerCard card in _cards)
        {
            card.IsLocked = true;
            card.Leave(card == chosen || chosen == null, LeaveSeconds);
        }

        button?.SetSelected(true);
        rate();
        _host.RefreshSoon();
    }

    private void LeaveWith(UiButton bubble, Vector2 target, Action send)
    {
        if (_leaving > 0)
        {
            return;
        }

        _leaving = LeaveSeconds;
        foreach (Node node in bubble.GetParent().GetChildren())
        {
            if (node is Control other && other != bubble)
            {
                other.CreateTween().TweenProperty(other, "modulate:a", 0f, 0.1);
            }
        }

        bubble.SetSelected(true);
        bubble.CreateTween().TweenProperty(bubble, "position", target, LeaveSeconds).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
        send();
    }

    private void ShowInstruction(RatingTask task)
    {
        if (_instruction == null)
        {
            return;
        }

        ShowSpeed(!task.IsWritten);

        if (!task.IsWritten)
        {
            Ui.Show(_instruction, "The model writes with", UiStyle.SoftText);
        }
        else if (IsHelped)
        {
            Ui.Show(_instruction, _rater + task.Type switch
            {
                TaskType.PickBest => " chooses the best answer",
                TaskType.SortAnswers => " sorts the answers",
                TaskType.GoodOrBad => " decides: good or bad",
                _ => " searches for the mistake",
            }, UiStyle.Text);
        }
        else
        {
            Ui.Show(_instruction, task.Type switch
            {
                TaskType.PickBest => "Which answer is the best?",
                TaskType.SortAnswers => task.Order.Count == 0 ? "Sort them: click the best answer first" : task.Order.Count == 1 ? "Now the second best" : "And the last one",
                TaskType.GoodOrBad => "Is this answer good or bad?",
                _ => "One word is wrong. Click it.",
            }, UiStyle.Text);
        }
    }

    /// <summary>The speed is always visible while the player waits for the answers.</summary>
    private void ShowSpeed(bool isWriting)
    {
        _speed!.Visible = isWriting;
        _cursor!.Visible = isWriting && Time.GetTicksMsec() % 1000 < 500;
        if (isWriting)
        {
            Ui.Show(_speed, $"{Ui.Rate(GetTokensPerSecond())} tok/s");
            float x = _speed.Position.X + UiStyle.DisplayFont.GetStringSize(_speed.Text, HorizontalAlignment.Left, -1, 30).X + 10;
            _cursor.Position = new Vector2(x, _cursor.Position.Y);
        }
    }

    private static string GetTypeName(TaskType type) => type switch
    {
        TaskType.PickBest => "Pick the best of three answers",
        TaskType.SortAnswers => "Sort three answers",
        TaskType.GoodOrBad => "Good or bad? Quick, but teaches a bit less",
        _ => "Find the mistake",
    };

    private static int GetFittingSize(string text, float width, int size, int lines)
    {
        while (size > 15 && Ui.GetTextHeight(text, width, size, 600) > Ui.GetTextHeight("A", width, size, 600) * (lines + 0.2f))
        {
            size--;
        }

        return size;
    }
}
