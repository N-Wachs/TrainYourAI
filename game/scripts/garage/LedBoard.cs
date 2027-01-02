using Godot;
using TrainYourAI.Simulation.Texts;

namespace TrainYourAI.Game.Garage;

/// <summary>The board above the desk with the parameters of the running or the biggest model.</summary>
public partial class LedBoard : Node3D
{
    private const int Columns = 54;
    private const float Width = 1.36f;
    private const float NormalEnergy = 1.25f;
    private const double CountSeconds = 1.6;

    private readonly Simulation.Game _game;
    private SubViewport _viewport = null!;
    private DotDisplay _display = null!;
    private StandardMaterial3D _material = null!;
    private OmniLight3D _glow = null!;
    private double _shown;

    /// <summary>The number on the texture, no number at all before the first picture.</summary>
    private double _drawn = double.NaN;
    private double _from;
    private double _target;
    private double _countTime = CountSeconds;
    private double _flash;
    private double _blinkTime;

    public LedBoard(Simulation.Game game)
    {
        _game = game;
    }

    public LedBoard() : this(null!)
    {
    }

    /// <summary>A new power of ten, for example 100K.</summary>
    public event Action<double>? MilestoneReached;

    public string Text => _display.Text;

    public override void _Ready()
    {
        float height = Width * DotDisplay.Rows / Columns;
        _viewport = new SubViewport
        {
            Size = new Vector2I(Columns * 24, DotDisplay.Rows * 24),
            RenderTargetUpdateMode = SubViewport.UpdateMode.Once,
            Disable3D = true,
        };
        _display = new DotDisplay(Columns) { Size = _viewport.Size };
        _viewport.AddChild(_display);
        AddChild(_viewport);

        PlaceInRoom();
        _material = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoTexture = _viewport.GetTexture(),
            TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
        };
        AddChild(new MeshInstance3D
        {
            Mesh = new QuadMesh { Size = new Vector2(Width, height), Material = _material },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        _glow = new OmniLight3D
        {
            Position = new Vector3(0, 0, 0.25f),
            LightColor = new Color("ffab40"),
            LightEnergy = 0.25f,
            OmniRange = 1.6f,
        };
        AddChild(_glow);
        _shown = _target = FindParameters();
        ShowNumber(true);
    }

    public void PlaceInRoom() => Position = GarageRoom.LedBoardPlace.Origin + new Vector3(0, 0.022f, 0.0008f);

    public void Flash(double seconds) => _flash = Math.Max(_flash, seconds);

    public void Step(double delta, bool hasPower)
    {
        double wanted = FindParameters();
        if (wanted != _target)
        {
            if (wanted > _target && Math.Floor(Math.Log10(Math.Max(wanted, 1))) > Math.Floor(Math.Log10(Math.Max(_target, 1000))) && wanted >= 10_000)
            {
                Flash(3);
                MilestoneReached?.Invoke(Math.Pow(10, Math.Floor(Math.Log10(wanted))));
            }

            _from = _shown;
            _target = wanted;
            _countTime = 0;
        }

        if (_countTime < CountSeconds)
        {
            _countTime = Math.Min(CountSeconds, _countTime + delta);
            double share = 1 - Math.Pow(1 - _countTime / CountSeconds, 3);
            _shown = _countTime >= CountSeconds ? _target : _from + (_target - _from) * share;
        }

        bool isLit = hasPower;
        if (_flash > 0)
        {
            _flash -= delta;
            _blinkTime += delta;
            isLit = hasPower && _blinkTime % 0.36 < 0.24;
        }

        ShowNumber(isLit);
        float energy = !hasPower ? 0.1f : _flash > 0 ? 1.6f : NormalEnergy;
        _material.AlbedoColor = new Color(energy, energy, energy);
        _glow.LightEnergy = isLit ? 0.22f * energy : 0;
    }

    private double FindParameters() =>
        _game.State.Run?.Parameters ?? _game.State.FinishedModel?.Parameters ?? _game.State.Models.Select(model => model.Parameters).DefaultIfEmpty(0).Max();

    /// <summary>The texture is only drawn again when something changed.</summary>
    private void ShowNumber(bool isLit)
    {
        if (_shown == _drawn && isLit == _display.IsLit)
        {
            return;
        }

        _drawn = _shown;
        string text = NumberTexts.Parameters(_shown);
        if (text != _display.Text || isLit != _display.IsLit)
        {
            _display.Show(text, isLit);
            _viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
        }
    }
}
