namespace TrainYourAI.Simulation.Online;

/// <summary>The connection to the other players. Everything arrives completely and in order, or the connection ends.</summary>
public interface IOnlineLink
{
    /// <param name="peer">Number of the connection. For a guest the only one is the host.</param>
    void Send(long peer, byte[] message);

    /// <summary>Ends a connection, but only after everything that was sent has left.</summary>
    void Disconnect(long peer);
}
