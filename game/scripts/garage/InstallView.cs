using Godot;
using TrainYourAI.Simulation.Hardware;

namespace TrainYourAI.Game.Garage;

/// <summary>
/// Working on an open PC or a rack: the camera moves in front of it, spare parts lie below as cards.
/// Choose a part, click the glowing place. Click an installed part to take it out.
/// </summary>
public partial class InstallView : CanvasLayer
{
    /// <summary>From this number of machines on there is an electric screwdriver.</summary>
    public const int PcsForScrewdriver = 4;

    private const double ScrewdriverSeconds = 0.3;
    private const float DragStart = 16;

    private readonly Simulation.Game _game;
    private readonly Dictionary<string, PartView> _targets = [];
    private readonly List<PartView> _ghosts = [];

    /// <summary>In the open machine and in the inventory when a change was shown last, only for <see cref="Follow"/>.</summary>
    private readonly List<PartId> _shownParts = [];
    private readonly StandardMaterial3D _ghostMaterial = CreateGhost(new Color("5f8cff"));
    private readonly StandardMaterial3D _replaceMaterial = CreateGlow(new Color("7ea2ff"));
    private readonly StandardMaterial3D _hoverMaterial = CreateGlow(new Color("ffffff"));

    private Camera3D _camera = null!;
    private OmniLight3D _light = null!;
    private InstallPanel _panel = null!;
    private MachineView? _view;
    private Camera3D? _playerCamera;
    private PartView? _hovered;
    private PartView? _dragged;
    private PartId? _chosen;
    private Vector2 _dragOrigin;
    private Vector2 _sway;
    private Vector2 _mouse;
    private double _progress;
    private double _time;
    private double _screwdriverPause;
    private double _messageSeconds;
    private bool _isLeaving;
    private bool _isDragging;
    private bool _switchesOnAfterwards;

    public InstallView(Simulation.Game game)
    {
        _game = game;
    }

    public InstallView() : this(null!)
    {
    }

    /// <summary>The player has the control again. True if the machine should be switched on now.</summary>
    public event Action<MachineView, bool>? Left;

    /// <summary>A part was installed or taken out.</summary>
    public event Action? Changed;

    public bool IsActive => _view != null;

    /// <summary>False again as soon as the player turns away, while the camera is still on its way back.</summary>
    public bool IsWorking => _view != null && !_isLeaving;

    public MachineView? View => _view;

    public Camera3D Camera => _camera;

    /// <summary>Key of the part or place under the mouse.</summary>
    public string? Hovered => _hovered != null && IsInstanceValid(_hovered) ? _hovered.Key : null;

    /// <summary>The camera has arrived.</summary>
    public bool IsReady { get; private set; }

    public PartId? Chosen => _chosen;

    public bool HasScrewdriver => _game.State.Pcs.Count >= PcsForScrewdriver;

    public override void _Ready()
    {
        Layer = 1;
        _camera = new Camera3D { Near = 0.03f, PhysicsInterpolationMode = Node.PhysicsInterpolationModeEnum.Off };
        AddChild(_camera);
        _light = new OmniLight3D
        {
            Position = new Vector3(-0.22f, 0.26f, 0.05f),
            LightColor = new Color("fff3e2"),
            LightEnergy = 0,
            OmniAttenuation = 0.8f,
            LightSize = 0.02f,
            ShadowEnabled = true,
            Visible = false,
        };
        _camera.AddChild(_light);
        _panel = new InstallPanel { Visible = false };
        AddChild(_panel);
        _panel.CardPressed += PressCard;
        _panel.CardDragged += DragCard;
        _panel.CardReleased += ReleaseCard;
    }

    public void Enter(MachineView view, Camera3D playerCamera)
    {
        if (IsActive)
        {
            return;
        }

        _view = view;
        _playerCamera = playerCamera;
        _progress = 0;
        _isLeaving = false;
        _switchesOnAfterwards = false;
        _chosen = null;
        _sway = Vector2.Zero;
        _messageSeconds = 0;
        view.SetOpen(true);
        // It has to reach the lowest part from the place of the camera.
        _light.OmniRange = GetWorkingDistance(GetAspect()) + 1.2f;
        // A rack is seen straight from the front, so the shadows would only cost time.
        _light.ShadowEnabled = !view.Pc.IsServer;
        _light.Visible = true;
        PlaceCamera();
        _camera.MakeCurrent();
    }

