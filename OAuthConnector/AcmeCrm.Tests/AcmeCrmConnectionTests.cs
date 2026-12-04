using System.Net;
using System.Text.Json.Nodes;
using System.Web;
using Flowgear.Samples.AcmeCrm;

namespace AcmeCrm.Tests;

/// <summary>
/// Covers the Connection methods behind the Console buttons, and token refresh.
/// </summary>
[TestClass]
public sealed class AcmeCrmConnectionTests
{
    [TestMethod]
    public void GetOAuthUri_BuildsTheAuthorizationRequest()
    {
        var connection = new AcmeCrmConnection { ClientId = AcmeCrmTestConstants.CLIENT_ID, ClientSecret = AcmeCrmTestConstants.CLIENT_SECRET };

        var uri = new Uri(connection.GetOAuthUri(AcmeCrmTestConstants.CALLBACK_URI));
        var query = HttpUtility.ParseQueryString(uri.Query);

        Assert.AreEqual(new Uri(AcmeCrmConstants.AUTHORIZE_URL).GetLeftPart(UriPartial.Path), uri.GetLeftPart(UriPartial.Path));
        Assert.AreEqual(AcmeCrmConstants.CODE_FIELD, query[AcmeCrmConstants.RESPONSE_TYPE_FIELD]);
        Assert.AreEqual(AcmeCrmTestConstants.CLIENT_ID, query[AcmeCrmConstants.CLIENT_ID_FIELD]);
        Assert.AreEqual(AcmeCrmTestConstants.CALLBACK_URI, query[AcmeCrmConstants.REDIRECT_URI_FIELD]);
        Assert.AreEqual(AcmeCrmConstants.DEFAULT_SCOPE, query[AcmeCrmConstants.SCOPE_FIELD]);
    }

    [TestMethod]
    public void GetOAuthUri_RequiresClientCredentials()
    {
        var exception = Assert.ThrowsExactly<InvalidOperationException>(() => new AcmeCrmConnection().GetOAuthUri(AcmeCrmTestConstants.CALLBACK_URI));

        Assert.AreEqual(AcmeCrmConstants.CLIENT_NOT_CONFIGURED, exception.Message);
    }

    [TestMethod]
    public async Task GetOAuthConnectionPropertiesAsync_ExchangesTheCodeForTokens()
    {
        const string code = "abc123";
        var api = new FakeAcmeCrm(_ => FakeAcmeCrm.Tokens(AcmeCrmTestConstants.ACCESS_TOKEN_1, AcmeCrmTestConstants.REFRESH_TOKEN_1));
        using var connection = new AcmeCrmTestConnection(api);

        await connection.GetOAuthConnectionPropertiesAsync(AcmeCrmTestConstants.CALLBACK_URI, $"{AcmeCrmTestConstants.CALLBACK_URI}?code={code}");

        Assert.AreEqual(AcmeCrmTestConstants.ACCESS_TOKEN_1, connection.AccessToken);
        Assert.AreEqual(AcmeCrmTestConstants.REFRESH_TOKEN_1, connection.RefreshToken);

        var form = HttpUtility.ParseQueryString(api.Requests.Single().Body!);
        Assert.AreEqual(AcmeCrmConstants.AUTHORIZATION_CODE_GRANT, form[AcmeCrmConstants.GRANT_TYPE_FIELD]);
        Assert.AreEqual(code, form[AcmeCrmConstants.CODE_FIELD]);
        Assert.AreEqual(AcmeCrmTestConstants.CALLBACK_URI, form[AcmeCrmConstants.REDIRECT_URI_FIELD]);
    }

    [TestMethod]
    [DataRow("?error=access_denied", "access_denied")]
    [DataRow("?state=xyz", null)]
    public async Task GetOAuthConnectionPropertiesAsync_ReportsAnIncompleteSignIn(string redirectQuery, string? error)
    {
        var api = new FakeAcmeCrm(_ => throw new AssertFailedException("No token request expected."));
        using var connection = new AcmeCrmTestConnection(api);

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            () => connection.GetOAuthConnectionPropertiesAsync(AcmeCrmTestConstants.CALLBACK_URI, AcmeCrmTestConstants.CALLBACK_URI + redirectQuery));

