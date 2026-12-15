using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace MindAttic.MessageBus.Client;

/// <summary>Registers an app's message bus connection.</summary>
public static class MessageBusServiceCollectionExtensions
{
    /// <summary>
    /// Registers one <see cref="MessageBusClient"/> for <paramref name="appName"/>, with its credential and the message bus CA read
    /// from the Vault where <paramref name="configure"/> leaves them unset, and starts it connecting in the background
    /// the first time it is resolved. Resolving never blocks or throws while the message bus is offline.
    /// </summary>
    public static IServiceCollection AddMindAtticMessageBus(
        this IServiceCollection services, string appName, Action<MessageBusOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(appName);

        services.TryAddSingleton(sp =>
        {
            var options = new MessageBusOptions { AppName = appName };
            configure?.Invoke(options);

            var loggerFactory = sp.GetService<ILoggerFactory>();
            var logger = loggerFactory?.CreateLogger<MessageBusClient>();
            MessageBusVaultCredentials.FillFromVault(options,
                ex => logger?.LogWarning(ex, "MessageBus credentials for {App} could not be read from the Vault", appName));

            var client = new MessageBusClient(options, loggerFactory);
            client.Start();
            return client;
        });
        services.TryAddSingleton<NATS.Client.Core.INatsConnection>(sp => sp.GetRequiredService<MessageBusClient>().Connection);
        return services;
    }
}