    public void Leave(bool switchesOn = false)
    {
        if (!IsActive || _isLeaving)
        {
            return;
        }

        _isLeaving = true;
        _switchesOnAfterwards = switchesOn;
        IsReady = false;
        StopDragging();
        SetHovered(null);
        _chosen = null;
        ClearTargets();
        _panel.Visible = false;
        _view!.FinishMotions();
        _view.SetOpen(false);
        MouseCapture.Set(true);
    }

    /// <summary>Without the way back, for example because everything moves into another garage.</summary>
    public void LeaveAtOnce()
    {
        if (!IsActive)
        {
            return;
        }

        Leave();
        Finish();
    }

    /// <summary>Somebody else has changed something, or the host has answered. Only redraws if the open machine is different now.</summary>
    public void Follow()
    {
        if (!IsReady)
        {
            return;
        }

        if (!GetParts().SequenceEqual(_shownParts))
        {
            RememberParts();
            _view!.Sync(true);
            Refresh();
        }
    }

    private IEnumerable<PartId> GetParts() => _view!.Pc.AllParts.Concat(_game.State.Inventory);

    private void RememberParts()
    {
        _shownParts.Clear();
        _shownParts.AddRange(GetParts());
    }

    /// <summary>The state changed from outside, for example by a delivery.</summary>
    public void Refresh()
    {
        if (!IsReady)
        {
            return;
        }

        if (_chosen != null && !_game.State.Inventory.Contains(_chosen))
        {
            _chosen = null;
        }

        _panel.ShowMachine(_view!, _game);
        _panel.ShowCards(_view!, _game, _chosen);
        ShowTargets();
        ShowKeys();
        ShowDefaultMessage();
    }

    /// <summary>Where a glowing place or an installed part is on the window, in the coordinates of the root viewport.</summary>
    public Vector2? FindOnWindow(string key)
    {
        PartView? view = _targets.GetValueOrDefault(key) ?? _view?.GetPart(key);
        return view == null ? null : _camera.UnprojectPosition(view.GlobalTransform * view.Box.GetCenter());
    }

    public Vector2? FindCard(PartId part) => _panel.FindCard(part);

    public override void _Input(InputEvent inputEvent)
    {
        if (IsReady && inputEvent is InputEventMouse mouse)
        {
            _mouse = mouse.Position;
        }
    }

