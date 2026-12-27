using Godot;

namespace TrainYourAI.Game.Garage;

/// <summary>The round button at the front of a case. A bit bigger for the crosshair than it looks.</summary>
public partial class PowerButton(PcView view, Simulation.Game game) : StaticBody3D, IUsable
{
    public PcView View { get; } = view;

    private readonly CollisionShape3D _shape = new() { Shape = new BoxShape3D { Size = new Vector3(0.055f, 0.055f, 0.05f) } };

    public PowerButton() : this(null!, null!)
    {
    }

    public string? UseHint => View.Pc.IsOn
        ? $"Switch {View.Title} off"
        : game.GetPowerProblem(View.Pc) == null ? $"Switch {View.Title} on" : null;

    public string? Info => View.Pc.IsOn || game.GetPowerProblem(View.Pc) is not { } problem ? null : $"{View.Title}: {problem}";

    public override void _Ready()
    {
        CollisionMask = 0;
        AddChild(_shape);
    }

    public void Use() => View.RequestPower();

    public void Fit(bool hasCase, Vector3 position)
    {
        CollisionLayer = hasCase ? Layers.Usable : 0;
        Position = position;
    }
}
