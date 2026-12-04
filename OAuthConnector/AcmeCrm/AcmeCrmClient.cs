using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Web;

namespace Flowgear.Samples.AcmeCrm;

/// <summary>
/// Calls the Acme CRM REST API for one Connection.
/// </summary>
/// <remarks>
/// Acme CRM is a made-up API used to show the pattern. Replace the URLs and payloads in
/// <see cref="AcmeCrmConstants"/> with your provider's. Every request carries the Connection's
/// access token; when the API answers 401 Unauthorized, the client refreshes the token once
/// through the Connection and retries that request.
/// </remarks>
internal sealed class AcmeCrmClient(AcmeCrmConnection connection)
{
    /// <summary>
    /// One client shared by every Connection, so sockets are reused rather than exhausted.
    /// </summary>
    /// <remarks>
    /// Pooled connections are recycled so DNS changes are seen. The client itself never times
    /// out; each request applies <see cref="AcmeCrmConstants.REQUEST_TIMEOUT"/> through cancellation.
    /// </remarks>
    internal static readonly HttpClient SharedHttpClient = new(new SocketsHttpHandler
    {
        PooledConnectionLifetime = AcmeCrmConstants.POOLED_CONNECTION_LIFETIME
    })
    {
        Timeout = Timeout.InfiniteTimeSpan
    };

    /// <summary>
    /// Reads the name of the signed-in account.
    /// </summary>
    public async Task<string> GetAccountNameAsync(CancellationToken cancellationToken)
    {
        var account = await SendAsync(HttpMethod.Get, AcmeCrmConstants.ACCOUNT_PATH, null, cancellationToken);
        return account[AcmeCrmConstants.NAME_FIELD]?.GetValue<string>() ?? string.Empty;
    }

    /// <summary>
    /// Reads the account's custom contact field definitions.
    /// </summary>
    public async Task<List<ContactField>> GetContactFieldsAsync(CancellationToken cancellationToken)
    {
        var response = await SendAsync(HttpMethod.Get, AcmeCrmConstants.CONTACT_FIELDS_PATH, null, cancellationToken);
        return response[AcmeCrmConstants.DATA_FIELD].Deserialize<List<ContactField>>(ContactField.JsonOptions) ?? [];
    }

    /// <summary>
    /// Reads one page of up to <see cref="AcmeCrmConstants.PAGE_SIZE"/> contacts.
    /// </summary>
    /// <param name="modifiedSince">
    /// Only return contacts changed after this time, or all contacts when <see langword="null"/>.
    /// A time with no time zone (<see cref="DateTimeKind.Unspecified"/>) is taken to be UTC.
    /// </param>
    /// <param name="cursor">The cursor from the previous page, or <see langword="null"/> for the first page.</param>
    /// <param name="cancellationToken">Signalled when the Workflow is stopped.</param>
    /// <exception cref="InvalidOperationException">The API returned more contacts than were asked for.</exception>
    public async Task<ContactPage> ListContactsAsync(DateTime? modifiedSince, string? cursor, CancellationToken cancellationToken)
    {
        var query = HttpUtility.ParseQueryString(string.Empty);
        query[AcmeCrmConstants.LIMIT_QUERY] = AcmeCrmConstants.PAGE_SIZE.ToString(CultureInfo.InvariantCulture);
        if (modifiedSince is { } since)
        {
            query[AcmeCrmConstants.MODIFIED_SINCE_QUERY] = ToUtc(since).ToString("O", CultureInfo.InvariantCulture);
        }

        if (cursor is not null)
        {
            query[AcmeCrmConstants.CURSOR_QUERY] = cursor;
        }

        var response = await SendAsync(HttpMethod.Get, $"{AcmeCrmConstants.CONTACTS_PATH}?{query}", null, cancellationToken);
        var contacts = DetachObjects(response[AcmeCrmConstants.DATA_FIELD] as JsonArray);

        if (contacts.Count > AcmeCrmConstants.PAGE_SIZE)
        {
            throw new InvalidOperationException(AcmeCrmConstants.FormatOversizedPage(contacts.Count));
        }

        return new ContactPage(contacts, response[AcmeCrmConstants.NEXT_CURSOR_FIELD]?.GetValue<string>());
    }

