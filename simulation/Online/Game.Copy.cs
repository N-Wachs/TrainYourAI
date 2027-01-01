using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using TrainYourAI.Simulation.Data;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Language;
using TrainYourAI.Simulation.Online;
using TrainYourAI.Simulation.Training;

namespace TrainYourAI.Simulation;

/// <summary>
/// The game of a guest is a copy of the game of the host. All questions are answered by the same rules, but commands are only
/// checked and then sent to the host. The result comes back with the next update.
/// </summary>
public sealed partial class Game
{
    private readonly Dictionary<string, JsonObject> _copied = [];
    private Action<GameCommand>? _send;
    private int _updateNumber;
    private List<GameEvent>? _sharedEvents;

    /// <summary>True for the game of a guest.</summary>
    public bool IsCopy => _send != null;

    /// <param name="full">From <see cref="StateSender.CreateFull"/> of the host.</param>
    /// <param name="send">Brings a command to the host.</param>
    public static Game CreateCopy(GameData data, StateUpdate full, Action<GameCommand> send)
    {
        var game = new Game(data, new GameState()) { _send = send };
        if (!full.IsFull || !game.Apply(full))
        {
            throw new InvalidDataException("the state of the host is not complete");
        }

        return game;
    }

    /// <summary>Takes over what has changed at the host.</summary>
    /// <returns>False if an update is missing or something is different, then the guest has to ask for the full state.</returns>
    public bool Apply(StateUpdate update)
    {
        if (!IsCopy || (!update.IsFull && update.Number != _updateNumber + 1))
        {
            return false;
        }

        _updateNumber = update.Number;
        foreach (string key in update.IsFull ? _copied.Keys.Except(update.Changes.Keys).ToArray() : [.. update.Removed])
        {
            _copied.Remove(key);
            RemoveThing(key);
        }

        foreach ((string key, JsonObject patch) in update.Changes)
        {
            if (update.IsFull)
            {
                _copied.Remove(key);
            }

            if (!_copied.TryGetValue(key, out JsonObject? full))
            {
                _copied[key] = full = [];
            }

            JsonPatch.Apply(full, patch);
            ApplyThing(key, patch, full);
        }

        foreach (GameEvent gameEvent in update.Events)
        {
            _events.Enqueue(gameEvent);
        }

        return update.Checksum == null || update.Checksum == GetSharedChecksum();
    }

    internal void StartSharing() => _sharedEvents ??= [];

    internal List<GameEvent> TakeSharedEvents()
    {
        List<GameEvent> events = _sharedEvents ?? [];
        _sharedEvents = [];
        return events;
    }

    internal IEnumerable<(string Key, object Value)> GetSharedThings() =>
        SharedState.GetThings(State, _pages.Values.Where(page => !page.IsWaiting));

    internal ulong GetSharedChecksum() => SharedState.GetChecksum(GetSharedThings().Select(thing => (thing.Key, SharedState.Write(thing.Value))));

    /// <summary>For a copy: hands the command to the host. Every command asks this after its checks and right before it changes something.</summary>
    /// <returns>True if this is a copy, then the command is done here.</returns>
    private bool Send(GameCommand command)
    {
        _send?.Invoke(command);
        return IsCopy;
    }

