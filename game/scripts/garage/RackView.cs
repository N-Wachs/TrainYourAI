using Godot;
using TrainYourAI.Simulation.Hardware;

namespace TrainYourAI.Game.Garage;

/// <summary>
/// One server: a rack with five bays for modules, below them the power and the network unit. It is always open,
/// so its modules can be seen from the whole room. Empty bays have a cover, which comes off while the player works on the rack.
/// </summary>
public partial class RackView : MachineView
{
    private const float CoverSeconds = 0.35f;

    /// <summary>Every cable of the rack and the places it connects.</summary>
    private static readonly (string Model, string[] Ends)[] CableModels =
    [
        .. Enumerable.Range(0, Pc.BayCount).Select(bay => ($"srv_cable_power_{bay + 1}", new[] { PartKinds.Psu, PartView.GetBayKey(bay) })),
        .. Enumerable.Range(0, Pc.BayCount).Select(bay => ($"srv_cable_network_{bay + 1}", new[] { PartKinds.Network, PartView.GetBayKey(bay) })),
        ("srv_cable_power_network", [PartKinds.Psu, PartKinds.Network]),
        ("srv_cable_power_mains", [PartKinds.Psu]),
    ];

    private readonly Dictionary<string, Node3D> _slots = [];
    private readonly List<Cover> _covers = [];
    private readonly Dictionary<string, Node3D> _cables = [];
    private Node3D _model = null!;
    private Node3D _button = null!;
    private Vector3 _buttonPosition;
    private JobDisplay _display = null!;
    private ServerLights _lights = null!;
    private ServerLights _ring = null!;

    public RackView(Simulation.Game game, Pc pc) : base(game, pc)
    {
    }

    public RackView() : this(null!, Pc.CreateServer())
    {
    }

    public override bool HasCase => true;

    public override Basis WorkingBasis => GlobalBasis;

    public override Vector3 WorkingSize => new(0.60f, 1.88f, 0.87f);

    public override float WorkingFov => 50;

    public override (float Height, float Raised) WorkingShare => (0.65f, 0.13f);

    public override float WorkingLight => 0.5f;

    /// <summary>A module is long, all of it hangs in front of the rack.</summary>
    public override float DragDistance => WorkingSize.Z / 2 + 0.42f;

    public override Node3D Turner => _model;

    protected override double ExchangeSeconds => ModuleMotion.LeavingSeconds * 0.8;

    public override void _Ready()
    {
        _model = ServerMaterials.Load("rack");
        AddChild(_model);
        foreach (string key in Enumerable.Range(0, Pc.BayCount).Select(PartView.GetBayKey).Append(PartKinds.Psu).Append(PartKinds.Network))
        {
            string bay = $"{PartView.GetSlot(key) + 1}";
            string name = key switch
            {
                PartKinds.Psu => "Psu",
                PartKinds.Network => "Network",
                _ => bay,
            };
            _slots[key] = FindNode(name == bay ? $"Slot_Bay{bay}" : $"Slot_{name}");
            _covers.Add(new Cover(key, FindNode($"Cover_{name}")));
        }

        _button = FindNode("Power_Button");
        _buttonPosition = _button.Position;
        _display = new JobDisplay(new Vector2(0.218f, 0.050f), 0.021f) { Position = new Vector3(0, 0, 0.0008f) };
        FindNode("Label").AddChild(_display);
        _ring = new ServerLights(_model, name => name == "GlowRing");
        _lights = new ServerLights(_model, name => name != "GlowRing");
        DrawLayers.Set(_model, DrawLayers.Racks);
        base._Ready();
    }

    public override void PlaceInRoom() => Transform = GaragePlaces.GetRack(Index);

    /// <summary>The covers of the empty bays come off or are put on again.</summary>
    public override void SetOpen(bool isOpen)
    {
        if (IsOpen != isOpen && _covers.Any(cover => GetPart(cover.Key) == null))
        {
            GarageSounds.Play(isOpen ? "panel_open" : "panel_close", this);
        }

        base.SetOpen(isOpen);
    }

    public override void RequestPower()
    {
        Tween press = CreateTween();
        press.TweenProperty(_button, "position", _buttonPosition + new Vector3(0, 0, -0.003f), 0.06);
        press.TweenProperty(_button, "position", _buttonPosition, 0.12);
        base.RequestPower();
    }

