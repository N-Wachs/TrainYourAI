using TrainYourAI.Simulation.Data;
using TrainYourAI.Simulation.Hardware;

namespace TrainYourAI.Simulation.Training;

/// <summary>
/// What is chosen for the next training. The shares of the datasets always sum to 100. In a lobby all players have the same
/// plan: the one of the host counts. It is not saved.
/// </summary>
public sealed class TrainingPlan
{
    public const string SizeSlider = "size";
    public const int MaxDatasets = 8;

    private const double LeastShare = 1;

    private readonly Game _game;
    private readonly List<(string Id, double Share)> _mix = [];
    private readonly List<SliderHold> _holds = [];

    /// <summary>Place in the list of machines, because a guest can get new objects for them.</summary>
    private int _machine = -1;

    public TrainingPlan(Game game)
    {
        _game = game;
        Complete();
    }

    /// <summary>Grows with every change.</summary>
    public int Changes { get; private set; }

    /// <summary>Place of the size slider, 0 to 1.</summary>
    public double SizeShare { get; private set; } = -1;

    /// <summary>The machine that shall train, null while no machine is free.</summary>
    public Pc? Machine => _machine >= 0 && _machine < _game.State.Pcs.Count ? _game.State.Pcs[_machine] : null;

    /// <summary>0 as long as nobody has chosen one.</summary>
    public int TokenizerId { get; private set; }

    public IReadOnlyList<(string Id, double Share)> Mix => _mix;

    public IReadOnlyDictionary<string, double> CreateMix() => _mix.ToDictionary(entry => entry.Id, entry => entry.Share / 100);

    public bool Contains(string id) => _mix.Exists(entry => entry.Id == id);

    // ---------- changes ----------

    /// <param name="player">Number of the player in the lobby, 0 in a solo game.</param>
    /// <returns>False if it is not possible, for example because somebody else holds the slider.</returns>
    public bool Apply(PlanEdit edit, int player)
    {
        bool isDone = edit switch
        {
            UseDataset use => SetUsed(use.Id, use.IsUsed),
            UseMachine use => use.Machine >= 0 && use.Machine < _game.State.Pcs.Count && _game.IsFree(_game.State.Pcs[use.Machine])
                && !IsBlocked(SizeSlider, player) && ChooseMachine(_game.State.Pcs[use.Machine]),
            UseTokenizer use => ChooseTokenizer(use.Id),
            GrabSlider grab => Grab(grab.Slider, player),
            MoveSlider move => Move(move, player),
            ReleaseSlider release => _holds.RemoveAll(hold => hold.Slider == release.Slider && hold.Player == player) > 0,
            _ => false,
        };
        Changes += isDone ? 1 : 0;
        return isDone;
    }

    /// <summary>The player is gone or does something else.</summary>
    public void ReleaseAll(int player) => Changes += _holds.RemoveAll(hold => hold.Player == player) > 0 ? 1 : 0;

    /// <summary>Follows the game: a busy machine is replaced, and during a training nobody holds a slider. A guest leaves this to the host.</summary>
    public void Update()
    {
        if (_game.IsCopy)
        {
            return;
        }

        if (_game.State.Run != null && _holds.Count > 0)
        {
            _holds.Clear();
            Changes++;
        }

        Complete();
    }

    /// <summary>The number of the player who moves this slider right now, null if nobody does.</summary>
    public int? GetHolder(string slider) => _holds.Find(hold => hold.Slider == slider)?.Player;

    /// <summary>
    /// Somebody else moves this slider, or another one that changes it too: a dataset can only get more if the others get less.
    /// </summary>
    public bool IsBlocked(string slider, int player) =>
        _holds.Exists(hold => hold.Player != player && (hold.Slider == SizeSlider) == (slider == SizeSlider));

    /// <summary>As long as somebody moves one of the shares no dataset can come or go.</summary>
    public bool IsMixHeld => _holds.Exists(hold => hold.Slider != SizeSlider);

    public PlanState CreateState() =>
        new(_machine, SizeShare, TokenizerId, [.. _mix.Select(entry => new PlanShare(entry.Id, entry.Share))], [.. _holds]);

    public void Load(PlanState state)
    {
        foreach (PlanShare share in state.Mix)
        {
            _game.Data.GetDataset(share.Id);
            if (!(share.Share is > 0 and <= 100))
            {
                throw new InvalidDataException("A share is wrong");
            }
        }

        if (state.Mix.Count is 0 or > MaxDatasets || !double.IsFinite(state.Size) || state.Holds.Contains(null!))
        {
            throw new InvalidDataException("The plan is wrong");
        }

        _machine = state.Machine;
        SizeShare = Math.Min(1, state.Size);
        TokenizerId = state.Tokenizer;
        _mix.Clear();
        _mix.AddRange(state.Mix.Select(share => (share.Id, share.Share)));
        _holds.Clear();
        _holds.AddRange(state.Holds);
        Changes++;
    }

    private bool SetUsed(string id, bool isUsed)
    {
        if (IsMixHeld || !_game.State.DatasetIds.Contains(id) || Contains(id) == isUsed || (isUsed ? _mix.Count >= MaxDatasets : _mix.Count < 2))
        {
            return false;
        }

        Toggle(id);
        return true;
    }

    private bool ChooseTokenizer(int id)
    {
        if (!_game.State.Tokenizers.Exists(tokenizer => tokenizer.Id == id))
        {
            return false;
        }

        TokenizerId = id;
        return true;
    }