    /// <summary>
    /// Creates or updates up to <see cref="AcmeCrmConstants.MAX_BATCH_SIZE"/> contacts in one request.
    /// </summary>
    /// <param name="matchField">The contact field that identifies an existing contact.</param>
    /// <param name="contacts">The contacts to send. They are copied into the request body.</param>
    /// <param name="cancellationToken">Signalled when the Workflow is stopped.</param>
    /// <returns>The API's result object for each contact, in the order sent.</returns>
    /// <exception cref="InvalidOperationException">The API did not return one result object per contact.</exception>
    public async Task<List<JsonObject>> UpsertContactsAsync(
        string matchField,
        IReadOnlyList<JsonObject> contacts,
        CancellationToken cancellationToken)
    {
        var body = new JsonObject
        {
            [AcmeCrmConstants.MATCH_ON_FIELD] = matchField,
            [AcmeCrmConstants.CONTACTS_FIELD] = new JsonArray([.. contacts.Select(contact => contact.DeepClone())])
        };

        var response = await SendAsync(HttpMethod.Post, AcmeCrmConstants.BATCH_UPSERT_PATH, body, cancellationToken);
        var results = response[AcmeCrmConstants.RESULTS_FIELD] as JsonArray ?? [];

        if (results.Count != contacts.Count)
        {
            throw new InvalidOperationException(AcmeCrmConstants.FormatResultCountMismatch(results.Count, contacts.Count));
        }

        for (var index = 0; index < results.Count; index++)
        {
            if (results[index] is not JsonObject)
            {
                throw new InvalidOperationException(AcmeCrmConstants.FormatUnexpectedResult(index + 1));
            }
        }

        return DetachObjects(results);
    }

    /// <summary>
    /// Calls the token endpoint for an authorization code or a refresh token.
    /// </summary>
    /// <remarks>
    /// Static because it runs before the Connection has an access token.
    /// </remarks>
    internal static async Task<AcmeCrmTokens> RequestTokensAsync(
        HttpClient httpClient,
        Dictionary<string, string> form,
        CancellationToken cancellationToken)
    {
        // Disposing the request also disposes its form content.
        using var request = new HttpRequestMessage(HttpMethod.Post, AcmeCrmConstants.TOKEN_URL)
        {
            Content = new FormUrlEncodedContent(form)
        };
        using var response = await SendWithTimeoutAsync(httpClient, request, cancellationToken);
        var json = await ReadJsonAsync(response, cancellationToken) as JsonObject;

        if (!response.IsSuccessStatusCode)
        {
            var error = json?[AcmeCrmConstants.ERROR_FIELD]?.ToString() ?? AcmeCrmConstants.UNKNOWN_OAUTH_ERROR;
            throw new InvalidOperationException(AcmeCrmConstants.FormatTokenRequestRejected((int)response.StatusCode, error));
        }

        var accessToken = json?[AcmeCrmConstants.ACCESS_TOKEN_FIELD]?.GetValue<string>();
        if (string.IsNullOrEmpty(accessToken))
        {
            throw new InvalidOperationException(AcmeCrmConstants.NO_ACCESS_TOKEN);
        }

        return new AcmeCrmTokens(accessToken, json?[AcmeCrmConstants.REFRESH_TOKEN_FIELD]?.GetValue<string>());
    }

    /// <summary>
    /// Converts a filter time to UTC, treating a time with no time zone as UTC already.
    /// </summary>
    /// <remarks>
    /// <see cref="DateTime.ToUniversalTime"/> would treat an unspecified time as local, so the
    /// result would depend on the time zone of the server running the Workflow.
    /// </remarks>
    internal static DateTime ToUtc(DateTime value) =>
        value.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(value, DateTimeKind.Utc) : value.ToUniversalTime();

