using MindAttic.MessageBus.Contracts;

namespace MindAttic.MessageBus.Client;

/// <summary>How a <see cref="MessageBusClient.SubscribeAsync"/> consumer handles delivery. Every value is a setting.</summary>
public sealed class MessageBusSubscribeOptions
{
    /// <summary>How many times a message is handed to the handler before it goes to the dead-letter stream.</summary>
    public int MaxDeliver { get; set; } = 5;

    /// <summary>How long the server waits for an ack before it delivers the message again.</summary>
    public TimeSpan AckWait { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>How long after a failed handler the message is delivered again.</summary>
    public TimeSpan RetryDelay { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>How long to wait before setting the consumer up again after it failed (message bus offline, stream missing).</summary>
    public TimeSpan ReconnectWait { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>When set, messages it doesn't accept are acked and skipped without reaching the handler.</summary>
    public MessageBusVersionGate? Gate { get; set; }

    /// <summary>
    /// When set, a message whose <see cref="MessageBusHeaders.MsgId"/> it already holds is acked and skipped, and each
    /// message the handler finishes is recorded in it before the ack.
    /// </summary>
    public IMessageBusProcessedStore? Processed { get; set; }
}