    private bool Grab(string slider, int player)
    {
        if ((slider != SizeSlider && !Contains(slider)) || IsBlocked(slider, player))
        {
            return false;
        }

        // Nobody has two hands at the mouse.
        _holds.RemoveAll(hold => hold.Player == player);
        _holds.Add(new SliderHold(slider, player));
        return true;
    }

    private bool Move(MoveSlider move, int player)
    {
        if (!double.IsFinite(move.Share) || GetHolder(move.Slider) != player)
        {
            return false;
        }

        if (move.Slider == SizeSlider)
        {
            SizeShare = Math.Clamp(move.Share, 0, 1);
        }
        else
        {
            SetShare(move.Slider, move.Share * 100);
        }

        return true;
    }

    /// <summary>Everything that has to be chosen is chosen.</summary>
    private void Complete()
    {
        if (_mix.Count == 0)
        {
            Toggle(_game.State.DatasetIds.Select(_game.Data.GetDataset).Where(dataset => dataset.Kind == GameData.GeneralKind).MaxBy(dataset => dataset.Supports)!.Id);
            Changes++;
        }

        ChooseFreeMachine();
    }

    // ---------- machine and size ----------

    /// <summary>Keeps the chosen machine as long as it is free, otherwise takes the free one with the most VRAM.</summary>
    private void ChooseFreeMachine()
    {
        if (Machine is { } chosen && _game.IsFree(chosen))
        {
            return;
        }

        int before = _machine;
        ChooseMachine(_game.State.Pcs.Where(_game.IsFree).MaxBy(pc => _game.GetVram([pc])));
        if (SizeShare < 0 && Machine != null)
        {
            SizeShare = _game.State.Models.Count == 0 ? 0.5 : GetShareOf(_game.GetVram([Machine]));
        }

        Changes += before == _machine ? 0 : 1;
    }

    /// <summary>The size stays the same if the new machine is big enough for it.</summary>
    private bool ChooseMachine(Pc? pc)
    {
        double size = GetSize();
        _machine = pc == null ? -1 : _game.State.Pcs.IndexOf(pc);
        if (size > 0 && pc != null)
        {
            SizeShare = GetShareOf(size);
        }

        return true;
    }

    public double GetMemoryLimit() => Machine is { } pc ? _game.GetMemoryLimit(pc) : 0;

    public double GetLimit() => Math.Min(Math.Min(GetMemoryLimit(), _game.GetDataLimit(CreateMix())), _game.StorageFree);

    /// <summary>The slider works in equal steps of growth. Sizes are rounded to two digits, like 5,000 or 140,000.</summary>
    public double GetSize()
    {
        double limit = GetLimit();
        if (limit < Game.SmallestModel)
        {
            return 0;
        }

        if (SizeShare >= 0.999)
        {
            return limit;
        }

        double size = Game.SmallestModel * Math.Pow(limit / Game.SmallestModel, SizeShare);
        double step = Math.Pow(10, Math.Floor(Math.Log10(size)) - 1);
        return Math.Min(limit, Math.Round(size / step) * step);
    }

    public double GetShareOf(double size)
    {
        double limit = GetLimit();
        return limit <= Game.SmallestModel ? 1 : Math.Clamp(Math.Log(Math.Max(size, Game.SmallestModel) / Game.SmallestModel) / Math.Log(limit / Game.SmallestModel), 0, 1);
    }

    // ---------- shares ----------

    private void Toggle(string id)
    {
        int index = _mix.FindIndex(entry => entry.Id == id);
        if (index >= 0)
        {
            if (_mix.Count > 1)
            {
                _mix.RemoveAt(index);
                Scale(100, -1);
            }
        }
        else if (_mix.Count < MaxDatasets)
        {
            double share = 100.0 / (_mix.Count + 1);
            _mix.Add((id, share));
            Scale(100 - share, _mix.Count - 1);
        }
    }

    /// <summary>The others share what is left and keep their relation to each other.</summary>
    private void SetShare(string id, double share)
    {
        int index = _mix.FindIndex(entry => entry.Id == id);
        if (index < 0 || _mix.Count < 2)
        {
            return;
        }

        share = Math.Clamp(Math.Round(share), LeastShare, 100 - LeastShare * (_mix.Count - 1));
        _mix[index] = (id, share);
        Scale(100 - share, index);
    }

    /// <summary>Whole percents that sum to exactly 100.</summary>
    public int[] GetPercents()
    {
        int[] percents = [.. _mix.Select(entry => (int)Math.Floor(entry.Share))];
        int missing = 100 - percents.Sum();
        foreach (int index in Enumerable.Range(0, _mix.Count).OrderByDescending(index => _mix[index].Share - percents[index]).Take(missing))
        {
            percents[index]++;
        }

        return percents;
    }

    /// <param name="fixedIndex">This dataset keeps its share, -1 for none.</param>
    private void Scale(double total, int fixedIndex)
    {
        double[] shares = [.. _mix.Select((entry, index) => index == fixedIndex ? 0 : Math.Max(LeastShare, entry.Share))];
        double sum = shares.Sum();
        // What the smallest shares get too much is taken from the others.
        bool[] isLeast = [.. shares.Select(share => share > 0 && share / sum * total < LeastShare)];
        double left = total - isLeast.Count(least => least) * LeastShare;
        double rest = shares.Where((_, index) => !isLeast[index]).Sum();
        for (int index = 0; index < _mix.Count; index++)
        {
            if (index != fixedIndex)
            {
                _mix[index] = (_mix[index].Id, isLeast[index] ? LeastShare : shares[index] / rest * left);
            }
        }
    }
}
