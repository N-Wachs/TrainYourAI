using Godot;
using TrainYourAI.Simulation.Hardware;

namespace TrainYourAI.Game.Garage;

/// <summary>
/// One PC in the garage, put together from the models of its parts. It always follows the state of the simulation:
/// parts that are new slide in, parts that are gone slide out. Turns its open side to the room while the player works on it.
/// </summary>
public partial class PcView : Node3D
{
    public const double OpenSeconds = 0.9;

    private const float FanSoundDelay = 2;
    private const float SilentDb = -80;

    private readonly Simulation.Game _game;
    private readonly Pc _pc;
    private readonly Dictionary<string, PartView> _views = [];
    private readonly List<PartMotion> _motions = [];
    private readonly float _openYaw;
    private Node3D _turner = null!;
    private Node3D _emptyPlace = null!;
    private PcBody _body = null!;
    private PowerButton _powerButton = null!;
    private PcCables _cables = null!;
    private Node3D? _panel;
    private Vector3 _panelPosition;
    private double _openAmount;
    private double _time;
    private bool _isBuilt;
    private bool _hasNewParts;
    private AudioStreamPlayer3D? _fanSound;
    private float _fanVolume;
    private double _runningSeconds;

    public PcView(Simulation.Game game, Pc pc, int index)
    {
        _game = game;
        _pc = pc;
        Index = index;
        _openYaw = GaragePlaces.GetOpenYaw(index);
    }

    public PcView() : this(null!, new Pc(), 0)
    {
    }

    public event Action<PcView>? OpenRequested;

    public event Action<PcView>? PowerRequested;

    public int Index { get; }

    public Pc Pc => _pc;

    public string Title => $"PC {Index + 1}";

    public bool HasCase => _views.ContainsKey(PartKinds.Case);

    /// <summary>The side panel is off or on its way.</summary>
    public bool IsOpen { get; private set; }

    /// <summary>0 closed, 1 completely open.</summary>
    public double OpenAmount => _openAmount;

    public bool IsMoving(PartView part) => _motions.Any(motion => motion.View == part);

    public IEnumerable<PartView> Views => _views.Values;

    /// <summary>Of an open PC: X to the right, Y up, Z towards the player in front of it.</summary>
    public Basis WorkingBasis
    {
        get
        {
            Basis open = GlobalBasis * new Basis(Vector3.Up, _openYaw);
            return new Basis(open.Z, open.Y, -open.X);
        }
    }

    /// <summary>Everything that is inside moves with this node.</summary>
    public Node3D Turner => _turner;

    /// <summary>Size of the case, of a small one if there is none yet.</summary>
    public Vector3 CaseSize => _views.TryGetValue(PartKinds.Case, out PartView? view) ? view.Box.Size : new Vector3(0.2f, 0.42f, 0.42f);

    /// <summary>The player has already been asked whether the running PC should be switched off.</summary>
    public bool IsOpeningConfirmed { get; set; }

    public override void _Ready()
    {
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
        Transform = GaragePlaces.GetPc(Index);
        _turner = new Node3D();
        AddChild(_turner);
        _cables = new PcCables(this);
        _emptyPlace = CreateEmptyPlace();
        AddChild(_emptyPlace);
        _emptyPlace.GlobalBasis = WorkingBasis;
        _body = new PcBody(this, _game);
        AddChild(_body);
        _powerButton = new PowerButton(this, _game);
        AddChild(_powerButton);
        Sync(false);
    }

    public void RequestOpen() => OpenRequested?.Invoke(this);

    public void RequestPower() => PowerRequested?.Invoke(this);

    public void SetOpen(bool isOpen)
    {
        if (IsOpen != isOpen && HasCase)
        {
            GarageSounds.Play(isOpen ? "panel_open" : "panel_close", this);
        }

        IsOpen = isOpen;
    }

    public PartView? GetPart(string key) => _views.GetValueOrDefault(key);

    /// <summary>The node a part belongs on, null as long as the part it is mounted on is missing.</summary>
    public Node3D? FindSlot(string kind, int gpuSlot = 0)
    {
        if (kind == PartKinds.Case)
        {
            return _turner;
        }

        bool isInCase = kind is PartKinds.Board or PartKinds.Psu or PartKinds.Ssd;
        if (!_views.TryGetValue(isInCase ? PartKinds.Case : PartKinds.Board, out PartView? holder))
        {
            return null;
        }

        string name = kind switch
        {
            PartKinds.Board => "Slot_Board",
            PartKinds.Psu => "Slot_Psu",
            PartKinds.Ssd => "Slot_Ssd",
            PartKinds.Cpu => "Slot_Cpu",
            PartKinds.Cooler => "Slot_Cooler",
            PartKinds.Ram => "Slot_Ram",
            _ => $"Slot_Gpu{gpuSlot + 1}",
        };
        return holder.FindNode(name) ?? holder;
    }