    /// <summary>
    /// Sends an API request, refreshing the access token and retrying once after a 401 response.
    /// </summary>
    /// <exception cref="InvalidOperationException">The API returned an error or a body that is not a JSON object.</exception>
    private async Task<JsonObject> SendAsync(HttpMethod method, string path, JsonNode? body, CancellationToken cancellationToken)
    {
        connection.EnsureSignedIn();

        var accessToken = connection.AccessToken;
        var response = await SendOnceAsync(method, path, body, accessToken, cancellationToken);

        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            response.Dispose();
            await connection.RefreshAccessTokenAsync(accessToken, cancellationToken);
            response = await SendOnceAsync(method, path, body, connection.AccessToken, cancellationToken);
        }

        using (response)
        {
            var json = await ReadJsonAsync(response, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                throw new InvalidOperationException(AcmeCrmConstants.FormatApiError(
                    (int)response.StatusCode, response.ReasonPhrase, method.Method, path, Truncate(json?.ToJsonString())));
            }

            return json as JsonObject
                ?? throw new InvalidOperationException(AcmeCrmConstants.FormatNotJsonObject(method.Method, path));
        }
    }

    /// <summary>
    /// Sends one API request with the given access token.
    /// </summary>
    private async Task<HttpResponseMessage> SendOnceAsync(
        HttpMethod method,
        string path,
        JsonNode? body,
        string accessToken,
        CancellationToken cancellationToken)
    {
        // A new request each time: an HttpRequestMessage cannot be sent twice.
        using var request = new HttpRequestMessage(method, new Uri(new Uri(AcmeCrmConstants.API_BASE_URL), path));
        request.Headers.Authorization = new AuthenticationHeaderValue(AcmeCrmConstants.BEARER_SCHEME, accessToken);
        if (body is not null)
        {
            request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, AcmeCrmConstants.JSON_MEDIA_TYPE);
        }

        return await SendWithTimeoutAsync(connection.GetHttpClient(), request, cancellationToken);
    }

    /// <summary>
    /// Sends a request, cancelling it after <see cref="AcmeCrmConstants.REQUEST_TIMEOUT"/>.
    /// </summary>
    /// <exception cref="TimeoutException">The request timed out. Cancelling the Workflow still throws <see cref="OperationCanceledException"/>.</exception>
    private static async Task<HttpResponseMessage> SendWithTimeoutAsync(
        HttpClient httpClient,
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(AcmeCrmConstants.REQUEST_TIMEOUT);

        try
        {
            return await httpClient.SendAsync(request, timeout.Token);
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException(
                AcmeCrmConstants.FormatTimedOut(request.Method.Method, request.RequestUri!.AbsolutePath), exception);
        }
    }

    /// <summary>
    /// Reads the response body as JSON, or as a JSON string when the body is not valid JSON.
    /// </summary>
    /// <remarks>
    /// This buffers the whole body. That is safe here because pages are capped at
    /// <see cref="AcmeCrmConstants.PAGE_SIZE"/> contacts and batches at
    /// <see cref="AcmeCrmConstants.MAX_BATCH_SIZE"/>, so no response is large.
    /// </remarks>
    private static async Task<JsonNode?> ReadJsonAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var content = await response.Content.ReadAsStringAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(content))
        {
            return null;
        }

        try
        {
            return JsonNode.Parse(content);
        }
        catch (JsonException)
        {
            return JsonValue.Create(content);
        }
    }

    /// <summary>
    /// Takes the objects out of a parsed array so they can be returned without copying.
    /// </summary>
    /// <remarks>
    /// A JSON node can belong to only one parent. Clearing the array releases its items, so a
    /// later Step can add them to another document.
    /// </remarks>
    private static List<JsonObject> DetachObjects(JsonArray? array)
    {
        if (array is null)
        {
            return [];
        }

        var items = array.OfType<JsonObject>().ToList();
        array.Clear();
        return items;
    }

    /// <summary>
    /// Shortens an error body so an exception message stays readable.
    /// </summary>
    private static string Truncate(string? value)
    {
        if (value is null)
        {
            return string.Empty;
        }

        return value.Length <= AcmeCrmConstants.MAX_ERROR_DETAIL_LENGTH
            ? value
            : value[..AcmeCrmConstants.MAX_ERROR_DETAIL_LENGTH] + "…";
    }
}
