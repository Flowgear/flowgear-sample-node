using System.ComponentModel;
using System.Text.Json;
using System.Web;
using Flowgear.Sdk;

namespace Flowgear.Samples.AcmeCrm;

/// <summary>
/// OAuth settings and cached metadata for an Acme CRM account.
/// </summary>
/// <remarks>
/// Each <see cref="FgPropertyAttribute"/> property is shown on the Connection screen and saved per
/// Environment. The Connection's methods drive the Console buttons:
/// <list type="bullet">
/// <item><b>Connect your Account</b> calls <see cref="GetOAuthUri"/>, then <see cref="GetOAuthConnectionPropertiesAsync"/>.</item>
/// <item><b>Acquire Metadata</b> calls <see cref="AcquireMetadataAsync"/>.</item>
/// <item><b>Test</b> calls <see cref="TestAsync"/>.</item>
/// </list>
/// Flowgear saves the properties these methods change.
/// <para>
/// The class is not sealed only so that tests can override <see cref="GetHttpClient"/>.
/// </para>
/// </remarks>
[FgConnection("Sample Acme CRM", "OAuth sign-in and metadata for an Acme CRM account.")]
public class AcmeCrmConnection
{
    /// <summary>
    /// The OAuth client ID from the Acme CRM app registration.
    /// </summary>
    [FgProperty(PropertyTypes.Default, "ClientId", "The client ID from your Acme CRM app registration.")]
    public string ClientId { get; set; } = string.Empty;

    /// <summary>
    /// The OAuth client secret. Masked because it is a credential.
    /// </summary>
    [FgProperty(PropertyTypes.Masked, "ClientSecret", "The client secret from your Acme CRM app registration.")]
    public string ClientSecret { get; set; } = string.Empty;

    /// <summary>
    /// The space-separated scopes to request.
    /// </summary>
    [FgProperty(PropertyTypes.Default, "Scope", "The space-separated permissions to request.")]
    [DefaultValue(AcmeCrmConstants.DEFAULT_SCOPE)]
    public string Scope { get; set; } = AcmeCrmConstants.DEFAULT_SCOPE;

    /// <summary>
    /// Set by Connect your Account and replaced whenever it is refreshed.
    /// </summary>
    [FgProperty(PropertyTypes.Masked, "AccessToken", "Set by Connect your Account. Renewed automatically when it expires.")]
    public string AccessToken { get; set; } = string.Empty;

    /// <summary>
    /// Set by Connect your Account. Acme CRM issues a new refresh token with every refresh.
    /// </summary>
    [FgProperty(PropertyTypes.Masked, "RefreshToken", "Set by Connect your Account. Used to renew the access token.")]
    public string RefreshToken { get; set; } = string.Empty;

    /// <summary>
    /// Set by Acquire Metadata so people can see which account the Connection uses.
    /// </summary>
    [FgProperty(PropertyTypes.Default, "AccountName", "Set by Acquire Metadata. The Acme CRM account this Connection signs in to.")]
    public string AccountName { get; set; } = string.Empty;

    /// <summary>
    /// Set by Acquire Metadata: the account's custom contact fields as JSON, used to build templates.
    /// </summary>
    /// <remarks>
    /// <see cref="PropertyTypes.Large"/> keeps a potentially big value out of the main Connection
    /// form. Flowgear saves Large properties only from <see cref="AcquireMetadataAsync"/>.
    /// </remarks>
    [FgProperty(PropertyTypes.Large, "ContactFields", "Set by Acquire Metadata. The account's custom contact fields.", ParameterDisplayAs.Multiline)]
    public string ContactFields { get; set; } = string.Empty;

    /// <summary>
    /// Locks the saved Connection and returns its current property values.
    /// </summary>
    /// <remarks>
    /// Flowgear supplies the two delegates; they are never shown or saved. Together they let one
    /// Workflow run refresh the tokens while other runs using the same Connection wait, so two runs
    /// never spend the same refresh token. See <see cref="RefreshAccessTokenAsync"/>.
    /// </remarks>
    [FgDelegate]
    public LockAndGetConnectionAsync? LockAndGetConnection { get; set; }

    /// <summary>
    /// Saves the supplied property values and releases the lock taken by <see cref="LockAndGetConnection"/>.
    /// </summary>
    [FgDelegate]
    public UnlockAndSetConnectionAsync? UnlockAndSetConnection { get; set; }

