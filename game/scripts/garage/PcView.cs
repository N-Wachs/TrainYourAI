using Godot;
using TrainYourAI.Simulation.Hardware;

namespace TrainYourAI.Game.Garage;

/// <summary>One PC. Turns its open side to the room while the player works on it.</summary>
public partial class PcView : MachineView
{
    private static readonly SphereMesh ButtonShape = new() { Radius = 0.014f, Height = 0.028f };

    private Node3D _turner = null!;
    private Node3D _emptyPlace = null!;
    private PcCables _cables = null!;
    private Node3D? _panel;
    private Vector3 _panelPosition;
    private bool _mustPlacePanel;
    private float _openYaw;
    private double _openAmount;

    public PcView(Simulation.Game game, Pc pc) : base(game, pc)
    {
    }

    public PcView() : this(null!, new Pc())
    {
    }

    public override bool HasCase => GetPart(PartKinds.Case) != null;

    /// <summary>The open side is at -X of the case.</summary>
    public override Basis WorkingBasis
    {
        get
        {
            Basis open = GlobalBasis * new Basis(Vector3.Up, _openYaw);
            return new Basis(open.Z, open.Y, -open.X);
        }
    }

    public override Vector3 WorkingSize => new(CaseSize.Z, CaseSize.Y, CaseSize.X);

    public override float WorkingFov => 40;

    public override float WorkingLight => GetPart(PartKinds.Case) is { Part.Brand: 0 } pcCase && !(Index == 0 && pcCase.Part.Tier == 0) ? 1.0f : 0.42f;

    public override float DragDistance => CaseSize.X / 2 + 0.04f;

    public override Node3D Turner => _turner;

    protected override double ExchangeSeconds => PartMotion.LeavingSeconds * 0.85;

    /// <summary>Size of the case, of a small one if there is none yet.</summary>
    private Vector3 CaseSize => GetPart(PartKinds.Case)?.Box.Size ?? new Vector3(0.2f, 0.42f, 0.42f);

    public override void _Ready()
    {
        _turner = new Node3D();
        AddChild(_turner);
        _cables = new PcCables(this);
        _emptyPlace = CreateEmptyPlace();
        AddChild(_emptyPlace);
        base._Ready();
    }

    public override void PlaceInRoom()
    {
        Transform = GaragePlaces.GetPc(Index);
        _openYaw = GaragePlaces.GetOpenYaw(Index);
        _emptyPlace.GlobalBasis = WorkingBasis;
    }

    public override OutlineTarget BodyOutline => GetPart(PartKinds.Case) is { } pcCase ? new OutlineTarget(pcCase.Model) : new OutlineTarget(_emptyPlace);

    public override OutlineTarget ButtonOutline => new(this, ButtonShape, FindPowerButton());

    protected override void ChangedOpen()
    {
        if (HasCase)
        {
            GarageSounds.Play(IsOpen ? "panel_open" : "panel_close", this);
        }
    }

    public override IEnumerable<string> GetKeysFor(PartId part) => part.Kind == PartKinds.Gpu
        ? Enumerable.Range(0, Rules.CountGpuSlots(Pc)).Select(slot => PartView.GetKey(part.Kind, slot))
        : [part.Kind];

    public override Node3D? FindPlace(string key)
    {
        if (key == PartKinds.Case)
        {
            return _turner;
        }

        bool isInCase = key is PartKinds.Board or PartKinds.Psu or PartKinds.Ssd;
        if (GetPart(isInCase ? PartKinds.Case : PartKinds.Board) is not { } holder)
        {
            return null;
        }

        string name = key switch
        {
            PartKinds.Board => "Slot_Board",
            PartKinds.Psu => "Slot_Psu",
            PartKinds.Ssd => "Slot_Ssd",
            PartKinds.Cpu => "Slot_Cpu",
            PartKinds.Cooler => "Slot_Cooler",
            PartKinds.Ram => "Slot_Ram",
            _ when key.StartsWith(PartKinds.Gpu, StringComparison.Ordinal) => $"Slot_Gpu{PartView.GetSlot(key) + 1}",
            _ => throw new ArgumentException($"No place is known for {key}"),
        };
        return holder.FindNode(name) ?? holder;
    }

    /// <summary>The display at the front of the case is small, so the job gets two lines.</summary>
    public override void ShowJob(string job) => GetPart(PartKinds.Case)?.ShowText(job.Replace(": ", "\n"));

