using Flowgear.Samples.AcmeCrm;

namespace AcmeCrm.Tests;

/// <summary>
/// A Connection that sends its requests to a <see cref="FakeAcmeCrm"/> instead of the network.
/// </summary>
/// <remarks>
/// The test seam lives here, in the test project, so the production Connection carries no
/// test-only members. Dispose it to release the fake client.
/// </remarks>
internal sealed class AcmeCrmTestConnection : AcmeCrmConnection, IDisposable
{
    private readonly HttpClient _httpClient;

    /// <summary>
    /// Creates a Connection with client credentials but no tokens.
    /// </summary>
    public AcmeCrmTestConnection(FakeAcmeCrm api)
    {
        _httpClient = new HttpClient(api);
        ClientId = AcmeCrmTestConstants.CLIENT_ID;
        ClientSecret = AcmeCrmTestConstants.CLIENT_SECRET;
    }

    /// <summary>
    /// Creates a Connection that has been through Connect your Account.
    /// </summary>
    public static AcmeCrmTestConnection SignedIn(FakeAcmeCrm api) => new(api)
    {
        AccessToken = AcmeCrmTestConstants.ACCESS_TOKEN_1,
        RefreshToken = AcmeCrmTestConstants.REFRESH_TOKEN_1
    };

    /// <inheritdoc />
    public void Dispose() => _httpClient.Dispose();

    /// <inheritdoc />
    protected internal override HttpClient GetHttpClient() => _httpClient;
}
