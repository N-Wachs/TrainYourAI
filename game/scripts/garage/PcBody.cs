using Godot;
using TrainYourAI.Simulation.Hardware;

namespace TrainYourAI.Game.Garage;

/// <summary>A case or a rack as an object to use: E opens it, F is the power button. Also the empty place where a case is still missing.</summary>
public partial class PcBody(MachineView view, Simulation.Game game) : StaticBody3D, IUsable
{
    private readonly CollisionShape3D _shape = new();

    public PcBody() : this(null!, null!)
    {
    }

    public MachineView View { get; } = view;

    public string? UseHint
    {
        get
        {
            if (!View.HasCase)
            {
                return game.State.Inventory.Any(part => part.Kind == PartKinds.Case) ? $"Build {View.Title} here" : null;
            }

            return View.IsOpeningConfirmed ? $"Press again: switch {View.Title} off and open it" : $"Open {View.Title}";
        }
    }

    /// <summary>An empty rack cannot be switched on, what is missing is already in the line above.</summary>
    public string? SecondHint => !View.HasCase || View.Pc is { IsServer: true, IsComplete: false } ? null : View.Pc.IsOn ? "Switch off" : "Switch on";

    public override void _Ready()
    {
        CollisionMask = 0;
        AddChild(_shape);
    }

    public void Use() => View.RequestOpen();

    public void UseSecond() => View.RequestPower();

    public void Fit(bool hasCase, Vector3 size)
    {
        CollisionLayer = hasCase ? Layers.Solid : Layers.Usable;
        _shape.Shape = new BoxShape3D { Size = size };
        _shape.Position = Vector3.Up * size.Y / 2;
    }
}
