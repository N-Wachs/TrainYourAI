using Godot;

namespace TrainYourAI.Game;

/// <summary>
/// Plays all sounds and the music. Add it once to the game, then use <see cref="Instance"/>.
/// The files in res://sounds come from tools/sound and already have the right volume to each other.
/// </summary>
public partial class Sound : Node
{
    public const string EffectsBus = "Effects";
    public const string AmbienceBus = "Ambience";
    public const string MusicBus = "Music";

    private const string Folder = "res://sounds/";
    private const int PlayerCount = 16;
    private const int PlayerCount3D = 16;
    private const float CrossfadeSeconds = 6;
    private const float SilentDb = -60;
    private const ulong RepeatMilliseconds = 50;

    private static readonly string[] MusicNames = ["music_1", "music_2", "music_3", "music_4", "music_5", "music_6", "music_7"];

    /// <summary>Sounds that repeat often get a slightly different pitch every time.</summary>
    private static readonly Dictionary<string, float> PitchVariations = new()
    {
        ["click"] = 0.04f,
        ["hover"] = 0.04f,
        ["knock"] = 0.03f,
        ["part_pick"] = 0.05f,
        ["part_snap"] = 0.04f,
        ["part_out"] = 0.04f,
        ["screw"] = 0.04f,
        ["cable_click"] = 0.05f,
    };

    private readonly Dictionary<string, AudioStream?> _streams = [];
    private readonly Dictionary<string, ulong> _startTimes = [];
    private readonly List<AudioStreamPlayer> _players = [];
    private readonly List<AudioStreamPlayer3D> _players3D = [];
    private readonly AudioStreamPlayer[] _musicPlayers = new AudioStreamPlayer[2];

    private int _nextPlayer;
    private int _nextPlayer3D;
    private int _activeMusicPlayer;
    private int _musicIndex = -1;
    private double _musicSecondsLeft;
    private Tween? _crossfade;

    public static Sound? Instance { get; private set; }

    public override void _EnterTree()
    {
        Instance = this;
        // The interface and the music also play while the game is paused.
        ProcessMode = ProcessModeEnum.Always;
        CreateBuses();
    }

    public override void _ExitTree()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    public override void _Ready()
    {
        for (int index = 0; index < PlayerCount; index++)
        {
            var player = new AudioStreamPlayer { Bus = EffectsBus };
            _players.Add(player);
            AddChild(player);
        }

        for (int index = 0; index < PlayerCount3D; index++)
        {
            AudioStreamPlayer3D player = CreatePlayer3D(EffectsBus);
            _players3D.Add(player);
            AddChild(player);
        }

        for (int index = 0; index < _musicPlayers.Length; index++)
        {
            _musicPlayers[index] = new AudioStreamPlayer { Bus = MusicBus, VolumeDb = SilentDb };
            AddChild(_musicPlayers[index]);
        }

        PlayNextMusic();
    }

    public override void _Process(double delta)
    {
        if (_musicIndex < 0)
        {
            return;
        }

        _musicSecondsLeft -= delta;
        if (_musicSecondsLeft <= 0)
        {
            PlayNextMusic();
        }
    }

    /// <summary>Plays a sound without a position, for the interface.</summary>
    public void Play(string name, float pitch = 1, float volumeDb = 0)
    {
        AudioStream? stream = GetStream(name);
        if (stream == null || _players.Count == 0)
        {
            return;
        }

        // Several messages at the same moment must not add up to a loud one.
        ulong now = Time.GetTicksMsec();
        if (_startTimes.TryGetValue(name, out ulong started) && now - started < RepeatMilliseconds)
        {
            return;
        }

        _startTimes[name] = now;
        int index = FindPlayer(_players.Count, _nextPlayer, candidate => _players[candidate].Playing);
        _nextPlayer = (index + 1) % _players.Count;
        AudioStreamPlayer player = _players[index];
        player.Stream = stream;
        player.PitchScale = VaryPitch(name, pitch);
        player.VolumeDb = volumeDb;
        player.Play();
    }

    /// <summary>Plays a sound at a place in the garage (global position).</summary>
    public void PlayAt(string name, Vector3 position, float pitch = 1, float volumeDb = 0)
    {
        AudioStream? stream = GetStream(name);
        if (stream == null || _players3D.Count == 0)
        {
            return;
        }

        int index = FindPlayer(_players3D.Count, _nextPlayer3D, candidate => _players3D[candidate].Playing);
        _nextPlayer3D = (index + 1) % _players3D.Count;
        AudioStreamPlayer3D player = _players3D[index];
        player.Stream = stream;
        player.GlobalPosition = position;
        player.PitchScale = VaryPitch(name, pitch);
        player.VolumeDb = volumeDb;
        player.Play();
    }

    /// <summary>
    /// Creates an endless sound to attach to an object. It starts by itself at a random place as soon as it is in the tree.
    /// Without the file the player is silent.
    /// </summary>
    public AudioStreamPlayer3D CreateLoop(string name, float volumeDb)
    {
        AudioStreamPlayer3D player = CreatePlayer3D(AmbienceBus);
        player.Name = $"Loop_{name}";
        player.VolumeDb = volumeDb;
        AudioStream? stream = GetStream(name);
        if (stream != null)
        {
            player.Stream = stream;
            // Several equal PCs must not sound like one.
            player.PitchScale = (float)GD.RandRange(0.985, 1.015);
            player.Ready += () => player.Play((float)(GD.Randf() * stream.GetLength()));
        }

        return player;
    }

