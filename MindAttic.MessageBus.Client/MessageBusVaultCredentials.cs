using MindAttic.Vault.Credentials;
using MindAttic.Vault.Paths;

namespace MindAttic.MessageBus.Client;

/// <summary>
/// Reads an app's message bus credential and the message bus CA from the Vault's <see cref="Bucket"/> bucket:
/// the key named after the app holds its .creds text, the key <see cref="CaKey"/> holds the CA PEM.
/// </summary>
/// <remarks>
/// This layout is the one <c>mbus creds issue</c> (M.RLY-T69) is to write; until that lands nothing populates the
/// bucket, so apps pass <see cref="MessageBusOptions.Credentials"/> and <see cref="MessageBusOptions.CaCertificatePem"/> directly.
/// </remarks>
public static class MessageBusVaultCredentials
{
    /// <summary>The Vault roaming bucket holding message bus credentials.</summary>
    public const string Bucket = "MessageBus";

    /// <summary>The key of the message bus CA certificate PEM.</summary>
    public const string CaKey = "ca";

    /// <summary>The store at the message bus bucket.</summary>
    public static CredentialStore OpenStore() => new(VaultPaths.RoamingBucket(Bucket));

    /// <summary>Fills unset credentials from the message bus bucket (see <see cref="Fill"/>). Never throws.</summary>
    public static void FillFromVault(MessageBusOptions options, Action<Exception>? onError = null)
    {
        try
        {
            Fill(options, OpenStore(), onError);
        }
        catch (Exception ex)
        {
            onError?.Invoke(ex);
        }
    }

    /// <summary>
    /// Fills <see cref="MessageBusOptions.Credentials"/> and <see cref="MessageBusOptions.CaCertificatePem"/> from
    /// <paramref name="store"/> where they are unset. Never throws: an unreadable Vault leaves them unset.
    /// </summary>
    public static void Fill(MessageBusOptions options, ICredentialStore store, Action<Exception>? onError = null)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(options.Credentials) && !string.IsNullOrWhiteSpace(options.AppName))
                options.Credentials = store.GetKey(options.AppName);
            if (string.IsNullOrWhiteSpace(options.CaCertificatePem))
                options.CaCertificatePem = store.GetKey(CaKey);
        }
        catch (Exception ex)
        {
            onError?.Invoke(ex);
        }
    }
}