    /// <summary>Makes the 3D parts equal to the state.</summary>
    public void Sync(bool isAnimated)
    {
        bool isChanged = false;
        foreach (string kind in PartKinds.All)
        {
            for (int slot = 0; slot < (kind == PartKinds.Gpu ? _pc.Gpus.Count : 1); slot++)
            {
                PartId? wanted = kind == PartKinds.Gpu ? _pc.Gpus[slot] : _pc.Parts.GetValueOrDefault(kind);
                isChanged |= SyncPart(kind, slot, wanted, isAnimated);
            }
        }

        if (!isChanged && _isBuilt)
        {
            return;
        }

        _isBuilt = true;
        _emptyPlace.Visible = !HasCase;
        _body.Fit(HasCase, CaseSize);
        _powerButton.Fit(HasCase, FindPowerButton());
        _cables.Disconnect();
        _hasNewParts = isAnimated;
    }

    /// <summary>All parts that are still on their way arrive at once.</summary>
    public void FinishMotions()
    {
        foreach (PartMotion motion in _motions)
        {
            motion.Finish();
        }

        _motions.Clear();
    }

    /// <summary>The small display at the front of the case.</summary>
    public void ShowText(string text)
    {
        if (GetPart(PartKinds.Case) is { } pcCase)
        {
            pcCase.ShowText(text);
        }
    }

    /// <param name="isRunning">Has power, the fans turn.</param>
    /// <param name="isBusy">Works on a training, a test or a rating.</param>
    /// <param name="heat">0 is cool, 1 far too hot.</param>
    public void Step(double delta, bool isRunning, bool isBusy, float heat)
    {
        _time += delta;
        StepOpening(delta);
        foreach (PartMotion motion in _motions.ToArray())
        {
            if (motion.Step(delta))
            {
                _motions.Remove(motion);
            }
        }

        // Nobody sees the inside of a closed case without a window.
        bool isInsideVisible = _openAmount > 0.01 || _pc.Parts.GetValueOrDefault(PartKinds.Case) is { Brand: 1 };
        float light = !isRunning ? 0 : isBusy ? 0.85f + 0.4f * Mathf.Sin((float)_time * 3.2f + Index) : 0.75f;
        foreach ((string key, PartView view) in _views)
        {
            if (key != PartKinds.Case && view.GetParent() is Node3D slot)
            {
                slot.Visible = isInsideVisible;
            }

            if (key == PartKinds.Case || isInsideVisible)
            {
                view.Step((float)delta, isRunning ? 0.8f + 0.7f * heat + (isBusy ? 0.25f : 0) : 0, light);
            }
        }

        if (_motions.Count == 0 && _cables.ConnectIfPossible() && _hasNewParts)
        {
            GarageSounds.Play("cable_click", this);
        }

        StepFanSound((float)delta, isRunning, isBusy, heat);
    }

    /// <summary>True if something changed.</summary>
    private bool SyncPart(string kind, int gpuSlot, PartId? wanted, bool isAnimated)
    {
        string key = PartView.GetKey(kind, gpuSlot);
        Node3D? slot = wanted == null ? null : FindSlot(kind, gpuSlot);
        PartView? old = _views.GetValueOrDefault(key);
        if (old != null && old.Part == wanted && old.GetParent() == slot)
        {
            return false;
        }

        if (old == null && (wanted == null || slot == null))
        {
            return false;
        }

        double delay = 0;
        if (old != null)
        {
            RemoveView(old, isAnimated);
            delay = isAnimated ? PartMotion.LeavingSeconds * 0.85 : 0;
        }

        if (wanted == null || slot == null)
        {
            return true;
        }

        PartView? cooler = kind == PartKinds.Cpu && isAnimated ? _views.GetValueOrDefault(PartKinds.Cooler) : null;
        var view = new PartView(key, wanted, _game.Parts.Get(wanted).Name, Index == 0);
        view.AddMouseBody();
        slot.AddChild(view);
        _views[key] = view;
        if (kind == PartKinds.Case)
        {
            _panel = view.FindNode("Panel_Side");
            _panelPosition = _panel?.Position ?? Vector3.Zero;
        }

        if (isAnimated)
        {
            _motions.Add(new PartMotion(view, _turner, PartMotionType.Coming, delay));
            if (cooler != null)
            {
                _motions.Add(new PartMotion(cooler, _turner, PartMotionType.MakingRoom, 0));
            }
        }

        return true;
    }

