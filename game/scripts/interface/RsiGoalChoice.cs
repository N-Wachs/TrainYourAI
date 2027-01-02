using System.Globalization;
using Godot;
using TrainYourAI.Simulation.Data;

namespace TrainYourAI.Game;

/// <summary>Compact row for RSI auto-testing interval and target index stop goal.</summary>
public partial class RsiGoalChoice : Control
{
    public const float ControlHeight = 36;

    private static readonly int[] Intervals = [0, 5, 10, 20, 50];

    private readonly PcInterface _host;
    private readonly Func<int> _getTestEvery;
    private readonly Func<double> _getTargetIndex;
    private readonly Func<int?, double?, bool> _apply;
    private readonly bool _isLocked;
    private readonly Dictionary<int, UiButton> _intervalButtons = [];

    private UiButton _stopOff = null!;
    private UiButton _minus = null!;
    private UiButton _plus = null!;
    private LineEdit _indexField = null!;

    /// <summary>The player has typed something that is not taken over yet.</summary>
    private bool _isEdited;

    /// <param name="apply">Gets how often to test and the target index, null for what the player has not changed.</param>
    public RsiGoalChoice(
        PcInterface host,
        float width,
        Func<int> getTestEvery,
        Func<double> getTargetIndex,
        Func<int?, double?, bool> apply,
        bool isLocked = false)
    {
        _host = host;
        _getTestEvery = getTestEvery;
        _getTargetIndex = getTargetIndex;
        _apply = apply;
        _isLocked = isLocked;
        Size = new Vector2(width, ControlHeight);
        MouseFilter = MouseFilterEnum.Ignore;
        Build(width);
    }

    public void Refresh()
    {
        int testEvery = _getTestEvery();
        double targetIndex = _getTargetIndex();
        foreach ((int interval, UiButton button) in _intervalButtons)
        {
            button.SetSelected(testEvery == interval);
            button.Disabled = _isLocked;
        }

        _stopOff.SetSelected(targetIndex <= 0);
        _stopOff.Disabled = _isLocked;
        double defaultIndex = GetDefaultTargetBase();
        _minus.Disabled = _isLocked || (targetIndex <= 0 && defaultIndex <= 0);
        _plus.Disabled = _isLocked;
        _indexField.Editable = !_isLocked;
        if (!_isEdited)
        {
            _indexField.PlaceholderText = defaultIndex > 0 ? defaultIndex.ToString("0.#", CultureInfo.InvariantCulture) : "index";
            string wanted = targetIndex > 0 ? targetIndex.ToString("0.#", CultureInfo.InvariantCulture) : "";
            if (_indexField.Text != wanted)
            {
                _indexField.Text = wanted;
            }
        }
    }

    private void Build(float width)
    {
        TipLabel testLabel = Ui.AddTipText(this, "Auto-test", "Run tests automatically every so many ratings while RSI works.", 0, 7, 16, UiStyle.Text, 600);
        float x = testLabel.Size.X + 8;
        foreach (int interval in Intervals)
        {
            string text = interval == 0 ? "Off" : interval.ToString(CultureInfo.InvariantCulture);
            float buttonWidth = interval == 0 ? 42 : interval < 10 ? 32 : 36;
            UiButton button = Ui.AddButton(this, text, x, 2, buttonWidth, 32, () => SetInterval(interval), ButtonLook.Normal, 15);
            _intervalButtons[interval] = button;
            x += buttonWidth + 4;
        }

        const float stopOffWidth = 42;
        const float stepWidth = 28;
        const float fieldWidth = 58;
        float right = width;

        _plus = Ui.AddButton(this, "+", right - stepWidth, 2, stepWidth, 32, () => StepTarget(1), ButtonLook.Normal, 16);
        right -= stepWidth + 4;

        _indexField = CreateIndexField(right - fieldWidth, fieldWidth);
        AddChild(_indexField);
        right -= fieldWidth + 4;

        _minus = Ui.AddButton(this, "-", right - stepWidth, 2, stepWidth, 32, () => StepTarget(-1), ButtonLook.Normal, 16);
        right -= stepWidth + 4;

        _stopOff = Ui.AddButton(this, "Off", right - stopOffWidth, 2, stopOffWidth, 32, () => SetTarget(0), ButtonLook.Normal, 15);
        right -= stopOffWidth + 8;

        TipLabel stopLabel = Ui.AddTipText(this, "Target Index", "Pause RSI once a finished test reaches at least this index.", 0, 7, 16, UiStyle.Text, 600);
        stopLabel.Position = new Vector2(right - stopLabel.Size.X, 7);
    }