        var expected = error is null ? AcmeCrmConstants.NO_AUTHORIZATION_CODE : AcmeCrmConstants.FormatSignInDeclined(error);
        Assert.AreEqual(expected, exception.Message);
    }

    [TestMethod]
    public async Task AcquireMetadataAsync_CachesTheAccountNameAndCustomFields()
    {
        var api = new FakeAcmeCrm(request => request.Path switch
        {
            AcmeCrmTestConstants.ACCOUNT_PATH => FakeAcmeCrm.Json(new JsonObject { [AcmeCrmConstants.NAME_FIELD] = AcmeCrmTestConstants.ACCOUNT_NAME }),
            _ => FakeAcmeCrm.Json(new JsonObject { [AcmeCrmConstants.DATA_FIELD] = JsonNode.Parse(AcmeCrmTestConstants.CUSTOM_FIELDS_JSON) })
        });
        using var connection = AcmeCrmTestConnection.SignedIn(api);

        await connection.AcquireMetadataAsync();

        Assert.AreEqual(AcmeCrmTestConstants.ACCOUNT_NAME, connection.AccountName);
        Assert.IsTrue(JsonNode.DeepEquals(JsonNode.Parse(AcmeCrmTestConstants.CUSTOM_FIELDS_JSON), JsonNode.Parse(connection.ContactFields)));
        Assert.IsTrue(api.Requests.All(request => request.BearerToken == AcmeCrmTestConstants.ACCESS_TOKEN_1));
    }

    [TestMethod]
    public async Task TestAsync_RequiresASignedInConnection()
    {
        using var connection = new AcmeCrmTestConnection(new FakeAcmeCrm(_ => throw new AssertFailedException("No request expected.")));

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => connection.TestAsync());

        Assert.AreEqual(AcmeCrmConstants.NOT_SIGNED_IN, exception.Message);
    }

    [TestMethod]
    public async Task TestAsync_ReportsAnApiFailure()
    {
        const string detail = "Down for maintenance";
        var api = new FakeAcmeCrm(_ => FakeAcmeCrm.Json(JsonValue.Create(detail)!, HttpStatusCode.ServiceUnavailable));
        using var connection = AcmeCrmTestConnection.SignedIn(api);

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => connection.TestAsync());

        Assert.AreEqual(
            AcmeCrmConstants.FormatApiError((int)HttpStatusCode.ServiceUnavailable, "Service Unavailable", HttpMethod.Get.Method, AcmeCrmConstants.ACCOUNT_PATH, $"\"{detail}\""),
            exception.Message);
    }

    [TestMethod]
    public async Task TestAsync_RejectsAResponseThatIsNotAJsonObject()
    {
        var api = new FakeAcmeCrm(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("<html>Sign in</html>") });
        using var connection = AcmeCrmTestConnection.SignedIn(api);

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => connection.TestAsync());

        Assert.AreEqual(AcmeCrmConstants.FormatNotJsonObject(HttpMethod.Get.Method, AcmeCrmConstants.ACCOUNT_PATH), exception.Message);
    }

    [TestMethod]
    public async Task ExpiredToken_IsRefreshedOnceAndTheRequestRetried()
    {
        var api = FakeAcmeCrm.WithExpiredToken();
        using var connection = AcmeCrmTestConnection.SignedIn(api);

        await connection.TestAsync();

        Assert.AreEqual(AcmeCrmTestConstants.ACCESS_TOKEN_2, connection.AccessToken);
        Assert.AreEqual(AcmeCrmTestConstants.REFRESH_TOKEN_2, connection.RefreshToken);
        CollectionAssert.AreEqual(
            new[] { AcmeCrmTestConstants.ACCOUNT_PATH, AcmeCrmTestConstants.TOKEN_PATH, AcmeCrmTestConstants.ACCOUNT_PATH },
            api.Requests.Select(request => request.Path).ToArray());
        Assert.AreEqual(AcmeCrmConstants.REFRESH_TOKEN_GRANT, HttpUtility.ParseQueryString(api.Requests[1].Body!)[AcmeCrmConstants.GRANT_TYPE_FIELD]);
    }

    [TestMethod]
    public async Task ExpiredToken_IsRefreshedUnderTheLockAndSaved()
    {
        var saved = new Dictionary<string, object?>
        {
            [nameof(AcmeCrmConnection.AccessToken)] = AcmeCrmTestConstants.ACCESS_TOKEN_1,
            [nameof(AcmeCrmConnection.RefreshToken)] = AcmeCrmTestConstants.REFRESH_TOKEN_1
        };
        Dictionary<string, object?>? savedOnUnlock = null;
        using var connection = AcmeCrmTestConnection.SignedIn(FakeAcmeCrm.WithExpiredToken());
        connection.LockAndGetConnection = () => Task.FromResult(saved);
        connection.UnlockAndSetConnection = values => { savedOnUnlock = values; return Task.CompletedTask; };

        await connection.TestAsync();

        Assert.IsNotNull(savedOnUnlock);
        Assert.AreEqual(AcmeCrmTestConstants.ACCESS_TOKEN_2, savedOnUnlock[nameof(AcmeCrmConnection.AccessToken)]);
        Assert.AreEqual(AcmeCrmTestConstants.REFRESH_TOKEN_2, savedOnUnlock[nameof(AcmeCrmConnection.RefreshToken)]);
    }

    [TestMethod]
    public async Task ExpiredToken_UsesTokensAnotherRunAlreadyRefreshed()
    {
        const string otherAccessToken = "access-from-other-run";
        var api = new FakeAcmeCrm(request => request switch
        {
            { Path: AcmeCrmTestConstants.TOKEN_PATH } => throw new AssertFailedException("The refresh token must not be spent twice."),
            { BearerToken: AcmeCrmTestConstants.ACCESS_TOKEN_1 } => new HttpResponseMessage(HttpStatusCode.Unauthorized),
            _ => FakeAcmeCrm.Json(new JsonObject { [AcmeCrmConstants.NAME_FIELD] = AcmeCrmTestConstants.ACCOUNT_NAME })
        });
        var unlocked = false;
        using var connection = AcmeCrmTestConnection.SignedIn(api);
        connection.LockAndGetConnection = () => Task.FromResult(new Dictionary<string, object?>
        {
            [nameof(AcmeCrmConnection.AccessToken)] = otherAccessToken,
            [nameof(AcmeCrmConnection.RefreshToken)] = "refresh-from-other-run"
        });
        connection.UnlockAndSetConnection = _ => { unlocked = true; return Task.CompletedTask; };

        await connection.TestAsync();

        Assert.AreEqual(otherAccessToken, connection.AccessToken);
        Assert.AreEqual(otherAccessToken, api.Requests.Last().BearerToken);
        Assert.IsTrue(unlocked);
    }

    [TestMethod]
    public async Task FailedRefresh_ReleasesTheLockAndReportsOnlyTheErrorCode()
    {
        const string errorCode = "invalid_grant";
        var api = new FakeAcmeCrm(request => request switch
        {
            // Some providers echo the request back in an error; none of it may reach the message.
            { Path: AcmeCrmTestConstants.TOKEN_PATH } => FakeAcmeCrm.Json(new JsonObject
            {
                [AcmeCrmConstants.ERROR_FIELD] = errorCode,
                [AcmeCrmConstants.CLIENT_SECRET_FIELD] = AcmeCrmTestConstants.CLIENT_SECRET,
                [AcmeCrmConstants.REFRESH_TOKEN_FIELD] = AcmeCrmTestConstants.REFRESH_TOKEN_1
            }, HttpStatusCode.BadRequest),
            _ => new HttpResponseMessage(HttpStatusCode.Unauthorized)
        });
        var unlocked = false;
        using var connection = AcmeCrmTestConnection.SignedIn(api);
        connection.LockAndGetConnection = () => Task.FromResult(new Dictionary<string, object?>
        {
            [nameof(AcmeCrmConnection.AccessToken)] = AcmeCrmTestConstants.ACCESS_TOKEN_1
        });
        connection.UnlockAndSetConnection = _ => { unlocked = true; return Task.CompletedTask; };

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => connection.TestAsync());

        Assert.AreEqual(AcmeCrmConstants.FormatTokenRequestRejected((int)HttpStatusCode.BadRequest, errorCode), exception.Message);
        Assert.IsTrue(unlocked);
    }
}
