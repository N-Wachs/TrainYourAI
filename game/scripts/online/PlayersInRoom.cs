using Godot;
using TrainYourAI.Game.Garage;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Online;
using TrainYourAI.Simulation.Training;

namespace TrainYourAI.Game.Online;

/// <summary>
/// Everything that the players see of each other: figures, names, what they look at, who carries the package and who works on which
/// machine. Also tells the others the same about this player. In solo only the outline of the own target is left.
/// </summary>
public partial class PlayersInRoom : Node3D
{
    private const double SendSeconds = 1 / 15d;
    private const string PartPrefix = "part";

    private readonly GarageGame _garage;
    private readonly OnlineHub _hub;
    private readonly Dictionary<int, Bean> _beans = [];
    private readonly Outlines _outlines = new();
    private readonly PlayerTags _tags;
    private double _sinceSent;

    public PlayersInRoom(GarageGame garage, OnlineHub hub, PlayerTags tags)
    {
        _garage = garage;
        _hub = hub;
        _tags = tags;
    }

    public PlayersInRoom() : this(null!, null!, null!)
    {
    }

    public IReadOnlyCollection<Bean> Beans => _beans.Values;

    private bool IsOnline => _hub.Mode != OnlineMode.Solo && _hub.Self != null;

    private IReadOnlyDictionary<int, Presence> Presences => _hub.Host?.Presences ?? _hub.Guest!.Presences;

    private PackageState SharedPackage => _hub.Host?.Package ?? _hub.Guest!.Package;

    public override void _Ready()
    {
        ProcessPriority = 500;
        AddChild(_outlines);
        foreach (Camera3D camera in new[] { _garage.Player.Camera, _garage.InstallView.Camera, _garage.MonitorView.Camera })
        {
            camera.CullMask &= ~Outlines.Layer;
        }

        if (!IsOnline)
        {
            _outlines.SetColors([Colors.White, Colors.White, Colors.White, Colors.White]);
            return;
        }

        _tags.ShowOwn(_hub.Self);
        _garage.Interface.SharePlan(_hub.Host?.Plan ?? _hub.Guest!.Plan!, EditPlan, _hub.Self!.Number, GetColor);
        _garage.Package.TakeWanted += TakePackage;
        _garage.Package.WasPutDown += PutPackage;
        if (_hub.Host is { } host)
        {
            host.PackageChanged += FollowPackage;
            host.StartFailed += problem => _garage.Hud.ShowToast(problem, null, HudParts.Warning);
            host.IsInRoom = spot => Math.Abs(spot.X) < _garage.Room.Plan.Size.X / 2 && Math.Abs(spot.Z) < _garage.Room.Plan.Size.Z / 2;
        }

        if (_hub.Guest is { } guest)
        {
            guest.PackageChanged += FollowPackage;
        }

        FollowPackage();
        Input.SetCustomMouseCursor(PlayerCursor.CreateTexture(OnlineParts.GetColor(_hub.Self!.Color), GetWindow().Size.Y / 900f), Input.CursorShape.Arrow, Vector2.Zero);
        Input.SetCustomMouseCursor(PlayerCursor.CreateTexture(OnlineParts.GetColor(_hub.Self.Color), GetWindow().Size.Y / 900f), Input.CursorShape.PointingHand, Vector2.Zero);
    }

    public override void _ExitTree()
    {
        Input.SetCustomMouseCursor(null, Input.CursorShape.Arrow);
        Input.SetCustomMouseCursor(null, Input.CursorShape.PointingHand);
    }

    public override void _Process(double delta)
    {
        if (_garage.IsRebuilding)
        {
            return;
        }

        var looks = new Dictionary<string, int>();
        if (!_garage.InstallView.IsActive && GetName(_garage.Player.Target is PackageBox { IsCarried: true } box ? box.AimedAt : _garage.Player.Target) is { } own)
        {
            looks[own] = 1;
        }

        if (IsOnline)
        {
            _sinceSent += delta;
            if (_sinceSent >= SendSeconds)
            {
                SendNow();
            }

            StepBeans(delta);
            ShowMachines();
            ShowCursors();
            SetOutlineColors(looks);
        }

        var wanted = new Dictionary<string, (OutlineTarget, int)>();
        foreach ((string name, int players) in looks)
        {
            if (FindTarget(name) is { } target)
            {
                wanted[name] = (target, players);
            }
        }

        _outlines.Show(wanted);
    }