    public override void _UnhandledInput(InputEvent inputEvent)
    {
        if (!IsReady)
        {
            return;
        }

        if (inputEvent is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } click)
        {
            GetViewport().SetInputAsHandled();
            ClickAt(click.Position);
        }
        else if (inputEvent.IsActionPressed(InputActions.UseSecond))
        {
            GetViewport().SetInputAsHandled();
            if (!_view!.HasCase || _game.GetPowerProblem(_view.Pc) is not { } problem)
            {
                Leave(_view.HasCase);
            }
            else
            {
                ShowProblem(problem);
            }
        }
    }

    public override void _Process(double delta)
    {
        if (_view == null)
        {
            return;
        }

        _time += delta;
        if (!IsReady)
        {
            _progress = Mathf.Clamp(_progress + (_isLeaving ? -delta : delta) / MachineView.OpenSeconds, 0, 1);
        }

        PlaceCamera();
        _light.LightEnergy = _view.WorkingLight * (float)_progress;
        if (_isLeaving && _progress <= 0)
        {
            Finish();
            return;
        }

        if (!_isLeaving && !IsReady && _progress >= 1)
        {
            _mouse = GetViewport().GetVisibleRect().Size / 2;
            IsReady = true;
            _panel.Visible = true;
            MouseCapture.Set(false);
            Refresh();
        }

        if (IsReady)
        {
            StepWork(delta);
        }
    }

    private void Finish()
    {
        MachineView view = _view!;
        _playerCamera!.MakeCurrent();
        _light.Visible = false;
        _view = null;
        Left?.Invoke(view, _switchesOnAfterwards);
    }

    private void StepWork(double delta)
    {
        float pulse = 0.5f + 0.5f * Mathf.Sin((float)_time * 4.5f);
        _ghostMaterial.AlbedoColor = new Color(_ghostMaterial.AlbedoColor, 0.40f + 0.45f * pulse);
        _replaceMaterial.AlbedoColor = new Color(_replaceMaterial.AlbedoColor, 0.10f + 0.20f * pulse);
        _hoverMaterial.AlbedoColor = new Color(_hoverMaterial.AlbedoColor, 0.10f);
        if (_messageSeconds > 0 && (_messageSeconds -= delta) <= 0)
        {
            ShowDefaultMessage();
        }

        if (_isDragging)
        {
            PlaceDragged();
        }

        UpdateHover();
        if (HasScrewdriver && Input.IsActionPressed(InputActions.InstallAll))
        {
            _screwdriverPause -= delta;
            if (_screwdriverPause <= 0)
            {
                _screwdriverPause = ScrewdriverSeconds;
                InstallNext();
            }
        }
        else
        {
            _screwdriverPause = 0;
        }
    }

    // ---------- mouse ----------

    private void ClickAt(Vector2 position)
    {
        List<PartView> hits = FindParts(position);
        if (_chosen != null && hits.FirstOrDefault(hit => _targets.ContainsValue(hit)) is { } target)
        {
            InstallAt(target.Key);
            return;
        }

        if (hits.FirstOrDefault(hit => !_ghosts.Contains(hit)) is { } part)
        {
            // A double click must not take out again what has just been put in.
            if (!_view!.IsMoving(part))
            {
                TakeOut(part);
            }
        }
        else if (_chosen != null)
        {
            _chosen = null;
            Refresh();
        }
    }

    private void PressCard(PartId part)
    {
        _dragOrigin = _mouse;
        if (_game.GetInstallProblem(_view!.Pc, part) is { } problem)
        {
            _chosen = null;
            Refresh();
            ShowProblem(problem);
            return;
        }

        // A second click on the card is enough if there is only one place.
        if (_chosen == part && _targets.Count == 1)
        {
            InstallAt(_targets.Keys.First());
            return;
        }

        _chosen = part;
        GarageSounds.Play("part_pick");
        Refresh();
    }

    private void DragCard(PartId part)
    {
        if (_chosen != part || _isDragging || _mouse.DistanceTo(_dragOrigin) < DragStart)
        {
            return;
        }

        _isDragging = true;
        _dragged = new PartView("dragged", part, "", false);
        _view!.Turner.AddChild(_dragged);
        PlaceDragged();
    }

    private void ReleaseCard(PartId part)
    {
        if (!_isDragging)
        {
            return;
        }

        StopDragging();
        PartView? target = FindParts(_mouse).FirstOrDefault(hit => _targets.ContainsValue(hit));
        if (target != null && _chosen == part)
        {
            InstallAt(target.Key);
        }
    }

    private void StopDragging()
    {
        _isDragging = false;
        _dragged?.QueueFree();
        _dragged = null;
    }

    /// <summary>The dragged part hangs in front of the open side, under the mouse.</summary>
    private void PlaceDragged()
    {
        Vector3 normal = _view!.WorkingBasis.Z;
        var plane = new Plane(normal, _view.GlobalPosition + normal * _view.DragDistance);
        if (plane.IntersectsRay(_camera.ProjectRayOrigin(_mouse), _camera.ProjectRayNormal(_mouse)) is { } point)
        {
            Transform3D transform = _view.Turner.GlobalTransform;
            transform.Origin = point - transform.Basis * _dragged!.Box.GetCenter();
            _dragged.GlobalTransform = transform;
        }
    }

    private void UpdateHover()
    {
        bool isOverPanel = GetViewport().GuiGetHoveredControl() != null;
        List<PartView> hits = isOverPanel ? [] : FindParts(_mouse);
        PartView? target = _chosen == null ? null : hits.FirstOrDefault(hit => _targets.ContainsValue(hit));
        PartView? part = target ?? hits.FirstOrDefault(hit => !_ghosts.Contains(hit) && !_view!.IsMoving(hit));
        if (part?.Key == PartKinds.Case && target == null && _view!.Pc.AllParts.Count() > 1)
        {
            part = null;
        }

        SetHovered(part);
        if (part == null || _isDragging)
        {
            _panel.ShowTip(null);
        }
        else if (target != null)
        {
            bool isReplacing = !_ghosts.Contains(target);
            _panel.ShowTip(_game.Parts.Get(_chosen!).Name, isReplacing ? $"Click to replace the {_game.Parts.Get(target.Part).Name}" : "Click to install", _mouse);
        }
        else
        {
            PartInfo info = _game.Parts.Get(part.Part);
            _panel.ShowTip(info.Name, PartTexts.GetValue(info) + ", click to take out", _mouse);
        }
    }

    private void SetHovered(PartView? part)
    {
        if (_hovered == part)
        {
            return;
        }

        if (_hovered != null && IsInstanceValid(_hovered) && !_ghosts.Contains(_hovered))
        {
            _hovered.SetOverlay(_targets.ContainsValue(_hovered) ? _replaceMaterial : null);
        }

        _hovered = part;
        if (part != null && !_ghosts.Contains(part) && !_targets.ContainsValue(part))
        {
            part.SetOverlay(_hoverMaterial);
        }
    }

    /// <summary>Everything under the mouse from front to back, the case itself last.</summary>
    private List<PartView> FindParts(Vector2 position)
    {
        var found = new List<PartView>();
        var excluded = new Godot.Collections.Array<Rid>();
        Vector3 start = _camera.ProjectRayOrigin(position);
        Vector3 end = start + _camera.ProjectRayNormal(position) * 8;
        PhysicsDirectSpaceState3D space = _camera.GetWorld3D().DirectSpaceState;
        while (found.Count < 12)
        {
            var query = PhysicsRayQueryParameters3D.Create(start, end, Layers.Parts, excluded);
            Godot.Collections.Dictionary hit = space.IntersectRay(query);
            if (hit.Count == 0)
            {
                break;
            }

            excluded.Add(hit["rid"].AsRid());
            if (hit["collider"].AsGodotObject() is PartBody { View: var view } && (_ghosts.Contains(view) || _view!.Views.Contains(view)))
            {
                found.Add(view);
            }
        }

        return [.. found.OrderBy(view => view.Key == PartKinds.Case)];
    }

    // ---------- parts ----------

    private void InstallAt(string key)
    {
        InstallPart(_chosen!, PartView.GetSlot(key));
    }

    /// <param name="slot">GPU slot or bay, -1 if there is only one place.</param>
    private void InstallPart(PartId part, int slot)
    {
        ClearTargets();
        Pc pc = _view!.Pc;
        if (!_game.Install(pc, part, slot))
        {
            ShowProblem(_game.GetInstallProblem(pc, part) ?? "This does not fit");
            return;
        }

        // Several of the same kind go one after the other into the free places.
        // For a guest the part only leaves the inventory with the next update.
        int onTheWay = _game.IsCopy ? 1 : 0;
        bool hasMore = _game.State.Inventory.Count(other => other == part) > onTheWay && (pc.IsServer
            ? PartKinds.Modules.Contains(part.Kind) && pc.Bays.Count(bay => bay == null) > onTheWay
            : part.Kind == PartKinds.Gpu && pc.Gpus.Take(_game.CountGpuSlots(pc)).Count(gpu => gpu == null) > onTheWay);
        _chosen = hasMore ? part : null;
        ShowChange();
        if (pc.IsComplete && _game.GetPowerProblem(pc) == null)
        {
            ShowMessage(pc.IsServer ? "The server is ready. Switch it on with F" : "The PC is complete. Close it and switch it on with F", 6);
        }
    }

    private void TakeOut(PartView part)
    {
        string kind = part.Part.Kind;
        int slot = Math.Max(0, PartView.GetSlot(part.Key));
        if (kind == PartKinds.Case && _view!.Pc.AllParts.Count() > 1)
        {
            return;
        }

        string name = _game.Parts.Get(part.Part).Name;
        ClearTargets();
        if (!_game.Remove(_view!.Pc, kind, slot))
        {
            ShowTargets();
            ShowProblem(PartTexts.GetRemoveProblem(_view.Pc, kind));
            return;
        }

        ShowChange();
        ShowMessage($"{name} taken out", 2.5);
    }

    private void ShowChange()
    {
        SetHovered(null);
        _messageSeconds = 0;
        RememberParts();
        _view!.Sync(true);
        Changed?.Invoke();
        Refresh();
    }

    /// <summary>The electric screwdriver: the next part that is missing or better than the one in the PC.</summary>
    private void InstallNext()
    {
        Pc pc = _view!.Pc;
        foreach (string kind in pc.IsServer ? PartKinds.OfServers : PartKinds.All)
        {
            foreach (PartId part in _game.State.Inventory.Where(part => part.Kind == kind && part.Form == pc.Form).OrderByDescending(part => part.Tier))
            {
                if (_game.GetInstallProblem(pc, part) != null || FindUseful(pc, part) is not { } slot)
                {
                    continue;
                }

                if (!pc.IsServer)
                {
                    GarageSounds.Play("screw", _view, 1.5f);
                }

                InstallPart(part, slot);
                return;
            }
        }

        if (_messageSeconds <= 0)
        {
            ShowMessage("Everything useful is installed", 1.5);
        }
    }

    /// <summary>The slot or bay in which a part would be better than now, null if there is none.</summary>
    private int? FindUseful(Pc pc, PartId part)
    {
        if (pc.IsServer && PartKinds.Modules.Contains(part.Kind))
        {
            int emptyBay = pc.Bays.IndexOf(null);
            int weakestBay = Enumerable.Range(0, pc.Bays.Count).Where(bay => pc.Bays[bay]?.Kind == part.Kind && pc.Bays[bay]!.Tier < part.Tier)
                .OrderBy(bay => pc.Bays[bay]!.Tier).DefaultIfEmpty(-1).First();
            return emptyBay >= 0 ? emptyBay : weakestBay >= 0 ? weakestBay : null;
        }

        if (part.Kind != PartKinds.Gpu)
        {
            return !pc.Parts.TryGetValue(part.Kind, out PartId? old) || old.Tier < part.Tier ? -1 : null;
        }

        int[] slots = [.. Enumerable.Range(0, _game.CountGpuSlots(pc))];
        int free = slots.Where(slot => pc.Gpus[slot] == null).DefaultIfEmpty(-1).First();
        if (free >= 0)
        {
            return free;
        }

        int weakest = slots.MinBy(slot => pc.Gpus[slot]!.Tier);
        return pc.Gpus[weakest]!.Tier < part.Tier ? weakest : null;
    }

    private void ShowTargets()
    {
        ClearTargets();
        if (_chosen is not { } part || _game.GetInstallProblem(_view!.Pc, part) != null)
        {
            return;
        }

        foreach (string key in _view.GetKeysFor(part))
        {
            if (_view.GetPart(key) is { } installed)
            {
                installed.SetOverlay(_replaceMaterial);
                _targets[key] = installed;
            }
            else if (_view.FindPlace(key) is { } place)
            {
                var ghost = new PartView(key, part, "", false);
                ghost.SetOnlyMaterial(_ghostMaterial);
                ghost.AddMouseBody();
                place.AddChild(ghost);
                _ghosts.Add(ghost);
                _targets[key] = ghost;
            }
        }
    }

    private void ClearTargets()
    {
        foreach (PartView view in _targets.Values.Where(IsInstanceValid))
        {
            if (_ghosts.Contains(view))
            {
                view.QueueFree();
            }
            else
            {
                view.SetOverlay(null);
            }
        }

        _hovered = null;
        _targets.Clear();
        _ghosts.Clear();
    }

    // ---------- display ----------

    private void ShowKeys()
    {
        var keys = new List<(string, string)> { ("Right click", "Back") };
        if (_view!.HasCase)
        {
            keys.Add(("F", _view.Pc.IsServer ? "Switch on" : "Close and switch on"));
        }

        if (HasScrewdriver)
        {
            keys.Add(("R", "Hold: install all"));
        }

        _panel.ShowKeys(keys);
    }

    private void ShowDefaultMessage()
    {
        if (_messageSeconds > 0)
        {
            return;
        }

        Pc pc = _view!.Pc;
        string? text = _chosen != null ? "Click the glowing place or drag the part there"
            : !_view.HasCase ? "Every PC starts with a case, choose one below"
            : _game.State.Inventory.Any(part => part.Form == pc.Form) ? $"Choose a {GetPartWord(pc)} below, or click an installed one to take it out"
            : pc.IsComplete ? $"Click a {GetPartWord(pc)} to take it out"
            : "Missing: " + string.Join(", ", pc.MissingKinds.Select(kind => _game.Data.GetKind(kind, pc.Form).Name));
        _panel.ShowMessage(text);
    }

    private static string GetPartWord(Pc pc) => pc.IsServer ? "module" : "part";

    private void ShowProblem(string text)
    {
        GarageSounds.Play("denied");
        ShowMessage(text, 3, true);
    }

    private void ShowMessage(string text, double seconds, bool isProblem = false)
    {
        _panel.ShowMessage(text, isProblem);
        _messageSeconds = seconds;
    }

    private void PlaceCamera()
    {
        Vector2 windowSize = GetViewport().GetVisibleRect().Size;
        Vector2 mouse = IsReady ? (_mouse / windowSize * 2 - Vector2.One).Clamp(-Vector2.One, Vector2.One) : Vector2.Zero;
        _sway = _sway.Lerp(mouse, 0.06f);

        Transform3D end = GetWorkingPosition(GetAspect());
        float eased = Mathf.SmoothStep(0f, 1f, (float)_progress);
        _camera.Fov = Mathf.Lerp(_playerCamera!.Fov, _view!.WorkingFov, eased);
        _camera.GlobalTransform = _playerCamera.GlobalTransform.InterpolateWith(end, eased);
    }

    private float GetAspect()
    {
        Vector2 windowSize = GetViewport().GetVisibleRect().Size;
        return windowSize.X / windowSize.Y;
    }

    /// <summary>In front of the open side, a little from above. The cards need the lower part of the picture.</summary>
    private Transform3D GetWorkingPosition(float aspect)
    {
        float viewHeight = GetViewHeight(aspect);
        float distance = GetWorkingDistance(aspect);
        // The same way of the camera to the side, whether it stands near or far away.
        float turn = Mathf.Min(1, 1.1f / distance);

        Vector3 middle = _view!.GlobalPosition + Vector3.Up * _view.WorkingSize.Y / 2;
        Basis basis = _view.WorkingBasis * Basis.FromEuler(new Vector3(-0.10f * turn - _sway.Y * 0.05f * turn, (0.05f + _sway.X * 0.14f) * turn, 0));
        Vector3 position = middle + basis.Z * distance - basis.Y * viewHeight * _view.WorkingShare.Raised;
        return new Transform3D(basis, position);
    }

    private float GetWorkingDistance(float aspect) =>
        GetViewHeight(aspect) / 2 / Mathf.Tan(Mathf.DegToRad(_view!.WorkingFov) / 2) + _view.WorkingSize.Z / 2;

    /// <summary>How many metres fit into the picture at the open side.</summary>
    private float GetViewHeight(float aspect)
    {
        const float shareOfWidth = 0.58f;
        Vector3 size = _view!.WorkingSize;
        return Mathf.Max(size.Y / _view.WorkingShare.Height, size.X / shareOfWidth / aspect);
    }

    /// <summary>Only the front of the shape, otherwise all layers behind each other would add up to white.</summary>
    private static StandardMaterial3D CreateGhost(Color color) => new()
    {
        AlbedoColor = new Color(color, 0.5f),
        EmissionEnabled = true,
        Emission = color,
        EmissionEnergyMultiplier = 0.45f,
        Roughness = 0.4f,
        Transparency = BaseMaterial3D.TransparencyEnum.AlphaDepthPrePass,
    };

    private static StandardMaterial3D CreateGlow(Color color) => new()
    {
        AlbedoColor = new Color(color, 0.3f),
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        BlendMode = BaseMaterial3D.BlendModeEnum.Add,
    };
}
