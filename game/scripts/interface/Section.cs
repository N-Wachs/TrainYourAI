using Godot;

namespace TrainYourAI.Game;

/// <summary>
/// A part of a page that builds itself again only when its key changes. Everything that changes often
/// is tracked instead: it only updates texts and bars.
/// </summary>
public partial class Section : Control
{
    private readonly Func<string> _getKey;
    private readonly Action<Section> _build;
    private readonly List<Action> _updates = [];
    private string? _key;

    public Section(Func<string> getKey, Action<Section> build)
    {
        _getKey = getKey;
        _build = build;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public void Track(Action update) => _updates.Add(update);

    public void Refresh()
    {
        string key = _getKey();
        if (key != _key)
        {
            _key = key;
            _updates.Clear();
            foreach (Node child in GetChildren())
            {
                RemoveChild(child);
                child.QueueFree();
            }

            _build(this);
        }

        foreach (Action update in _updates.ToArray())
        {
            update();
        }
    }

    public Section AddSection(Func<string> getKey, Action<Section> build)
    {
        var section = new Section(getKey, build);
        AddChild(section);
        Track(section.Refresh);
        return section;
    }
}
