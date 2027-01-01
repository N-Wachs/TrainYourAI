using Godot;
using TrainYourAI.Simulation.Hardware;

namespace TrainYourAI.Game.Garage;

/// <summary>
/// One machine in the garage, put together from the models of its parts. It always follows the state of the simulation:
/// parts that are new come in, parts that are gone leave. PcView and RackView know their own places and animations.
/// </summary>
public abstract partial class MachineView : Node3D
{
    public const double OpenSeconds = 0.9;

    private const float FanSoundDelay = 2;
    private const float SilentDb = -80;

    private readonly Dictionary<string, PartView> _views = [];
    private readonly List<ViewMotion> _motions = [];
    private PcBody _body = null!;
    private PowerButton _powerButton = null!;
    private bool _isOpenHere;
    private bool _isOpenElsewhere;
    private bool _isBuilt;
    private bool _hasNewParts;
    private AudioStreamPlayer3D? _fanSound;
    private float _fanVolume;
    private double _runningSeconds;

    protected MachineView(Simulation.Game game, Pc pc)
    {
        Rules = game;
        Pc = pc;
        Index = game.GetPlaceIndex(pc);
        Title = game.GetMachineName(pc);
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
    }

    public event Action<MachineView>? OpenRequested;

    public event Action<MachineView>? PowerRequested;

    public Pc Pc { get; }

    /// <summary>Number of the place, 0 for the first PC and for the first server.</summary>
    public int Index { get; }

    /// <summary>"PC 2" or "Server 1".</summary>
    public string Title { get; }

    /// <summary>False only for the empty place of a PC. A rack is always there.</summary>
    public abstract bool HasCase { get; }

    /// <summary>This or another player works on it or is just coming.</summary>
    public bool IsOpen { get; private set; }

    /// <summary>The player has already been asked whether the running machine should be switched off.</summary>
    public bool IsOpeningConfirmed { get; set; }

    /// <summary>Works on a training, an answer or a token right now. Decides about lights and sound.</summary>
    public bool IsBusy { get; set; }

    public IEnumerable<PartView> Views => _views.Values;

    // ---------- how the player works on it ----------

    /// <summary>Of an open machine: X to the right, Y up, Z towards the player in front of it.</summary>
    public abstract Basis WorkingBasis { get; }

    /// <summary>Of an open machine: width, height and depth as the player sees it.</summary>
    public abstract Vector3 WorkingSize { get; }

    /// <summary>In degrees. A rack is so high that the player would have to stand too far away with a narrow view.</summary>
    public abstract float WorkingFov { get; }

    /// <summary>Which part of the height of the picture it fills, and how far it is moved up to make room for the cards.</summary>
    public virtual (float Height, float Raised) WorkingShare => (0.59f, 0.125f);

    /// <summary>Brightness of the working light. Dark cases swallow more of it.</summary>
    public abstract float WorkingLight { get; }

    /// <summary>How far in front of the middle a part hangs while it is dragged.</summary>
    public abstract float DragDistance { get; }

    /// <summary>Everything that is inside moves with this node.</summary>
    public abstract Node3D Turner { get; }

    protected Simulation.Game Rules { get; }

    protected double Time { get; private set; }

    /// <summary>The machine under the crosshair, null if it is something else.</summary>
    public static MachineView? Find(IUsable? target) => target switch
    {
        PcBody body => body.View,
        PowerButton button => button.View,
        _ => null,
    };

    public override void _Ready()
    {
        _body = new PcBody(this, Rules);
        AddChild(_body);
        _powerButton = new PowerButton(this, Rules);
        AddChild(_powerButton);
        PlaceInRoom();
        Sync(false);
    }

    /// <summary>Goes to its place in the current room.</summary>
    public abstract void PlaceInRoom();

    public void RequestOpen() => OpenRequested?.Invoke(this);

    public virtual void RequestPower() => PowerRequested?.Invoke(this);

    /// <summary>For this player.</summary>
    public void SetOpen(bool isOpen)
    {
        _isOpenHere = isOpen;
        ShowOpen();
    }

    /// <summary>For the other players of a lobby. It closes when nobody works on it any more.</summary>
    public void SetOpenElsewhere(bool isOpen)
    {
        if (_isOpenElsewhere != isOpen)
        {
            _isOpenElsewhere = isOpen;
            ShowOpen();
        }
    }

    /// <summary>The whole machine, for its outline.</summary>
    public abstract OutlineTarget BodyOutline { get; }

    public abstract OutlineTarget ButtonOutline { get; }

    public bool IsMoving(PartView part) => _motions.Any(motion => motion.View == part);

    public PartView? GetPart(string key) => _views.GetValueOrDefault(key);

    /// <summary>The keys of all places for a part, also of those that are in use.</summary>
    public abstract IEnumerable<string> GetKeysFor(PartId part);