    public override void Step(double delta, bool isRunning, float heat)
    {
        StepOpening(delta);
        base.Step(delta, isRunning, heat);

        // Nobody sees the inside of a closed case without a window.
        bool isInsideVisible = _openAmount > 0.01 || Pc.Parts.GetValueOrDefault(PartKinds.Case) is { Brand: 1 };
        float light = !isRunning ? 0 : IsBusy ? 0.85f + 0.4f * Mathf.Sin((float)Time * 3.2f + Index) : 0.75f;
        float speed = isRunning ? 0.8f + 0.7f * heat + (IsBusy ? 0.25f : 0) : 0;
        foreach (PartView view in Views)
        {
            bool isCase = view.Key == PartKinds.Case;
            if (!isCase && view.GetParent() is Node3D slot)
            {
                slot.Visible = isInsideVisible;
            }

            if (isCase || isInsideVisible)
            {
                view.Step((float)delta, speed, light);
            }
        }
    }

    protected override IEnumerable<(string Key, PartId? Part)> GetWantedParts() => PartKinds.All.SelectMany(kind => kind == PartKinds.Gpu
        ? Pc.Gpus.Select((gpu, slot) => (PartView.GetKey(kind, slot), gpu))
        : [(kind, Pc.Parts.GetValueOrDefault(kind))]);

    protected override ViewMotion CreateMotion(PartView view, PartMotionType type, double delay) => new PartMotion(view, _turner, type, delay);

    protected override Vector3 GetBodySize() => HasCase ? CaseSize : new Vector3(0.5f, 0.2f, 0.5f);

    protected override Vector3 FindPowerButton()
    {
        if (GetPart(PartKinds.Case) is not { } view)
        {
            return Vector3.Zero;
        }

        // The old tower has it at the front, all others on the top at the front edge.
        return PartModels.GetFileName(view.Part, Index == 0) == "case_old"
            ? new Vector3(0.064f, 0.239f, view.Box.End.Z)
            : new Vector3(0.060f, view.Box.End.Y, view.Box.End.Z - 0.016f);
    }

    protected override void ShowChange(bool isAnimated)
    {
        _emptyPlace.Visible = !HasCase;
        if (!HasCase)
        {
            _panel = null;
        }

        _cables.Disconnect();
    }

    protected override bool TryConnectCables(bool isMoving) => !isMoving && _cables.ConnectIfPossible();

    protected override (string Loop, float Height) GetFanSound()
    {
        bool isBig = Pc.Gpus.Count(gpu => gpu != null) > 1 || Pc.Gpus.Any(gpu => gpu is { Tier: >= 5 });
        return (isBig ? "pc_fan_loop_big" : "pc_fan_loop", 0.2f);
    }

    protected override void AddedPart(PartView view, bool isAnimated)
    {
        if (view.Key == PartKinds.Case)
        {
            _panel = view.FindNode("Panel_Side");
            _panelPosition = _panel?.Position ?? Vector3.Zero;
            _mustPlacePanel = true;
        }

        if (view.Key == PartKinds.Cpu && isAnimated && GetPart(PartKinds.Cooler) is { } cooler)
        {
            AddMotion(cooler, PartMotionType.MakingRoom);
        }
    }

    private void StepOpening(double delta)
    {
        double target = IsOpen ? 1 : 0;
        if (_openAmount == target && !_mustPlacePanel)
        {
            return;
        }

        _mustPlacePanel = false;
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

    private Node3D CreateEmptyPlace()
    {
        var root = new Node3D();
        var material = new StandardMaterial3D { AlbedoColor = new Color("d2a92b"), Roughness = 0.8f };
        const float half = 0.25f;
        const float length = 0.12f;
        const float width = 0.015f;

        // The work mats in the workshop are 4 mm thick.
        const float height = 0.0055f;
        foreach (int x in new[] { -1, 1 })
        {
            foreach (int z in new[] { -1, 1 })
            {
                AddLine(new(x * (half - length / 2), height, z * half), new(length, 0.001f, width));
                AddLine(new(x * half, height, z * (half - length / 2)), new(width, 0.001f, length));
            }
        }

        root.AddChild(new Label3D
        {
            Text = Title,
            Font = UiStyle.GetFont(700),
            FontSize = 96,
            OutlineSize = 0,
            PixelSize = 0.0008f,
            Modulate = new Color("d2a92b"),
            Shaded = true,
            Position = new Vector3(0, height + 0.0015f, 0),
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
