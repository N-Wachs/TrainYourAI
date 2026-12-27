using Godot;

namespace TrainYourAI.Game;

/// <summary>Lies behind the text of a chat answer and shows its tokens while the switch for it is on.</summary>
public partial class TokenLayer : Control
{
    private readonly PcInterface _host;
    private readonly TokenPainter _painter;
    private bool _isShown;
    private int _count;

    public TokenLayer(PcInterface host, TokenPainter painter)
    {
        _host = host;
        _painter = painter;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public void ShowTokens(int count)
    {
        if (count != _count)
        {
            _count = count;
            QueueRedraw();
        }
    }

    public override void _Process(double delta)
    {
        if (_isShown != _host.ShowsTokens)
        {
            _isShown = _host.ShowsTokens;
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        if (_isShown)
        {
            _painter.Draw(this, _count);
        }
    }
}
