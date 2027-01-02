using Godot;
using TrainYourAI.Simulation;
using TrainYourAI.Simulation.Texts;

namespace TrainYourAI.Game.Garage;

/// <summary>Tells the player what has happened in the game, with a text and a sound. Also plays the sounds of the PC interface.</summary>
public sealed class GarageMessages
{
    private readonly GarageGame _garage;
    private readonly GarageMood _mood;
    private int _tokenCombo;

    /// <summary>The garage has to be built already, also its display.</summary>
    public GarageMessages(GarageGame garage, GarageMood mood)
    {
        _garage = garage;
        _mood = mood;
        garage.Interface.SoundRequested += PlayInterfaceSound;
    }

    /// <summary>Something that should not be lost if the game ends now.</summary>
    public event Action? SavingWanted;

    /// <summary>Has more to do with the power than with a message, so the garage shows it.</summary>
    public event Action? FuseTripped;

    /// <summary>Everything that has happened since the last time. Parts that arrive together are one message.</summary>
    public void HandleEvents()
    {
        var arrived = new List<string>();
        while (_garage.Game.TakeEvent() is { } gameEvent)
        {
            if (gameEvent.Type == GameEventType.PackageArrived)
            {
                arrived.Add(gameEvent.Text);
            }
            else
            {
                HandleEvent(gameEvent);
            }
        }

        if (arrived.Count > 0)
        {
            _garage.Package.Arrive();
            Tell("Package at the garage door", string.Join(", ", arrived), HudParts.Good);
        }
    }

    /// <summary>On the monitor while sitting there, otherwise at the edge of the display.</summary>
    public void Tell(string title, string text, Color? color = null)
    {
        if (_garage.MonitorView.IsActive)
        {
            _garage.Interface.ShowMessage(title, text);
        }
        else
        {
            _garage.Hud.ShowToast(title, text, color);
        }
    }

    private void HandleEvent(GameEvent gameEvent)
    {
        switch (gameEvent.Type)
        {
            case GameEventType.DownloadFinished:
                GarageSounds.Play("notification");
                Tell("Download finished", gameEvent.Text, HudParts.Good);
                break;
            case GameEventType.UpgradeInstalled:
                GarageSounds.Play("part_snap");
                Tell("Installed in the garage", gameEvent.Text, HudParts.Good);
                break;
            case GameEventType.FuseTripped:
                FuseTripped?.Invoke();
                break;
            case GameEventType.TrainingFinished:
                GarageSounds.Play("notification");
                Tell("Training finished", gameEvent.Text, HudParts.Good);
                break;
            case GameEventType.RsiGoalReached:
                GarageSounds.Play("notification");
                Tell("RSI goal reached", gameEvent.Text, HudParts.Good);
                break;
            case GameEventType.Released:
                SavingWanted?.Invoke();
                break;
            case GameEventType.TrendStarted:
                GarageSounds.Play("notification");
                Tell("Trend", $"{gameEvent.Text} models earn twice as much for a while", HudParts.Warning);
                break;
            case GameEventType.NewStage:
                GarageSounds.Play("notification");
                _mood.Celebrate();
                Tell("Your AI reached a new stage", gameEvent.Text, UiStyle.Accent);
                SavingWanted?.Invoke();
                break;
            case GameEventType.Purchase:
                SavingWanted?.Invoke();
                break;
            case GameEventType.TokensTrimmed:
                GarageSounds.Play("notification");
                Tell("Tokenizer over its limit", $"{gameEvent.Text} lost {MachineTexts.Count((int)gameEvent.Value, "random token")}", HudParts.Warning);
                break;
            case GameEventType.ContractArrived:
                GarageSounds.Play("notification");
                Tell("New hosting contract", $"{gameEvent.Text} offers {NumberTexts.Money(gameEvent.Value)}", UiStyle.Orange);
                break;
            case GameEventType.ContractCompleted:
                GarageSounds.Play("notification");
                Tell("Contract completed", $"{gameEvent.Text} paid {NumberTexts.Money(gameEvent.Value)}", HudParts.Good);
                SavingWanted?.Invoke();
                break;
        }
    }

    /// <summary>Every token found in a row sounds half a tone higher.</summary>
    private void PlayInterfaceSound(string name)
    {
        _tokenCombo = name == "token_hit" ? Math.Min(_tokenCombo + 1, 12) : name is "token_wrong" or "token_done" ? 0 : _tokenCombo;
        GarageSounds.Play(name, null, name == "token_hit" ? Mathf.Pow(2, (_tokenCombo - 1) / 12f) : 1);
    }
}