    private void ApplyThing(string key, JsonObject patch, JsonObject full)
    {
        (string kind, string id) = SplitKey(key);
        switch (kind)
        {
            case SharedState.Root:
                SharedState.Apply(State, patch, full);
                break;
            case SharedState.Pcs:
                int index = int.Parse(id, CultureInfo.InvariantCulture);
                while (State.Pcs.Count <= index)
                {
                    State.Pcs.Add(new Pc());
                }

                SharedState.Apply(State.Pcs[index], patch, full);
                break;
            case SharedState.Orders:
                ApplyTo(State.Orders, State.Orders.Find(order => IsId(order.Id, id)), patch, full);
                break;
            case SharedState.Tokenizers:
                ApplyTo(State.Tokenizers, State.Tokenizers.Find(tokenizer => IsId(tokenizer.Id, id)), patch, full);
                break;
            case SharedState.Models:
                ApplyTo(State.Models, State.Models.Find(model => IsId(model.Id, id)), patch, full);
                break;
            case SharedState.Contracts:
                ApplyTo(State.Contracts, State.Contracts.Find(contract => IsId(contract.Id, id)), patch, full);
                break;
            case SharedState.Releases:
                if (State.Releases.TryGetValue(id, out Release? release))
                {
                    SharedState.Apply(release, patch, full);
                }
                else
                {
                    State.Releases[id] = Create<Release>(full);
                }

                break;
            case SharedState.FinishedModel:
                if (State.FinishedModel is { } finished && IsId(finished.Id, id))
                {
                    SharedState.Apply(finished, patch, full);
                }
                else
                {
                    State.FinishedModel = Create<AiModel>(full);
                }

                break;
            case SharedState.Run:
                if (State.Run is { } run && IsId(run.Id, id))
                {
                    SharedState.Apply(run, patch, full);
                }
                else
                {
                    State.Run = Create<TrainingRun>(full);
                }

                break;
            case SharedState.Turn:
                ApplyTurn(patch, full);
                break;
            case SharedState.Pages:
                if (State.Tokenizers.Find(tokenizer => IsId(tokenizer.Id, id)) is { } shown)
                {
                    GetCopiedPage(shown).Apply(Create<TokenPageData>(full));
                }

                break;
        }
    }

    private void RemoveThing(string key)
    {
        (string kind, string id) = SplitKey(key);
        switch (kind)
        {
            case SharedState.Pcs:
                // Machines never disappear, except when the host has loaded another game.
                int first = Math.Min(int.Parse(id, CultureInfo.InvariantCulture), State.Pcs.Count);
                State.Pcs.RemoveRange(first, State.Pcs.Count - first);
                break;
            case SharedState.Orders:
                State.Orders.RemoveAll(order => IsId(order.Id, id));
                break;
            case SharedState.Tokenizers:
                State.Tokenizers.RemoveAll(tokenizer => IsId(tokenizer.Id, id));
                break;
            case SharedState.Models:
                State.Models.RemoveAll(model => IsId(model.Id, id));
                break;
            case SharedState.Contracts:
                State.Contracts.RemoveAll(contract => IsId(contract.Id, id));
                break;
            case SharedState.Releases:
                State.Releases.Remove(id);
                break;
            case SharedState.FinishedModel when State.FinishedModel is { } finished && IsId(finished.Id, id):
                State.FinishedModel = null;
                break;
            case SharedState.Run when State.Run is { } run && IsId(run.Id, id):
                State.Run = null;
                break;
            case SharedState.Pages:
                _pages.Remove(int.Parse(id, CultureInfo.InvariantCulture));
                break;
        }
    }

    /// <summary>Within a turn only the progress changes. A new turn brings new objects, by that the interface notices it.</summary>
    private void ApplyTurn(JsonObject patch, JsonObject full)
    {
        if (State.Run is not { } run)
        {
            return;
        }

        if (!patch.ContainsKey(nameof(TurnState.Turn)) && run.Task != null
            && patch[nameof(TurnState.Task)] is JsonObject taskPatch && full[nameof(TurnState.Task)] is JsonObject taskFull)
        {
            SharedState.Apply(run.Task, taskPatch, taskFull);
            return;
        }

        TurnState turn = Create<TurnState>(full);
        run.Turn = turn.Turn;
        run.Task = turn.Task;
        run.Suggestions = turn.Suggestions;
    }

    private static void ApplyTo<T>(List<T> list, T? existing, JsonObject patch, JsonObject full)
        where T : class
    {
        if (existing != null)
        {
            SharedState.Apply(existing, patch, full);
        }
        else
        {
            // The host only ever adds at the end, so the order is the same.
            list.Add(Create<T>(full));
        }
    }

    private static T Create<T>(JsonObject full) => full.Deserialize<T>(SharedState.Options)!;

    private static bool IsId(int id, string text) => id.ToString(CultureInfo.InvariantCulture) == text;

    private static (string Kind, string Id) SplitKey(string key)
    {
        int slash = key.IndexOf('/');
        return slash < 0 ? (key, "") : (key[..slash], key[(slash + 1)..]);
    }
}