    private LineEdit CreateIndexField(float x, float width)
    {
        var field = new LineEdit
        {
            Position = new Vector2(x, 2),
            Size = new Vector2(width, 32),
            PlaceholderText = "index",
            Alignment = HorizontalAlignment.Center,
            MaxLength = 6,
            ContextMenuEnabled = false,
        };
        field.AddThemeFontOverride("font", UiStyle.GetFont(600));
        field.AddThemeFontSizeOverride("font_size", 15);
        field.AddThemeColorOverride("font_color", UiStyle.Text);
        field.AddThemeColorOverride("font_placeholder_color", UiStyle.SoftText);
        StyleBoxFlat normal = UiStyle.CreateBox(UiStyle.Field, 8, 4, 2);
        normal.SetBorderWidthAll(1);
        normal.BorderColor = UiStyle.Line;
        StyleBoxFlat focused = UiStyle.CreateBox(UiStyle.Field, 8, 4, 2);
        focused.SetBorderWidthAll(1);
        focused.BorderColor = UiStyle.Accent;
        field.AddThemeStyleboxOverride("normal", normal);
        field.AddThemeStyleboxOverride("focus", focused);
        field.TextChanged += _ => _isEdited = true;
        field.TextSubmitted += _ => Commit();

        // Also happens when the field is removed because the job has changed. Then it must not change anything any more.
        field.FocusExited += () => Callable.From(CommitIfShown).CallDeferred();
        return field;
    }

    /// <summary>Takes over what the player has typed. Without typing nothing happens, somebody else could have changed the value.</summary>
    public void Commit()
    {
        if (!_isEdited)
        {
            return;
        }

        double? typed = ReadField();
        _isEdited = false;
        if (typed is { } target)
        {
            SetTarget(target);
        }

        Refresh();
    }

    private void CommitIfShown()
    {
        if (IsInstanceValid(this) && IsInsideTree())
        {
            Commit();
        }
    }

    /// <returns>0 for an empty field, null if it is no number.</returns>
    private double? ReadField()
    {
        string raw = _indexField.Text.Trim().Replace(',', '.');
        if (raw.Length == 0)
        {
            return 0;
        }

        return double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) && double.IsFinite(value)
            ? Math.Clamp(Math.Round(value, 1), 0, 999)
            : null;
    }

    private void SetInterval(int interval)
    {
        Commit();
        ApplyChoice(interval, null);
    }

    private double GetRivalIndex()
    {
        string kind = _host.Game.State.Run?.Kind ?? GameData.GeneralKind;
        return _host.Game.GetRival(kind) is { } rival ? _host.Game.GetIndex(rival) : 0;
    }

    private double GetDefaultTargetBase()
    {
        double rival = GetRivalIndex();
        double raw = rival > 0 ? rival : _host.Game.State.Run?.LastTest?.Index ?? 0;
        return raw > 0 ? Math.Round(raw, 1) : 0;
    }

    private void StepTarget(double delta)
    {
        double current = (_isEdited ? ReadField() : null) ?? _getTargetIndex();
        double start = current > 0 ? current : GetDefaultTargetBase();
        double next = Math.Clamp(Math.Round(start + delta, 1), 0, 999);
        SetTarget(next);
    }

    private void SetTarget(double target)
    {
        _isEdited = false;
        ApplyChoice(null, target);
    }

    private void ApplyChoice(int? testEvery, double? targetIndex)
    {
        if (!_apply(testEvery, targetIndex))
        {
            _host.PlaySound("denied");
        }

        Refresh();
    }
}