    /// <summary>Modules fit into every bay, also into one that is in use.</summary>
    public override IEnumerable<string> GetKeysFor(PartId part) =>
        PartKinds.Modules.Contains(part.Kind) ? Enumerable.Range(0, Pc.Bays.Count).Select(PartView.GetBayKey) : [part.Kind];

    public override Node3D? FindPlace(string key) => _slots.GetValueOrDefault(key);

    public override void ShowJob(string job) => _display.ShowText(job == "" ? "" : $"{Title}\n{job}");

    public override void Step(double delta, bool isRunning, float heat)
    {
        base.Step(delta, isRunning, heat);
        bool hasMains = GetPart(PartKinds.Psu) != null && !Rules.State.IsFuseTripped;
        _ring.Set(isRunning ? 1 : hasMains ? 0.3f : 0);
        _lights.Set(isRunning ? 1 : 0);
        float speed = isRunning ? 0.7f + 0.6f * heat + (IsBusy ? 0.3f : 0) : 0;
        foreach (PartView view in Views)
        {
            view.Step((float)delta, speed, isRunning ? 1 : 0, IsBusy ? 0.9f : 0.08f, Time + view.Position.Y + 7 * PartView.GetSlot(view.Key));
        }

        foreach (Cover cover in _covers)
        {
            cover.Step((float)delta / CoverSeconds, IsOpen || GetPart(cover.Key) != null || IsLeaving(cover.Key));
        }
    }

    protected override IEnumerable<(string Key, PartId? Part)> GetWantedParts() =>
    [
        (PartKinds.Psu, Pc.Parts.GetValueOrDefault(PartKinds.Psu)),
        (PartKinds.Network, Pc.Parts.GetValueOrDefault(PartKinds.Network)),
        .. Pc.Bays.Select((module, bay) => (PartView.GetBayKey(bay), module)),
    ];

    protected override ViewMotion CreateMotion(PartView view, PartMotionType type, double delay) => new ModuleMotion(view, type, delay);

    protected override void AddedPart(PartView view, bool isAnimated) => DrawLayers.Set(view, DrawLayers.Racks);

    protected override Vector3 GetBodySize() => WorkingSize;

    /// <summary>The front plates lie a bit behind the posts, the place to use has to be in front of the body.</summary>
    protected override Vector3 FindPowerButton() => _buttonPosition with { Z = WorkingSize.Z / 2 };

    protected override void ShowChange(bool isAnimated)
    {
        if (!isAnimated)
        {
            _covers.ForEach(cover => cover.Jump(IsOpen || GetPart(cover.Key) != null));
        }
    }

    protected override bool TryConnectCables(bool isMoving)
    {
        bool isNew = false;
        foreach ((string name, string[] ends) in CableModels)
        {
            bool isConnected = ends.All(key => GetPart(key) is { } part && !IsMoving(part));
            if (isConnected && !_cables.ContainsKey(name))
            {
                _cables[name] = ServerMaterials.Load(name);
                DrawLayers.Set(_cables[name], DrawLayers.Racks);
                _model.AddChild(_cables[name]);
                isNew = true;
            }
            else if (_cables.TryGetValue(name, out Node3D? cable) && cable.Visible != isConnected)
            {
                cable.Visible = isConnected;
                isNew |= isConnected;
            }
        }

        return isNew;
    }

    protected override (string Loop, float Height) GetFanSound() => ("pc_fan_loop_big", 1);

    private Node3D FindNode(string name) => (Node3D)_model.FindChild(name, true, false);

    /// <summary>The plate in front of an empty bay.</summary>
    private sealed class Cover(string key, Node3D model)
    {
        private readonly Vector3 _position = model.Position;

        /// <summary>0 is closed, 1 is gone.</summary>
        private float _amount;

        public string Key { get; } = key;

        public void Step(float step, bool isOff)
        {
            float amount = Mathf.MoveToward(_amount, isOff ? 1 : 0, step);
            if (amount != _amount)
            {
                Show(amount);
            }
        }

        public void Jump(bool isOff) => Show(isOff ? 1 : 0);

        private void Show(float amount)
        {
            _amount = amount;
            model.Visible = amount < 1;
            float way = amount * amount;
            model.Transform = new Transform3D(Basis.FromEuler(new Vector3(0.5f * way, 0, 0)), _position + new Vector3(0, -0.10f, 0.28f) * way);
        }
    }
}
