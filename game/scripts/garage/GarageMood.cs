using Godot;

namespace TrainYourAI.Game.Garage;

/// <summary>Everything in the room that follows the state: lamp, temperature, cooling, the LED board, humming and the light of big moments.</summary>
public partial class GarageMood(Simulation.Game game) : Node3D
{
    /// <summary>The hit in the sound of a new stage.</summary>
    private const double MomentDelay = 1.15;
    private const double MomentSeconds = 4.5;
    private const double WarningShare = 0.9;

    /// <summary>In degrees, at the upper end of the thermometer.</summary>
    private const float HighestTemperature = 60;

    private readonly Random _random = new();
    private GarageRoom _room = null!;
    private OmniLight3D _momentLight = null!;
    private AudioStreamPlayer3D? _hum;
    private AudioStreamPlayer3D? _ambience;
    private double _momentLeft;
    private double _flickerPause = 1;
    private double _flickerLeft;
    private double _slowPause;
    private bool _isNearLimit;
    private bool _wasLit = true;
    private int _coolingLevel = -1;

    public GarageMood() : this(null!)
    {
    }

    public LedBoard Board { get; } = new(game);

    public bool IsPowerOn { get; private set; } = true;

    public override void _Ready()
    {
        AddChild(Board);
        _momentLight = new OmniLight3D { LightEnergy = 0, Visible = false };
        AddChild(_momentLight);
        _hum = Sound.Instance?.CreateLoop("lamp_hum_loop", -14);
        if (_hum != null)
        {
            AddChild(_hum);
        }

        _ambience = Sound.Instance?.CreateLoop("garage_ambience_loop", -8);
        if (_ambience != null)
        {
            _ambience.Position = new Vector3(0, 1.4f, 0);
            AddChild(_ambience);
        }
    }

    /// <summary>Goes to another room, call it after the room is in the tree.</summary>
    public void PlaceInRoom(GarageRoom room)
    {
        _room = room;
        _coolingLevel = -1;
        _slowPause = 0;
        _wasLit = room.HasPower;
        Vector3 size = room.Plan.Size;
        _momentLight.Position = GaragePlaces.Monitor.Origin + new Vector3(0, 1.15f, 1.6f);
        _momentLight.OmniRange = size.Z - 1;
        if (_hum != null)
        {
            _hum.Position = room.Plan.Lamps[0].Position;
        }

        if (_ambience != null)
        {
            _ambience.UnitSize = 1.7f * size.Z;
        }

        Board.PlaceInRoom();
    }

    /// <summary>A new stage of the AI: coloured light through the whole garage.</summary>
    public void Celebrate()
    {
        _momentLeft = MomentDelay + MomentSeconds;
        Board.Flash(MomentDelay + MomentSeconds);
    }

    public void Step(double delta)
    {
        IsPowerOn = !game.State.IsFuseTripped;
        bool isLit = IsPowerOn && !IsFlickering(delta);
        if (IsPowerOn != _room.HasPower)
        {
            _wasLit = IsPowerOn;
            _room.SetPower(IsPowerOn);
        }
        else if (isLit != _wasLit)
        {
            _wasLit = isLit;
            _room.SetLamps(isLit);
        }

        if (_hum != null)
        {
            _hum.StreamPaused = !IsPowerOn;
        }

        if ((_slowPause -= delta) <= 0)
        {
            _slowPause = 0.2;
            _isNearLimit = game.UsedWatts >= game.FuseWatts * WarningShare;
            _room.SetTemperature((float)game.Temperature / HighestTemperature);
            if (_coolingLevel != game.State.CoolingLevel)
            {
                _coolingLevel = game.State.CoolingLevel;
                _room.SetCoolingLevel(_coolingLevel);
            }
        }

        Board.Step(delta, IsPowerOn);
        StepMoment(delta);
    }

    /// <summary>Close to the limit of the fuse the lamp goes out for a blink now and then.</summary>
    private bool IsFlickering(double delta)
    {
        if (!_isNearLimit)
        {
            _flickerPause = 1;
            _flickerLeft = 0;
            return false;
        }

        if (_flickerLeft > 0)
        {
            _flickerLeft -= delta;
            return true;
        }

        if ((_flickerPause -= delta) > 0)
        {
            return false;
        }

        _flickerPause = _random.Next(3) == 0 ? 0.09 : 2.5 + 5 * _random.NextDouble();
        _flickerLeft = 0.04 + 0.05 * _random.NextDouble();
        return true;
    }

    private void StepMoment(double delta)
    {
        if (_momentLeft <= 0)
        {
            return;
        }

        _momentLeft -= delta;
        // Dark while the sound rises, then bright at once and slowly out.
        float share = 1 - (float)Math.Clamp(_momentLeft / MomentSeconds, 0, 1);
        _momentLight.Visible = _momentLeft > 0 && _momentLeft < MomentSeconds;
        _momentLight.LightEnergy = 3.5f * Mathf.Min(1, share * 40) * (1 - share) * (1 - share);
        _momentLight.LightColor = Color.FromHsv((0.58f + share * 0.55f) % 1, 0.55f, 1);
    }
}