    /// <summary>
    /// Returns the HTTP client used for every request: the one client shared by all Connections.
    /// </summary>
    /// <remarks>
    /// A method rather than a property, so Flowgear does not treat it as a Connection setting.
    /// Tests override it to send requests to a fake API.
    /// </remarks>
    protected internal virtual HttpClient GetHttpClient() => AcmeCrmClient.SharedHttpClient;

    /// <summary>
    /// Builds the Acme CRM sign-in page address that Connect your Account opens.
    /// </summary>
    /// <param name="callbackUri">Where Acme CRM must send the browser after sign-in. Flowgear supplies it.</param>
    /// <returns>The authorization URL.</returns>
    [FgMethod.Connection.GetOAuthUri]
    public string GetOAuthUri(string callbackUri)
    {
        EnsureClientConfigured();

        var query = HttpUtility.ParseQueryString(string.Empty);
        query[AcmeCrmConstants.RESPONSE_TYPE_FIELD] = AcmeCrmConstants.CODE_FIELD;
        query[AcmeCrmConstants.CLIENT_ID_FIELD] = ClientId;
        query[AcmeCrmConstants.REDIRECT_URI_FIELD] = callbackUri;
        query[AcmeCrmConstants.SCOPE_FIELD] = string.IsNullOrWhiteSpace(Scope) ? AcmeCrmConstants.DEFAULT_SCOPE : Scope;

        return $"{AcmeCrmConstants.AUTHORIZE_URL}?{query}";
    }

    /// <summary>
    /// Exchanges the code from the sign-in redirect for tokens and stores them on the Connection.
    /// </summary>
    /// <param name="callbackUri">The same callback URI passed to <see cref="GetOAuthUri"/>. The token request must repeat it.</param>
    /// <param name="redirectUri">The full URI Acme CRM redirected to, including the <c>code</c> query parameter.</param>
    /// <param name="cancellationToken">Signalled when the request is abandoned.</param>
    /// <remarks>
    /// A production Connection should also follow the provider's guidance on <c>state</c> and PKCE.
    /// </remarks>
    [FgMethod.Connection.GetOAuthConnectionProperties]
    public async Task GetOAuthConnectionPropertiesAsync(string callbackUri, string redirectUri, CancellationToken cancellationToken = default)
    {
        EnsureClientConfigured();

        var query = HttpUtility.ParseQueryString(new Uri(redirectUri).Query);
        if (query[AcmeCrmConstants.ERROR_FIELD] is { Length: > 0 } error)
        {
            throw new InvalidOperationException(AcmeCrmConstants.FormatSignInDeclined(error));
        }

        var code = query[AcmeCrmConstants.CODE_FIELD];
        if (string.IsNullOrEmpty(code))
        {
            throw new InvalidOperationException(AcmeCrmConstants.NO_AUTHORIZATION_CODE);
        }

        var tokens = await AcmeCrmClient.RequestTokensAsync(GetHttpClient(), new Dictionary<string, string>
        {
            [AcmeCrmConstants.GRANT_TYPE_FIELD] = AcmeCrmConstants.AUTHORIZATION_CODE_GRANT,
            [AcmeCrmConstants.CODE_FIELD] = code,
            [AcmeCrmConstants.REDIRECT_URI_FIELD] = callbackUri,
            [AcmeCrmConstants.CLIENT_ID_FIELD] = ClientId,
            [AcmeCrmConstants.CLIENT_SECRET_FIELD] = ClientSecret
        }, cancellationToken);

        ApplyTokens(tokens);
    }

    /// <summary>
    /// Reads the account name and custom contact fields and stores them on the Connection.
    /// </summary>
    /// <param name="cancellationToken">Signalled when the request is abandoned.</param>
    /// <remarks>
    /// Caching metadata on the Connection keeps template requests fast and stops every designer
    /// action from calling the API. Run it again after fields change in Acme CRM.
    /// </remarks>
    [FgMethod.Connection.AcquireMetadata]
    public async Task AcquireMetadataAsync(CancellationToken cancellationToken = default)
    {
        var client = new AcmeCrmClient(this);

        AccountName = await client.GetAccountNameAsync(cancellationToken);
        var fields = await client.GetContactFieldsAsync(cancellationToken);
        ContactFields = JsonSerializer.Serialize(fields, ContactField.JsonOptions);
    }

