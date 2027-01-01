using System.Runtime.CompilerServices;

namespace TrainYourAI.Game;

/// <summary>Plans a training, or shows the one that is running.</summary>
public partial class TrainingPage : InterfacePage
{
    private readonly Section _content;

    public TrainingPage(PcInterface host) : base(host)
    {
        _content = new Section(() => Game.State.Run is { } run ? $"run {RuntimeHelpers.GetHashCode(run)}" : "plan", Build);
        AddChild(_content);
    }

    /// <summary>The kind whose datasets are shown for adding. Everybody has an own one.</summary>
    public string ShownKind { get; set; } = "general";

    /// <summary>The plan itself is the same for everybody, only the shown kind can be different.</summary>
    public override string Selection => Game.State.Run != null ? "" : $"~kind:{ShownKind}";

    public override void Refresh() => _content.Refresh();

    private void Build(Section section)
    {
        if (Game.State.Run is { } run)
        {
            var rating = new RatingView(Host, run);
            section.AddChild(rating);
            section.Track(rating.Refresh);
            var tests = new TestView(Host, run) { Position = new Godot.Vector2(RatingView.ViewWidth + Gap, 0) };
            section.AddChild(tests);
            section.Track(tests.Refresh);
        }
        else
        {
            var view = new PlanView(Host, this);
            section.AddChild(view);
            section.Track(view.Refresh);
        }

        Ui.Appear(section, 0);
    }
}