    /// <summary>Also before a command that depends on the place of the player.</summary>
    public void SendNow()
    {
        if (!IsOnline)
        {
            return;
        }

        _sinceSent = 0;
        Presence presence = DescribeSelf();
        _hub.Host?.SetPresence(HostSession.HostNumber, presence);
        _hub.Guest?.SendPresence(presence);
    }

    /// <summary>Names of the others who work on this machine, null if nobody does.</summary>
    public string? GetWorkers(MachineView view)
    {
        if (!IsOnline)
        {
            return null;
        }

        string[] names = [.. _beans.Values.Where(bean => IsAt(bean, view)).Select(bean => bean.Player.Name)];
        return names.Length == 0 ? null : string.Join(" and ", names);
    }

    public void StartAfterwards(MachineView view)
    {
        int machine = _garage.Game.State.Pcs.IndexOf(view.Pc);
        _hub.Host?.StartAfterwards(machine, HostSession.HostNumber);
        _hub.Guest?.StartAfterwards(machine);
    }

    private bool EditPlan(PlanEdit edit)
    {
        // The host lets go of the sliders of everybody who is not at this page, so it has to know the page first.
        if (edit is GrabSlider)
        {
            SendNow();
        }

        return _hub.Host?.Plan.Apply(edit, HostSession.HostNumber) ?? _hub.Guest!.EditPlan(edit);
    }

    private Color GetColor(int number) => _hub.Players.FirstOrDefault(player => player.Number == number) is { } player ? OnlineParts.GetColor(player.Color) : Colors.White;

    // ---------- this player ----------

    private Presence DescribeSelf()
    {
        Player player = _garage.Player;
        InstallView install = _garage.InstallView;
        bool isAtMonitor = _garage.MonitorView.IsActive;
        string? looksAt = install.IsActive
            ? install.Hovered is { } part ? $"{PartPrefix}|{GetNumber(install.View!)}|{part}" : null
            : GetName(player.Target is PackageBox { IsCarried: true } box ? box.AimedAt : player.Target);
        PcInterface computer = _garage.Interface;
        return new Presence
        {
            X = player.GlobalPosition.X,
            Y = player.GlobalPosition.Y,
            Z = player.GlobalPosition.Z,
            Yaw = player.Yaw,
            Pitch = player.Pitch,
            Activity = install.IsWorking ? Activity.AtMachine : isAtMonitor ? Activity.AtMonitor : _garage.IsPaused ? Activity.InMenu : Activity.Walking,
            Machine = install.IsWorking ? GetNumber(install.View!) : 0,
            LooksAt = looksAt,
            Page = isAtMonitor ? computer.CurrentPage.ToString() : null,
            Selection = isAtMonitor ? computer.Selection : null,
            CursorX = isAtMonitor ? _garage.Station.Mouse.X : 0,
            CursorY = isAtMonitor ? _garage.Station.Mouse.Y : 0,
        };
    }

    // ---------- the others ----------

    private void StepBeans(double delta)
    {
        foreach (int number in _beans.Keys.Where(number => _hub.Players.All(player => player.Number != number)).ToArray())
        {
            _beans[number].QueueFree();
            _beans.Remove(number);
        }

        Camera3D camera = GetViewport().GetCamera3D();
        Vector3? workplace = _garage.InstallView.View?.GlobalPosition ?? (_garage.MonitorView.IsActive ? _garage.Station.GlobalPosition : null);
        foreach (OnlinePlayer player in _hub.Players.Where(player => player.Number != _hub.Self!.Number))
        {
            if (!Presences.TryGetValue(player.Number, out Presence? presence))
            {
                continue;
            }

            if (!_beans.TryGetValue(player.Number, out Bean? bean))
            {
                _beans[player.Number] = bean = new Bean(player);
                AddChild(bean);
            }

            bean.Show(presence);
            bean.Step(delta, camera, workplace);
        }

        _tags.Show(_beans.Values, _garage.MonitorView.IsSeated ? null : camera);
    }

    /// <summary>A machine is open as long as anybody works on it.</summary>
    private void ShowMachines()
    {
        foreach (MachineView view in _garage.Machines)
        {
            view.SetOpenElsewhere(_beans.Values.Any(bean => IsAt(bean, view)));
        }
    }