    private void RemoveView(PartView view, bool isAnimated)
    {
        // Whatever is mounted on this part goes with it and gets new views afterwards.
        foreach (PartView child in _views.Values.Where(other => other != view && view.IsAncestorOf(other)).ToArray())
        {
            _views.Remove(child.Key);
            _motions.RemoveAll(motion => motion.View == child);
        }

        _views.Remove(view.Key);
        _motions.RemoveAll(motion => motion.View == view);
        if (view.Key == PartKinds.Case)
        {
            _panel = null;
        }

        if (isAnimated)
        {
            view.SetOverlay(null);
            view.Reparent(_turner);
            _motions.Add(new PartMotion(view, _turner, PartMotionType.Leaving, 0));
        }
        else
        {
            view.GetParent().RemoveChild(view);
            view.QueueFree();
        }
    }

    /// <summary>The hum starts a moment after the button, when the sound of switching on is over.</summary>
    private void StepFanSound(float delta, bool isRunning, bool isBusy, float heat)
    {
        _runningSeconds = isRunning ? _runningSeconds + delta : 0;
        if (_fanSound == null)
        {
            if (_runningSeconds < FanSoundDelay || Sound.Instance == null)
            {
                return;
            }

            bool isBig = _pc.Gpus.Count(gpu => gpu != null) > 1 || _pc.Gpus.Any(gpu => gpu is { Tier: >= 5 });
            _fanSound = Sound.Instance.CreateLoop(isBig ? "pc_fan_loop_big" : "pc_fan_loop", SilentDb);
            _fanSound.Position = Vector3.Up * 0.2f;
            AddChild(_fanSound);
        }

        float wanted = _runningSeconds < FanSoundDelay ? 0 : 0.35f + (isBusy ? 0.2f : 0) + 0.25f * heat;
        _fanVolume = Mathf.MoveToward(_fanVolume, wanted, delta * 0.5f);
        _fanSound.VolumeDb = Mathf.LinearToDb(Mathf.Max(_fanVolume, 0.0001f));
        if (!isRunning && _fanVolume <= 0)
        {
            _fanSound.QueueFree();
            _fanSound = null;
        }
    }

    private void StepOpening(double delta)
    {
        double target = IsOpen ? 1 : 0;
        if (_openAmount == target && _turner.Rotation.Y == (float)target * _openYaw && _panel == null)
        {
            return;
        }

        _openAmount = Mathf.MoveToward(_openAmount, target, delta / OpenSeconds);
        float amount = (float)_openAmount;
        _turner.Rotation = new Vector3(0, Mathf.SmoothStep(0f, 0.65f, amount) * _openYaw, 0);
        if (_panel != null)
        {
            // Away from the case first, then to the side of the front.
            float away = Mathf.SmoothStep(0.35f, 0.65f, amount) * 0.09f;
            float aside = Mathf.SmoothStep(0.5f, 1f, amount) * 0.75f;
            _panel.Position = _panelPosition + new Vector3(-away, 0, aside);
            _panel.Visible = amount < 0.999f;
        }
    }

    /// <summary>In the coordinates of the PC.</summary>
    private Vector3 FindPowerButton()
    {
        if (!_views.TryGetValue(PartKinds.Case, out PartView? view))
        {
            return Vector3.Zero;
        }

        // The old tower has it at the front, all others on the top at the front edge.
        return PartModels.GetFileName(view.Part, Index == 0) == "case_old"
            ? new Vector3(0.064f, 0.239f, view.Box.End.Z)
            : new Vector3(0.060f, view.Box.End.Y, view.Box.End.Z - 0.016f);
    }

    private Node3D CreateEmptyPlace()
    {
        var root = new Node3D();
        var material = new StandardMaterial3D { AlbedoColor = new Color("d2a92b"), Roughness = 0.8f };
        const float half = 0.25f;
        const float length = 0.12f;
        const float width = 0.015f;
        foreach (int x in new[] { -1, 1 })
        {
            foreach (int z in new[] { -1, 1 })
            {
                AddLine(new(x * (half - length / 2), 0.0015f, z * half), new(length, 0.001f, width));
                AddLine(new(x * half, 0.0015f, z * (half - length / 2)), new(width, 0.001f, length));
            }
        }

        root.AddChild(new Label3D
        {
            Text = Title,
            Font = UiStyle.CreateFont(700),
            FontSize = 96,
            OutlineSize = 0,
            PixelSize = 0.0008f,
            Modulate = new Color("d2a92b"),
            Shaded = true,
            Position = new Vector3(0, 0.003f, 0),
            Rotation = new Vector3(-Mathf.Pi / 2, 0, 0),
        });
        return root;

        void AddLine(Vector3 position, Vector3 size) => root.AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = size, Material = material },
            Position = position,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }
}
