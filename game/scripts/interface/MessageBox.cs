using Godot;

namespace TrainYourAI.Game;

/// <summary>Small messages at the top right, one at a time.</summary>
public partial class MessageBox : Control
{
    private const double ShowSeconds = 4.5;
    private const double ShortSeconds = 1.4;

    private readonly Queue<(string Title, string Text)> _waiting = new();
    private Control? _shown;
    private double _shownFor;

    public MessageBox()
    {
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public void ShowMessage(string title, string text)
    {
        if (_waiting.Count > 4)
        {
            _waiting.Dequeue();
        }

        _waiting.Enqueue((title, text));
    }

    public override void _Process(double delta)
    {
        _shownFor += delta;
        if (_shown != null && _shownFor > (_waiting.Count > 0 ? ShortSeconds : ShowSeconds))
        {
            _shown.QueueFree();
            _shown = null;
        }

        if (_shown == null && _waiting.TryDequeue(out var message))
        {
            _shownFor = 0;
            Panel panel = Ui.AddPanel(this, 1276, 6, 316, 64, UiStyle.Raised, 12);
            Ui.AddPanel(panel, 0, 10, 5, 44, UiStyle.Gold, 2);
            Ui.AddText(panel, message.Title, 18, 8, 288, 16, null, 600);
            Ui.AddText(panel, message.Text, 18, 32, 288, 15, UiStyle.SoftText);
            panel.Modulate = new Color(1, 1, 1, 0);
            panel.Position += new Vector2(30, 0);
            Tween tween = panel.CreateTween().SetParallel();
            tween.TweenProperty(panel, "modulate:a", 1f, 0.15);
            tween.TweenProperty(panel, "position:x", 1276f, 0.2).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            _shown = panel;
        }
    }
}
