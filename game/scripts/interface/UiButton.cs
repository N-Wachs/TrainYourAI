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

    public int Radius { get; init; } = 10;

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

    private void ApplyLook()
    {
        bool isCard = _look is ButtonLook.Card or ButtonLook.RaisedCard or ButtonLook.FieldCard;
        bool isOn = _isSelected == true;
        (Color normal, Color hover, Color text) = _look switch
        {
            ButtonLook.Card => (UiStyle.Face, UiStyle.FaceHover, UiStyle.Text),
            ButtonLook.FieldCard => (UiStyle.Field, UiStyle.Raised, UiStyle.Text),
            ButtonLook.Main => (UiStyle.Accent, UiStyle.AccentHover, UiStyle.AccentText),
            ButtonLook.Gold => (UiStyle.Gold, UiStyle.GoldHover, UiStyle.GoldText),
            ButtonLook.Danger => (UiStyle.Bad, UiStyle.Bad.Lightened(0.15f), UiStyle.AccentText),
            ButtonLook.Quiet => (isOn ? UiStyle.Raised : Colors.Transparent, isOn ? UiStyle.Raised : UiStyle.Face, isOn ? UiStyle.Text : UiStyle.SoftText),
            ButtonLook.Dock => (isOn ? UiStyle.Face : Colors.Transparent, UiStyle.Face, isOn ? UiStyle.Text : UiStyle.SoftText),
            _ when isOn && !isCard => (UiStyle.Accent, UiStyle.AccentHover, UiStyle.AccentText),
            _ => (UiStyle.Raised, UiStyle.RaisedHover, UiStyle.Text),
        };
        int radius = isCard ? Math.Max(Radius, 14) : Radius;
        Color? edge = isCard && isOn ? UiStyle.Accent : null;
        SetBox("normal", normal, radius, edge);
        SetBox("hover", hover, radius, edge);
        SetBox("pressed", hover, radius, edge);
        SetBox("hover_pressed", hover, radius, edge);
        SetBox("disabled", isCard || _look == ButtonLook.Quiet ? normal : UiStyle.Raised, radius, edge);
        AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        foreach (string state in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color" })
        {
            AddThemeColorOverride(state, text);
        }

        AddThemeColorOverride("font_disabled_color", UiStyle.SoftText);
    }

    private void SetBox(string state, Color color, int radius, Color? edge) =>
        AddThemeStyleboxOverride(state, UiStyle.GetBox(color, radius, edge, edge == null ? 0 : 3));
}
