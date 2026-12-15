using Google.Protobuf;
using MindAttic.MessageBus.Contracts;

namespace MindAttic.MessageBus.Client;

/// <summary>One message handed to a <see cref="MessageBusClient.SubscribeAsync"/> handler.</summary>
/// <param name="Subject">The subject it was published on.</param>
/// <param name="Envelope">Its envelope headers.</param>
/// <param name="Data">The Protocol Buffers payload.</param>
/// <param name="Delivery">Which delivery this is, counting from 1; above 1 means an earlier attempt failed.</param>
public sealed record BusMessage(string Subject, MessageBusEnvelope Envelope, ReadOnlyMemory<byte> Data, long Delivery)
{
    /// <summary>The payload decoded as <typeparamref name="T"/>.</summary>
    public T Parse<T>(MessageParser<T> parser) where T : IMessage<T>
    {
        ArgumentNullException.ThrowIfNull(parser);
        return parser.ParseFrom(Data.Span);
    }
}
