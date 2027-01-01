using System.Buffers.Binary;

namespace TrainYourAI.Simulation.Online;

/// <summary>
/// Cuts messages into small packets and puts them together again. The relay of Epic only takes packets of about 1,100 bytes.
/// The packets have to arrive completely and in order, so there is one stream for every connection and direction.
/// </summary>
public sealed class PacketStream(int longestMessage)
{
    public const int PacketSize = 1000;

    private const int HeaderSize = 4;

    private MemoryStream? _message;
    private int _expected;

    /// <summary>The first packet starts with the length of the message.</summary>
    public static IEnumerable<byte[]> Split(byte[] message)
    {
        var first = new byte[Math.Min(PacketSize, message.Length + HeaderSize)];
        BinaryPrimitives.WriteInt32LittleEndian(first, message.Length);
        Array.Copy(message, 0, first, HeaderSize, first.Length - HeaderSize);
        yield return first;
        for (int start = first.Length - HeaderSize; start < message.Length; start += PacketSize)
        {
            yield return message[start..Math.Min(start + PacketSize, message.Length)];
        }
    }

    /// <summary>A whole message, null while parts of it are missing.</summary>
    /// <exception cref="InvalidDataException">The sender does not keep to the rules, then the connection has to end.</exception>
    public byte[]? Add(byte[] packet)
    {
        int start = 0;
        if (_message == null)
        {
            if (packet.Length < HeaderSize)
            {
                throw new InvalidDataException("the packet has no length");
            }

            _expected = BinaryPrimitives.ReadInt32LittleEndian(packet);
            if (_expected <= 0 || _expected > longestMessage)
            {
                throw new InvalidDataException("the message is too long");
            }

            _message = new MemoryStream();
            start = HeaderSize;
        }

        _message.Write(packet, start, packet.Length - start);
        if (_message.Length > _expected)
        {
            throw new InvalidDataException("the message is longer than it says");
        }

        if (_message.Length < _expected)
        {
            return null;
        }

        byte[] message = _message.ToArray();
        _message = null;
        return message;
    }
}