    /// <summary>The node a part belongs on, null as long as the part it is mounted on is missing.</summary>
    public abstract Node3D? FindPlace(string key);

    /// <summary>Makes the 3D parts equal to the state.</summary>
    public void Sync(bool isAnimated)
    {
        bool isChanged = false;
        foreach ((string key, PartId? wanted) in GetWantedParts())
        {
            isChanged |= SyncPart(key, wanted, isAnimated);
        }

        if (!isChanged && _isBuilt)
        {
            return;
        }

        _isBuilt = true;
        _hasNewParts = isAnimated;
        _body.Fit(HasCase, GetBodySize());
        _powerButton.Fit(HasCase, FindPowerButton());
        ShowChange(isAnimated);
        ConnectCables();
    }

    /// <summary>All parts that are still on their way arrive at once.</summary>
    public void FinishMotions()
    {
        foreach (ViewMotion motion in _motions)
        {
            motion.Finish();
        }

        _motions.Clear();
        ConnectCables();
    }

    /// <summary>What the machine does, on its own small display. Empty while it is off.</summary>
    public abstract void ShowJob(string job);

    /// <param name="isRunning">Has power, the fans turn.</param>
    /// <param name="heat">0 is cool, 1 far too hot.</param>
    public virtual void Step(double delta, bool isRunning, float heat)
    {
        Time += delta;
        bool hasArrived = false;
        foreach (ViewMotion motion in _motions.ToArray())
        {
            if (motion.Step(delta))
            {
                _motions.Remove(motion);
                hasArrived = true;
            }
        }

        if (hasArrived)
        {
            ConnectCables();
        }

        StepFanSound((float)delta, isRunning, isRunning && IsBusy, heat);
    }

    /// <summary>Every place with the part that belongs there, in the order in which they are built.</summary>
    protected abstract IEnumerable<(string Key, PartId? Part)> GetWantedParts();

    protected abstract ViewMotion CreateMotion(PartView view, PartMotionType type, double delay);

    /// <summary>How long a new part waits until the old one is out of the way.</summary>
    protected abstract double ExchangeSeconds { get; }

    /// <summary>What stops the player and can be used.</summary>
    protected abstract Vector3 GetBodySize();

    /// <summary>In the coordinates of the machine.</summary>
    protected abstract Vector3 FindPowerButton();

    /// <summary>It was closed and is open now, or the other way round.</summary>
    protected virtual void ChangedOpen()
    {
    }

    /// <summary>Parts were added or taken away.</summary>
    protected virtual void ShowChange(bool isAnimated)
    {
    }

    /// <summary>Called after every change and when a part has arrived. True if a cable was connected just now.</summary>
    protected abstract bool TryConnectCables(bool isMoving);

    protected abstract (string Loop, float Height) GetFanSound();

    protected virtual void AddedPart(PartView view, bool isAnimated)
    {
    }

    protected void AddMotion(PartView view, PartMotionType type, double delay = 0) => _motions.Add(CreateMotion(view, type, delay));

    private void ShowOpen()
    {
        bool isOpen = _isOpenHere || _isOpenElsewhere;
        if (IsOpen != isOpen)
        {
            IsOpen = isOpen;
            ChangedOpen();
        }
    }

    private void ConnectCables()
    {
        if (TryConnectCables(_motions.Count > 0) && _hasNewParts)
        {
            GarageSounds.Play("cable_click", this);
        }
    }

    /// <summary>True if something changed.</summary>
    private bool SyncPart(string key, PartId? wanted, bool isAnimated)
    {
        Node3D? place = wanted == null ? null : FindPlace(key);
        PartView? old = _views.GetValueOrDefault(key);
        if (old != null && old.Part == wanted && old.GetParent() == place)
        {
            return false;
        }

        if (old == null && (wanted == null || place == null))
        {
            return false;
        }

        if (old != null)
        {
            RemoveView(old, isAnimated);
        }

        if (wanted == null || place == null)
        {
            return true;
        }

        var view = new PartView(key, wanted, Rules.Parts.Get(wanted).Name, !Pc.IsServer && Index == 0);
        view.AddMouseBody();
        place.AddChild(view);
        _views[key] = view;
        if (isAnimated)
        {
            AddMotion(view, PartMotionType.Coming, old != null ? ExchangeSeconds : 0);
        }

        AddedPart(view, isAnimated);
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
        if (isAnimated)
        {
            view.SetOverlay(null);
            view.Reparent(Turner);
            AddMotion(view, PartMotionType.Leaving);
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

            (string loop, float height) = GetFanSound();
            _fanSound = Sound.Instance.CreateLoop(loop, SilentDb);
            _fanSound.Position = Vector3.Up * height;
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
}
