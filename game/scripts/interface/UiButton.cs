using Godot;

namespace TrainYourAI.Game;

/// <summary>A button of the PC interface. It reacts as soon as the mouse button goes down.</summary>
public partial class UiButton : Button
{
    private const double ConfirmSeconds = 3;

    private readonly Action _action;
    private readonly ButtonLook _look;
    private readonly string _ownText;
    private double _confirmLeft;
    private bool? _isSelected;
    private Color? _accentColor;
    private PlayerFrame? _frame;
    private int _edgeWidth;

    public UiButton(string text, Action action, ButtonLook look = ButtonLook.Normal, int fontSize = 19)
    {
        _action = action;
        _look = look;
        _ownText = text;
        Text = text;
        ActionMode = ActionModeEnum.Press;
        FocusMode = FocusModeEnum.None;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        AddThemeFontSizeOverride("font_size", fontSize);
        AddThemeFontOverride("font", UiStyle.GetFont(look is ButtonLook.Main or ButtonLook.Gold ? 600 : 400));
        SetSelected(false);
    }

    /// <summary>Name of the sound, empty for none.</summary>
    public string Sound { get; init; } = "click";

    /// <summary>If set, the first click only shows this text and the second one does it.</summary>
    public string? ConfirmText { get; set; }

    /// <summary>
    /// Name of what this button chooses, as in <see cref="InterfacePage.Selection"/>. In a lobby it then gets a line in the colour
    /// of every other player who has chosen it.
    /// </summary>
    public string? PlaceName { get; set; }

    public int Radius { get; init; } = 10;

    /// <summary>Optional custom highlight colour when selected (for job tabs and preset cards).</summary>
    public Color? AccentColor
    {
        get => _accentColor;
        set
        {
            if (_accentColor != value)
            {
                _accentColor = value;
                ApplyLook();
            }
        }
    }

    /// <summary>Chosen tabs are filled, chosen cards get an edge.</summary>
    public void SetSelected(bool isSelected)
    {
        if (_isSelected == isSelected)
        {
            return;
        }

        _isSelected = isSelected;
        ApplyLook();
    }

    /// <summary>At least one other player has chosen this, and the line goes around the whole button.</summary>
    public bool IsMarked => _frame is { IsEmpty: false } && _frame.Size.IsEqualApprox(Size) && _frame.GetIndex() == GetChildCount() - 1;

    /// <param name="colors">Of the other players who have chosen this.</param>
    public void ShowPlayers(Color[] colors)
    {
        if (_frame == null)
        {
            if (colors.Length == 0)
            {
                return;
            }

            _frame = new PlayerFrame { MouseFilter = MouseFilterEnum.Ignore };
            AddChild(_frame);
            _frame.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        }

        _frame.Show(colors, _edgeWidth, GetRadius());
    }

    public override void _EnterTree()
    {
        if (PlaceName != null)
        {
            PcInterface.Find(this)?.AddPlace(this);
        }
    }

    public override void _ExitTree() => PcInterface.Find(this)?.RemovePlace(this);

    public override void _Ready()
    {
        // Only needed while waiting for the second click.
        SetProcess(false);
        ApplyLook();
        Resized += () => PivotOffset = Size / 2;
        PivotOffset = Size / 2;
    }

    public override void _Pressed()
    {
        PcInterface? host = PcInterface.Find(this);
        if (ConfirmText != null && _confirmLeft <= 0)
        {
            _confirmLeft = ConfirmSeconds;
            Text = ConfirmText;
            SetProcess(true);
            host?.PlaySound("click");
            return;
        }

        Tween tween = CreateTween();
        Scale = Vector2.One * 0.97f;
        tween.TweenProperty(this, "scale", Vector2.One, 0.12).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Back);
        if (Sound.Length > 0)
        {
            host?.PlaySound(Sound);
        }

        _action();
        host?.RefreshSoon();
    }

    public override void _Process(double delta)
    {
        _confirmLeft -= delta;
        if (_confirmLeft <= 0)
        {
            Text = _ownText;
            SetProcess(false);
        }
    }

    private bool IsCard => _look is ButtonLook.Card or ButtonLook.RaisedCard or ButtonLook.FieldCard;

    private int GetRadius() => IsCard ? Math.Max(Radius, 14) : Radius;

    private void ApplyLook()
    {
        bool isCard = IsCard;
        bool isOn = _isSelected == true;
        Color accent = _accentColor ?? UiStyle.Accent;
        bool isColoredQuiet = _look == ButtonLook.Quiet && isOn && _accentColor != null;
        (Color normal, Color hover, Color text) = _look switch
        {
            ButtonLook.Card => (UiStyle.Face, UiStyle.FaceHover, UiStyle.Text),
            ButtonLook.FieldCard => (UiStyle.Field, UiStyle.Raised, UiStyle.Text),
            ButtonLook.Main => (UiStyle.Accent, UiStyle.AccentHover, UiStyle.AccentText),
            ButtonLook.Gold => (UiStyle.Gold, UiStyle.GoldHover, UiStyle.GoldText),
            ButtonLook.Danger => (UiStyle.Bad, UiStyle.Bad.Lightened(0.15f), UiStyle.AccentText),
            ButtonLook.Quiet when isColoredQuiet => (new Color(accent, 0.22f), new Color(accent, 0.28f), accent),
            ButtonLook.Quiet => (isOn ? UiStyle.Raised : Colors.Transparent, isOn ? UiStyle.Raised : UiStyle.Face, isOn ? UiStyle.Text : UiStyle.SoftText),
            ButtonLook.Dock => (isOn ? UiStyle.Face : Colors.Transparent, UiStyle.Face, isOn ? UiStyle.Text : UiStyle.SoftText),
            _ when isOn && !isCard => (accent, accent.Lightened(0.12f), UiStyle.AccentText),
            _ => (UiStyle.Raised, UiStyle.RaisedHover, UiStyle.Text),
        };
        int radius = GetRadius();
        Color? edge = (isCard && isOn) || isColoredQuiet ? accent : null;
        int borderWidth = isColoredQuiet ? 2 : 3;
        _edgeWidth = edge == null ? 0 : borderWidth;
        _frame?.SetInset(_edgeWidth);
        SetBox("normal", normal, radius, edge, borderWidth);
        SetBox("hover", hover, radius, edge, borderWidth);
        SetBox("pressed", hover, radius, edge, borderWidth);
        SetBox("hover_pressed", hover, radius, edge, borderWidth);
        SetBox("disabled", isCard || _look == ButtonLook.Quiet ? normal : UiStyle.Raised, radius, edge, borderWidth);
        AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        AddThemeFontOverride("font", UiStyle.GetFont(_look is ButtonLook.Main or ButtonLook.Gold || isColoredQuiet ? 600 : 400));
        foreach (string state in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color" })
        {
            AddThemeColorOverride(state, text);
        }

        AddThemeColorOverride("font_disabled_color", UiStyle.SoftText);
    }

    private void SetBox(string state, Color color, int radius, Color? edge, int borderWidth = 3) =>
        AddThemeStyleboxOverride(state, UiStyle.GetBox(color, radius, edge, edge == null ? 0 : borderWidth));
}