    /// <summary>Volume of a bus (Master, Effects, Ambience, Music) from 0 to 1.</summary>
    public void SetVolume(string bus, float share)
    {
        CreateBuses();
        int index = AudioServer.GetBusIndex(bus);
        if (index < 0)
        {
            GD.PushWarning($"Unknown audio bus: {bus}");
            return;
        }

        share = Mathf.Clamp(share, 0, 1);
        AudioServer.SetBusMute(index, share <= 0.001f);
        // Squared, so the middle of a slider sounds about half as loud.
        AudioServer.SetBusVolumeDb(index, Mathf.LinearToDb(Mathf.Max(share * share, 0.0001f)));
    }

    private static void CreateBuses()
    {
        foreach (string name in new[] { EffectsBus, AmbienceBus, MusicBus })
        {
            if (AudioServer.GetBusIndex(name) >= 0)
            {
                continue;
            }

            AudioServer.AddBus();
            int index = AudioServer.BusCount - 1;
            AudioServer.SetBusName(index, name);
            AudioServer.SetBusSend(index, "Master");
        }

        if (AudioServer.GetBusEffectCount(0) == 0)
        {
            // Many sounds at once must not clip.
            AudioServer.AddBusEffect(0, new AudioEffectHardLimiter { CeilingDb = -0.5f });
        }
    }

    private static AudioStreamPlayer3D CreatePlayer3D(string bus)
    {
        return new AudioStreamPlayer3D
        {
            Bus = bus,
            // Full volume at about an arm's length, clearly quieter at the other end of the garage.
            UnitSize = 2.5f,
            MaxDb = 3,
            PanningStrength = 0.7f,
            AttenuationFilterCutoffHz = 20500,
        };
    }

    /// <summary>A free player, or the one that was started longest ago.</summary>
    private static int FindPlayer(int count, int next, Func<int, bool> isPlaying)
    {
        for (int offset = 0; offset < count; offset++)
        {
            int index = (next + offset) % count;
            if (!isPlaying(index))
            {
                return index;
            }
        }

        return next;
    }

    private static float VaryPitch(string name, float pitch)
    {
        float variation = name.StartsWith("footstep_") ? 0.07f : PitchVariations.GetValueOrDefault(name);
        return Mathf.Max(0.01f, pitch * (1 + variation * (float)GD.RandRange(-1.0, 1.0)));
    }

    private AudioStream? GetStream(string name)
    {
        if (_streams.TryGetValue(name, out AudioStream? stream))
        {
            return stream;
        }

        string path = $"{Folder}{name}{(MusicNames.Contains(name) ? ".ogg" : ".wav")}";
        stream = ResourceLoader.Exists(path) ? ResourceLoader.Load<AudioStream>(path) : null;
        if (stream == null)
        {
            GD.PushWarning($"Sound not found: {name}");
        }
        else if (stream is AudioStreamWav wave && name.Contains("_loop"))
        {
            wave.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
            wave.LoopBegin = 0;
            wave.LoopEnd = (int)Math.Round(wave.GetLength() * wave.MixRate);
        }

        _streams[name] = stream;
        return stream;
    }

    /// <summary>The next song fades in while the current one fades out.</summary>
    private void PlayNextMusic()
    {
        for (int attempt = 0; attempt < MusicNames.Length; attempt++)
        {
            int index = (_musicIndex + 1 + attempt) % MusicNames.Length;
            AudioStream? stream = GetStream(MusicNames[index]);
            if (stream == null)
            {
                continue;
            }

            AudioStreamPlayer oldPlayer = _musicPlayers[_activeMusicPlayer];
            _activeMusicPlayer = 1 - _activeMusicPlayer;
            AudioStreamPlayer newPlayer = _musicPlayers[_activeMusicPlayer];
            newPlayer.Stream = stream;
            newPlayer.VolumeDb = SilentDb;
            newPlayer.Play();
            _musicIndex = index;
            // The songs are no loops, the next one starts during the last seconds.
            _musicSecondsLeft = Math.Max(stream.GetLength() - CrossfadeSeconds, 1);

            _crossfade?.Kill();
            _crossfade = CreateTween().SetParallel();
            _crossfade.TweenMethod(Callable.From<float>(share => SetShare(newPlayer, share)), 0f, 1f, CrossfadeSeconds);
            if (oldPlayer.Playing)
            {
                _crossfade.TweenMethod(Callable.From<float>(share => SetShare(oldPlayer, share)), 1f, 0f, CrossfadeSeconds);
                _crossfade.Chain().TweenCallback(Callable.From(oldPlayer.Stop));
            }

            return;
        }

        _musicIndex = -1;
    }

    /// <summary>Equal power, so the middle of the crossfade has no dip.</summary>
    private static void SetShare(AudioStreamPlayer player, float share)
    {
        player.VolumeDb = Mathf.Max(SilentDb, Mathf.LinearToDb(Mathf.Sin(share * Mathf.Pi / 2)));
    }
}