    /// <summary>
    /// Checks that the Connection can call the API. Throws to report a problem.
    /// </summary>
    /// <param name="cancellationToken">Signalled when the test is abandoned.</param>
    /// <remarks>
    /// Uses a cheap authenticated request. It also refreshes an expired access token, which is why
    /// the Console reloads the Connection after a test.
    /// </remarks>
    [FgMethod.Connection.ConnectionTest]
    public async Task TestAsync(CancellationToken cancellationToken = default)
    {
        _ = await new AcmeCrmClient(this).GetAccountNameAsync(cancellationToken);
    }

    /// <summary>
    /// Gets new tokens after the API rejected <paramref name="rejectedAccessToken"/>.
    /// </summary>
    /// <param name="rejectedAccessToken">The access token the API just refused.</param>
    /// <param name="cancellationToken">Signalled when the request is abandoned.</param>
    /// <remarks>
    /// Another Workflow run may have refreshed the tokens since this one loaded the Connection.
    /// Using the old refresh token again would fail, because Acme CRM rotates it. So under the lock:
    /// if the saved access token has changed, adopt the saved tokens; otherwise refresh and save.
    /// </remarks>
    internal async Task RefreshAccessTokenAsync(string rejectedAccessToken, CancellationToken cancellationToken)
    {
        if (LockAndGetConnection is null || UnlockAndSetConnection is null)
        {
            // No saved Connection to coordinate with, for example in unit tests: refresh this copy only.
            await RefreshTokensAsync(cancellationToken);
            return;
        }

        var saved = await LockAndGetConnection();
        try
        {
            var savedAccessToken = saved.GetValueOrDefault(nameof(AccessToken))?.ToString();
            if (!string.IsNullOrEmpty(savedAccessToken) && savedAccessToken != rejectedAccessToken)
            {
                AccessToken = savedAccessToken;
                RefreshToken = saved.GetValueOrDefault(nameof(RefreshToken))?.ToString() ?? RefreshToken;
                return;
            }

            await RefreshTokensAsync(cancellationToken);
            saved[nameof(AccessToken)] = AccessToken;
            saved[nameof(RefreshToken)] = RefreshToken;
        }
        finally
        {
            // Always release the lock, saving whatever is in the dictionary, even if the refresh failed.
            await UnlockAndSetConnection(saved);
        }
    }

    /// <summary>
    /// Throws a message the user can act on when the Connection has not been signed in.
    /// </summary>
    internal void EnsureSignedIn()
    {
        EnsureClientConfigured();
        if (string.IsNullOrEmpty(AccessToken) || string.IsNullOrEmpty(RefreshToken))
        {
            throw new InvalidOperationException(AcmeCrmConstants.NOT_SIGNED_IN);
        }
    }

    /// <summary>
    /// Throws before any request when the app registration details are missing.
    /// </summary>
    private void EnsureClientConfigured()
    {
        if (string.IsNullOrWhiteSpace(ClientId) || string.IsNullOrWhiteSpace(ClientSecret))
        {
            throw new InvalidOperationException(AcmeCrmConstants.CLIENT_NOT_CONFIGURED);
        }
    }

    /// <summary>
    /// Spends the refresh token for new tokens and applies them to this copy of the Connection.
    /// </summary>
    private async Task RefreshTokensAsync(CancellationToken cancellationToken)
    {
        var tokens = await AcmeCrmClient.RequestTokensAsync(GetHttpClient(), new Dictionary<string, string>
        {
            [AcmeCrmConstants.GRANT_TYPE_FIELD] = AcmeCrmConstants.REFRESH_TOKEN_GRANT,
            [AcmeCrmConstants.REFRESH_TOKEN_FIELD] = RefreshToken,
            [AcmeCrmConstants.CLIENT_ID_FIELD] = ClientId,
            [AcmeCrmConstants.CLIENT_SECRET_FIELD] = ClientSecret
        }, cancellationToken);

        ApplyTokens(tokens);
    }

    /// <summary>
    /// Stores new tokens, keeping the current refresh token when the provider did not send one.
    /// </summary>
    private void ApplyTokens(AcmeCrmTokens tokens)
    {
        AccessToken = tokens.AccessToken;

        // Some providers omit the refresh token when it has not changed.
        if (!string.IsNullOrEmpty(tokens.RefreshToken))
        {
            RefreshToken = tokens.RefreshToken;
        }
    }
}
