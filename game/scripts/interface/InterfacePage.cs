using Godot;
using TrainYourAI.Simulation.Online;
using Rules = TrainYourAI.Simulation.Game;

namespace TrainYourAI.Game;

/// <summary>One page of the dock. Only the open page is refreshed.</summary>
public abstract partial class InterfacePage : Control
{
    public const float PageWidth = 1448;
    public const float PageHeight = 770;
    public const float Gap = 14;

    protected InterfacePage(PcInterface host)
    {
        Host = host;
        Game = host.Game;
        Size = new Vector2(PageWidth, PageHeight);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    protected PcInterface Host { get; }

    protected Rules Game { get; }

    /// <summary>Brings the page up to date, several times per second and after every command.</summary>
    public abstract void Refresh();

    /// <summary>
    /// What the player has chosen here, see <see cref="Choices"/>. Players with the same selection see the same thing at the same place,
    /// and a button with one of these names as <see cref="UiButton.PlaceName"/> shows the others who is there.
    /// </summary>
    public virtual string Selection => "";

    /// <summary>The player has just opened the page.</summary>
    public virtual void Open()
    {
    }
}