    private bool IsAt(Bean bean, MachineView view) => bean.Presence is { Activity: Activity.AtMachine } presence && presence.Machine == GetNumber(view);

    private void ShowCursors() => _garage.Interface.ShowOthers(
        [.. _beans.Values.Where(bean => bean.Presence is { Activity: Activity.AtMonitor, Page: not null })
            .Select(bean => new OtherCursor(bean.Player.Number, bean.Player.Name, OnlineParts.GetColor(bean.Player.Color), bean.Presence!.Page!,
                bean.Presence.Selection ?? "", new Vector2(bean.Presence.CursorX, bean.Presence.CursorY)))]);

    /// <summary>The own line is white and the innermost one, the others follow in a fixed order.</summary>
    private void SetOutlineColors(Dictionary<string, int> looks)
    {
        var colors = new Color[Outlines.MostPlayers];
        Array.Fill(colors, Colors.White);
        int place = 1;
        foreach (Bean bean in _beans.Values.OrderBy(bean => bean.Player.Number).Take(Outlines.MostPlayers - 1))
        {
            colors[place] = OnlineParts.GetColor(bean.Player.Color);
            if (bean.Presence?.LooksAt is { } name)
            {
                looks[name] = looks.GetValueOrDefault(name) | 1 << place;
            }

            place++;
        }

        _outlines.SetColors(colors);
    }

    // ---------- package ----------

    private void TakePackage()
    {
        if (_hub.Host is { } host)
        {
            if (!host.Take(HostSession.HostNumber))
            {
                FollowPackage();
            }
        }
        else
        {
            _hub.Guest!.TakePackage();
        }
    }

    private void PutPackage(Transform3D place)
    {
        var spot = new Spot(place.Origin.X, place.Origin.Y, place.Origin.Z, place.Basis.GetEuler().Y);
        _hub.Host?.Put(HostSession.HostNumber, spot);
        _hub.Guest?.PutPackage(spot);
    }

    /// <summary>All packages lie at the door after moving. Somebody can have taken this one in the last moment.</summary>
    public void FollowAfterMoving()
    {
        if (!IsOnline || _garage.Game.State.Package.Count == 0)
        {
            return;
        }

        if (SharedPackage.Carrier == _hub.Self!.Number)
        {
            PutPackage(_garage.Package.GlobalTransform);
        }
        else
        {
            FollowPackage();
        }
    }

    private void FollowPackage()
    {
        PackageState package = SharedPackage;
        int? carrier = package.Carrier;
        bool isMine = carrier == _hub.Self!.Number;
        if (_garage.Package.Follow(package.Place is { } spot ? new Transform3D(new Basis(Vector3.Up, spot.Yaw), new Vector3(spot.X, spot.Y, spot.Z)) : null,
            isMine, carrier == null || isMine ? null : () => _beans.GetValueOrDefault(carrier.Value)?.Hands))
        {
            GarageSounds.Play("denied");
            _garage.Hud.ShowToast("Somebody else was faster", null, HudParts.Warning);
        }
    }

    // ---------- names of objects ----------

    private int GetNumber(MachineView view) => _garage.Game.State.Pcs.IndexOf(view.Pc);

    /// <summary>Only what can be used right now.</summary>
    private string? GetName(IUsable? target) => target switch
    {
        null or { UseHint: null, SecondHint: null } => null,
        PcBody body => $"pc|{GetNumber(body.View)}",
        PowerButton button => $"power|{GetNumber(button.View)}",
        ComputerStation => "monitor",
        PackageBox => "package",
        FuseBox => "fuse",
        _ => null,
    };

    /// <summary>The names come from other players, so they can be wrong.</summary>
    private OutlineTarget? FindTarget(string name)
    {
        string[] parts = name.Split('|');
        MachineView? view = parts.Length > 1 && int.TryParse(parts[1], out int number) ? _garage.Machines.ElementAtOrDefault(number) : null;
        return parts[0] switch
        {
            "pc" => view?.BodyOutline,
            "power" => view?.ButtonOutline,
            PartPrefix when view != null && parts.Length > 2 && view.GetPart(parts[2]) is { } part && part.Key != PartKinds.Case => new OutlineTarget(part.Model),
            "monitor" => new OutlineTarget(_garage.Room.Monitor),
            "package" when _garage.Package.IsLying => _garage.Package.Outline,
            "fuse" => _garage.Fuse.Outline,
            _ => null,
        };
    }
}
