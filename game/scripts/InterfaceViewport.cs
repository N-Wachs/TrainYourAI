using Godot;

namespace TrainYourAI.Game;

/// <summary>
/// Draws the interface into a texture. Buttons only react to the mouse while the viewport believes that the mouse
/// is inside. The engine ends this by itself when the mouse leaves the window, so the state is tracked here.
/// </summary>
public partial class InterfaceViewport : SubViewport
{
    private bool _isMouseInside;

    public void SetMouseInside(bool isInside)
    {
        if (isInside == _isMouseInside)
        {
            return;
        }

        if (isInside)
        {
            NotifyMouseEntered();
        }
        else
        {
            NotifyMouseExited();
        }
    }

    public override void _Notification(int what)
    {
        if (what == NotificationVpMouseEnter)
        {
            _isMouseInside = true;
        }
        else if (what == NotificationVpMouseExit)
        {
            _isMouseInside = false;
        }
    }
}
