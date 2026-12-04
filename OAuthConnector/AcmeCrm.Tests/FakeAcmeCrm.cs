using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Flowgear.Samples.AcmeCrm;

namespace AcmeCrm.Tests;

/// <summary>
/// Stands in for the Acme CRM API. Each test supplies a responder and inspects the requests sent.
/// </summary>
/// <param name="respond">Builds the response to each request.</param>
internal sealed class FakeAcmeCrm(Func<RecordedRequest, HttpResponseMessage> respond) : HttpMessageHandler
{
    /// <summary>Every request received, in order.</summary>
    public List<RecordedRequest> Requests { get; } = [];

    /// <summary>A JSON response with the given status.</summary>
    public static HttpResponseMessage Json(JsonNode body, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(body.ToJsonString(), Encoding.UTF8, AcmeCrmConstants.JSON_MEDIA_TYPE) };

    /// <summary>A token endpoint response carrying the given tokens.</summary>
    public static HttpResponseMessage Tokens(string accessToken, string refreshToken) => Json(new JsonObject
    {
        [AcmeCrmConstants.ACCESS_TOKEN_FIELD] = accessToken,
        [AcmeCrmConstants.REFRESH_TOKEN_FIELD] = refreshToken
    });

    /// <summary>
    /// An API whose first access token has expired: it rejects that token, issues the second
    /// tokens from the token endpoint, and answers the account request for any other token.
    /// </summary>
    public static FakeAcmeCrm WithExpiredToken() => new(request => request switch
    {
        { Path: AcmeCrmTestConstants.TOKEN_PATH } => Tokens(AcmeCrmTestConstants.ACCESS_TOKEN_2, AcmeCrmTestConstants.REFRESH_TOKEN_2),
        { BearerToken: AcmeCrmTestConstants.ACCESS_TOKEN_1 } => new HttpResponseMessage(HttpStatusCode.Unauthorized),
        _ => Json(new JsonObject { [AcmeCrmConstants.NAME_FIELD] = AcmeCrmTestConstants.ACCOUNT_NAME })
    });

    /// <inheritdoc />
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        var recorded = new RecordedRequest(request.Method, request.RequestUri!, request.Headers.Authorization?.Parameter, body);
        Requests.Add(recorded);
        return respond(recorded);
    }
}
