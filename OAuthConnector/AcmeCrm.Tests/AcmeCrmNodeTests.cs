using System.Globalization;
using System.Net;
using System.Text.Json.Nodes;
using Flowgear.Samples.AcmeCrm;

namespace AcmeCrm.Tests;

/// <summary>
/// Covers the bulk Methods against the fake API: what happens before and after each Method returns.
/// </summary>
/// <remarks>
/// Each test awaits the Method first and enumerates the returned stream separately, so it is
/// clear which failures stop the Step and which surface while results are read.
/// </remarks>
[TestClass]
public sealed class AcmeCrmNodeTests
{
    private readonly AcmeCrmNode _node = new();

    [TestMethod]
    public async Task ListContactsAsync_FollowsEveryPage()
    {
        var api = new FakeAcmeCrm(request => FakeAcmeCrm.Json(request.Uri.Query.Contains(AcmeCrmTestConstants.SECOND_PAGE_CURSOR)
            ? Page(null, Contact("c3"))
            : Page(AcmeCrmTestConstants.SECOND_PAGE_CURSOR, Contact("c1"), Contact("c2"))));
        var logs = new List<string?>();
        using var connection = AcmeCrmTestConnection.SignedIn(api);

        var contacts = await _node.ListContactsAsync(connection, log: (_, message, _) => logs.Add(message?.ToString()));

        Assert.HasCount(1, api.Requests, "Only the first page is read before the Method returns.");

        var rows = await contacts.ToListAsync();

        CollectionAssert.AreEqual(new[] { "c1", "c2", "c3" }, rows.Select(row => row[AcmeCrmConstants.ID_FIELD]!.ToString()).ToArray());
        Assert.IsTrue(rows.All(row => row.Parent is null), "Rows are detached from the parsed page, so later Steps can reuse them.");
        Assert.AreEqual(AcmeCrmConstants.PAGE_SIZE.ToString(CultureInfo.InvariantCulture), Query(api.Requests[0])[AcmeCrmConstants.LIMIT_QUERY]);
        Assert.AreEqual(AcmeCrmTestConstants.SECOND_PAGE_CURSOR, Query(api.Requests[1])[AcmeCrmConstants.CURSOR_QUERY]);
        CollectionAssert.AreEqual(new[] { AcmeCrmConstants.FormatContactsRead(3) }, logs);
    }

    [TestMethod]
    [DataRow(DateTimeKind.Utc)]
    [DataRow(DateTimeKind.Unspecified)]
    [DataRow(DateTimeKind.Local)]
    public async Task ListContactsAsync_SendsModifiedSinceAsUtc(DateTimeKind kind)
    {
        var api = new FakeAcmeCrm(_ => FakeAcmeCrm.Json(Page(null)));
        using var connection = AcmeCrmTestConnection.SignedIn(api);
        var modifiedSince = new DateTime(2026, 1, 1, 8, 30, 0, kind);

        await _node.ListContactsAsync(connection, modifiedSince);

        // An unspecified time is taken as UTC, not as the server's local time.
        var expected = kind == DateTimeKind.Local ? modifiedSince.ToUniversalTime() : DateTime.SpecifyKind(modifiedSince, DateTimeKind.Utc);
        Assert.AreEqual(expected.ToString("O", CultureInfo.InvariantCulture), Query(api.Requests.Single())[AcmeCrmConstants.MODIFIED_SINCE_QUERY]);
    }

    [TestMethod]
    public async Task ListContactsAsync_FailsTheStepWhenTheFirstPageFails()
    {
        var api = new FakeAcmeCrm(_ => new HttpResponseMessage(HttpStatusCode.Forbidden));
        using var connection = AcmeCrmTestConnection.SignedIn(api);

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => _node.ListContactsAsync(connection));

        var path = $"{AcmeCrmConstants.CONTACTS_PATH}?{AcmeCrmConstants.LIMIT_QUERY}={AcmeCrmConstants.PAGE_SIZE}";
        Assert.AreEqual(
            AcmeCrmConstants.FormatApiError((int)HttpStatusCode.Forbidden, "Forbidden", HttpMethod.Get.Method, path, string.Empty),
            exception.Message);
    }

    [TestMethod]
    public async Task ListContactsAsync_ReportsALaterPageFailureWhileReading()
    {
        var api = new FakeAcmeCrm(request => request.Uri.Query.Contains(AcmeCrmTestConstants.SECOND_PAGE_CURSOR)
            ? new HttpResponseMessage(HttpStatusCode.InternalServerError)
            : FakeAcmeCrm.Json(Page(AcmeCrmTestConstants.SECOND_PAGE_CURSOR, Contact("c1"))));
        using var connection = AcmeCrmTestConnection.SignedIn(api);
        var read = new List<JsonObject>();

        var contacts = await _node.ListContactsAsync(connection);
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(async () =>
        {
            await foreach (var contact in contacts)
            {
                read.Add(contact);
            }
        });

        Assert.HasCount(1, read, "The first page was returned before the second page failed.");
    }

    [TestMethod]
    public async Task ListContactsAsync_StopsOnAnOversizedPage()
    {
        var oversized = Enumerable.Range(0, AcmeCrmConstants.PAGE_SIZE + 1).Select(i => Contact($"c{i}")).ToArray();
        var api = new FakeAcmeCrm(_ => FakeAcmeCrm.Json(Page(AcmeCrmTestConstants.SECOND_PAGE_CURSOR, oversized)));
        using var connection = AcmeCrmTestConnection.SignedIn(api);

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => _node.ListContactsAsync(connection));

        Assert.AreEqual(AcmeCrmConstants.FormatOversizedPage(oversized.Length), exception.Message);
    }

    [TestMethod]
    [DataRow(true, false, DisplayName = "Same cursor")]
    [DataRow(false, true, DisplayName = "Same first contact")]
    public async Task ListContactsAsync_StopsOnARepeatedPage(bool repeatCursor, bool repeatFirstContact)
    {
        // A provider that ignores the cursor: every page hands back the same cursor or starts with the same contact.
        var api = new FakeAcmeCrm(request =>
        {
            var pageNumber = request.Uri.Query.Contains(AcmeCrmConstants.CURSOR_QUERY + "=") ? 2 : 1;
            return FakeAcmeCrm.Json(Page(
                repeatCursor ? AcmeCrmTestConstants.SECOND_PAGE_CURSOR : $"page-{pageNumber + 1}",
                Contact(repeatFirstContact ? "c1" : $"c{pageNumber}")));
        });
        using var connection = AcmeCrmTestConnection.SignedIn(api);

        var contacts = await _node.ListContactsAsync(connection);
        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(async () => await contacts.ToListAsync());

        Assert.AreEqual(AcmeCrmConstants.REPEATED_PAGE, exception.Message);
        Assert.HasCount(2, api.Requests);
    }

    [TestMethod]
    public async Task ListContactsAsync_StopsAtThePageCap()
    {
        // Two pages that point at each other: only the page cap can stop them.
        var api = new FakeAcmeCrm(request =>
        {
            var onPageB = request.Uri.Query.Contains("cursor=b");
            return FakeAcmeCrm.Json(Page(onPageB ? "a" : "b", Contact(onPageB ? "cb" : "ca")));
        });
        using var connection = AcmeCrmTestConnection.SignedIn(api);

        var contacts = await _node.ListContactsAsync(connection);
        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(async () => await contacts.ToListAsync());

        Assert.AreEqual(AcmeCrmConstants.FormatPageCapReached(), exception.Message);
        Assert.HasCount(AcmeCrmConstants.MAX_PAGES, api.Requests);
    }

    [TestMethod]
    public async Task ListContactsAsync_StopsWhenCancelled()
    {
        var api = new FakeAcmeCrm(_ => FakeAcmeCrm.Json(Page(AcmeCrmTestConstants.SECOND_PAGE_CURSOR, Contact("c1"))));
        using var connection = AcmeCrmTestConnection.SignedIn(api);
        using var cancellation = new CancellationTokenSource();

        var contacts = await _node.ListContactsAsync(connection, cancellationToken: cancellation.Token);
        await cancellation.CancelAsync();

        // HttpClient reports cancellation as TaskCanceledException, which derives from OperationCanceledException.
        await Assert.ThrowsAsync<OperationCanceledException>(async () => await contacts.ToListAsync());
        Assert.HasCount(1, api.Requests, "No page is requested after cancellation.");
    }

    [TestMethod]
    public async Task UpsertContactsAsync_SendsBatchesAndReturnsOneRowPerContact()
    {
        var api = new FakeAcmeCrm(UpsertResponder);
        var input = new TrackingAsyncEnumerable<JsonObject?>(Enumerable.Range(1, 150).Select(i => i switch
        {
            2 => new JsonObject { [AcmeCrmConstants.FIRST_NAME_FIELD] = "No email" },
            3 => Person(AcmeCrmTestConstants.BLOCKED_EMAIL),
            4 => null,
            _ => Person($"person{i}@example.com")
        }));
        var logs = new List<string?>();
        using var connection = AcmeCrmTestConnection.SignedIn(api);

        var stream = await _node.UpsertContactsAsync(connection, ContactMatchField.Email, input, log: (_, message, _) => logs.Add(message?.ToString()));
        Assert.HasCount(1, api.Requests, "The first batch is sent before the Method returns.");

        var rows = await stream.ToListAsync();

        Assert.HasCount(2, api.Requests);
        Assert.HasCount(AcmeCrmConstants.MAX_BATCH_SIZE - 2, Sent(api.Requests[0]), "Contacts without an email are not sent.");
        Assert.HasCount(50, Sent(api.Requests[1]));
        Assert.AreEqual(AcmeCrmConstants.EMAIL_FIELD, api.Requests[0].Json![AcmeCrmConstants.MATCH_ON_FIELD]!.ToString());

        Assert.HasCount(150, rows);
        AssertRow(rows[0], true, AcmeCrmConstants.CONTACT_CREATED_MESSAGE);
        Assert.AreEqual("id-person1@example.com", rows[0][AcmeCrmConstants.ID_FIELD]!.ToString());
        Assert.IsTrue(rows[0][AcmeCrmConstants.CREATED_FIELD]!.GetValue<bool>());
        AssertRow(rows[1], false, AcmeCrmConstants.FormatMissingMatchValue(2, AcmeCrmConstants.EMAIL_FIELD));
        AssertRow(rows[2], false, AcmeCrmTestConstants.BLOCKED_MESSAGE);
        Assert.AreEqual(AcmeCrmTestConstants.BLOCKED_MESSAGE, rows[2][AcmeCrmConstants.ERROR_FIELD]!.ToString(), "Acme CRM's own fields are kept.");
        AssertRow(rows[3], false, AcmeCrmConstants.FormatEmptyContact(4));
        Assert.IsNull(Outcome(rows[3])[AcmeCrmConstants.OUTCOME_REQUEST_PROPERTY_NAME]);
        Assert.IsTrue(JsonNode.DeepEquals(Person("person150@example.com"), Outcome(rows[149])[AcmeCrmConstants.OUTCOME_REQUEST_PROPERTY_NAME]));
        Assert.AreEqual(147, rows.Count(row => Outcome(row)[AcmeCrmConstants.OUTCOME_IS_SUCCESS_PROPERTY_NAME]!.GetValue<bool>()));
        Assert.IsTrue(input.Disposed);
        CollectionAssert.AreEqual(new[] { AcmeCrmConstants.FormatContactsUpserted(147, 150) }, logs);
    }

    [TestMethod]
    public async Task UpsertContactsAsync_ReportsAnUpdate()
    {
        var api = new FakeAcmeCrm(_ => FakeAcmeCrm.Json(new JsonObject
        {
            [AcmeCrmConstants.RESULTS_FIELD] = new JsonArray(new JsonObject { [AcmeCrmConstants.ID_FIELD] = "c1", [AcmeCrmConstants.CREATED_FIELD] = false })
        }));
        using var connection = AcmeCrmTestConnection.SignedIn(api);

        var rows = await (await _node.UpsertContactsAsync(connection, ContactMatchField.Email, Inputs(Person("a@example.com")))).ToListAsync();

        AssertRow(rows.Single(), true, AcmeCrmConstants.CONTACT_UPDATED_MESSAGE);
    }

    [TestMethod]
    public async Task UpsertContactsAsync_SendsNothingForEmptyInput()
    {
        var api = new FakeAcmeCrm(_ => throw new AssertFailedException("No request expected."));
        var input = new TrackingAsyncEnumerable<JsonObject?>([]);
        using var connection = AcmeCrmTestConnection.SignedIn(api);

        var stream = await _node.UpsertContactsAsync(connection, ContactMatchField.ExternalId, input);

        Assert.IsTrue(input.Disposed, "The input is released as soon as it is known to be empty.");
        Assert.HasCount(0, await stream.ToListAsync());
    }

    [TestMethod]
    public async Task UpsertContactsAsync_RequiresContacts()
    {
        // Checked before the Connection, which is also missing here.
        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            () => _node.UpsertContactsAsync(null!, ContactMatchField.Email, null!));

        Assert.AreEqual("Contacts was not provided.", exception.Message);
    }

    [TestMethod]
    public async Task UpsertContactsAsync_RejectsAnUnsupportedMatchField()
    {
        const ContactMatchField unsupported = (ContactMatchField)99;
        using var connection = AcmeCrmTestConnection.SignedIn(new FakeAcmeCrm(_ => throw new AssertFailedException("No request expected.")));

        var exception = await Assert.ThrowsExactlyAsync<ArgumentException>(
            () => _node.UpsertContactsAsync(connection, unsupported, Inputs(Person("a@example.com"))));

        Assert.StartsWith(AcmeCrmConstants.FormatUnsupportedMatchField(unsupported), exception.Message);
    }

    [TestMethod]
    [DataRow(0, DisplayName = "Empty contact")]
    [DataRow(1, DisplayName = "No email")]
    [DataRow(2, DisplayName = "Email is an object")]
    public async Task UpsertContactsAsync_FailsTheStepWhenTheFirstContactCannotBeSent(int problem)
    {
        JsonObject? first = problem switch
        {
            0 => null,
            1 => new JsonObject { [AcmeCrmConstants.FIRST_NAME_FIELD] = "Ada" },
            _ => new JsonObject { [AcmeCrmConstants.EMAIL_FIELD] = new JsonObject() }
        };
        var api = new FakeAcmeCrm(_ => throw new AssertFailedException("No request expected."));
        var input = new TrackingAsyncEnumerable<JsonObject?>([first, Person("b@example.com")]);
        using var connection = AcmeCrmTestConnection.SignedIn(api);

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            () => _node.UpsertContactsAsync(connection, ContactMatchField.Email, input));

        var expected = first is null ? AcmeCrmConstants.FormatEmptyContact(1) : AcmeCrmConstants.FormatMissingMatchValue(1, AcmeCrmConstants.EMAIL_FIELD);
        Assert.AreEqual(expected, exception.Message);
        Assert.IsTrue(input.Disposed);
    }

    [TestMethod]
    public async Task UpsertContactsAsync_FailsTheStepWhenTheApiRejectsTheFirstContact()
    {
        var api = new FakeAcmeCrm(UpsertResponder);
        var input = new TrackingAsyncEnumerable<JsonObject?>([Person(AcmeCrmTestConstants.BLOCKED_EMAIL), Person("b@example.com")]);
        using var connection = AcmeCrmTestConnection.SignedIn(api);

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            () => _node.UpsertContactsAsync(connection, ContactMatchField.Email, input));

        Assert.AreEqual(AcmeCrmConstants.FormatContactRejected(1, AcmeCrmTestConstants.BLOCKED_MESSAGE), exception.Message);
        Assert.IsTrue(input.Disposed);
    }

    [TestMethod]
    public async Task UpsertContactsAsync_FailsTheStepWhenTheResultsDoNotMatchTheContacts()
    {
        var api = new FakeAcmeCrm(_ => FakeAcmeCrm.Json(new JsonObject { [AcmeCrmConstants.RESULTS_FIELD] = new JsonArray() }));
        var input = new TrackingAsyncEnumerable<JsonObject?>([Person("a@example.com")]);
        using var connection = AcmeCrmTestConnection.SignedIn(api);

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            () => _node.UpsertContactsAsync(connection, ContactMatchField.Email, input));

        Assert.AreEqual(AcmeCrmConstants.FormatResultCountMismatch(0, 1), exception.Message);
        Assert.IsTrue(input.Disposed);
    }

    [TestMethod]
    public async Task UpsertContactsAsync_ReportsALaterBatchFailureWhileReading()
    {
        var api = new FakeAcmeCrm(request => Sent(request).Count == AcmeCrmConstants.MAX_BATCH_SIZE
            ? UpsertResponder(request)
            : new HttpResponseMessage(HttpStatusCode.InternalServerError));
        var input = new TrackingAsyncEnumerable<JsonObject?>(Enumerable.Range(1, AcmeCrmConstants.MAX_BATCH_SIZE + 1).Select(i => Person($"p{i}@example.com")));
        using var connection = AcmeCrmTestConnection.SignedIn(api);
        var read = 0;

        var stream = await _node.UpsertContactsAsync(connection, ContactMatchField.Email, input);
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(async () =>
        {
            await foreach (var _ in stream)
            {
                read++;
            }
        });

        Assert.AreEqual(AcmeCrmConstants.MAX_BATCH_SIZE, read, "The first batch's rows were returned before the second batch failed.");
        Assert.IsTrue(input.Disposed);
    }

    [TestMethod]
    public async Task UpsertContactsAsync_ReleasesTheInputWhenTheResultsAreAbandoned()
    {
        var api = new FakeAcmeCrm(UpsertResponder);
        var input = new TrackingAsyncEnumerable<JsonObject?>(Enumerable.Range(1, 3).Select(i => Person($"p{i}@example.com")));
        using var connection = AcmeCrmTestConnection.SignedIn(api);

        var stream = await _node.UpsertContactsAsync(connection, ContactMatchField.Email, input);
        await using (var results = stream.GetAsyncEnumerator())
        {
            Assert.IsTrue(await results.MoveNextAsync());
        }

        Assert.IsTrue(input.Disposed);
    }

    [TestMethod]
    public async Task UpsertContactsAsync_StopsWhenCancelled()
    {
        var api = new FakeAcmeCrm(_ => throw new AssertFailedException("No request expected."));
        var input = new TrackingAsyncEnumerable<JsonObject?>([Person("a@example.com")]);
        using var connection = AcmeCrmTestConnection.SignedIn(api);
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsExactlyAsync<OperationCanceledException>(
            () => _node.UpsertContactsAsync(connection, ContactMatchField.Email, input, cancellation.Token));

        Assert.IsTrue(input.Disposed);
    }

    /// <summary>
    /// Answers a batch upsert: rejects <see cref="AcmeCrmTestConstants.BLOCKED_EMAIL"/> and creates every other contact.
    /// </summary>
    private static HttpResponseMessage UpsertResponder(RecordedRequest request) => FakeAcmeCrm.Json(new JsonObject
    {
        [AcmeCrmConstants.RESULTS_FIELD] = new JsonArray([.. Sent(request).Select(contact =>
        {
            var email = contact![AcmeCrmConstants.EMAIL_FIELD]!.ToString();
            return (JsonNode)(email == AcmeCrmTestConstants.BLOCKED_EMAIL
                ? new JsonObject { [AcmeCrmConstants.ERROR_FIELD] = AcmeCrmTestConstants.BLOCKED_MESSAGE }
                : new JsonObject { [AcmeCrmConstants.ID_FIELD] = "id-" + email, [AcmeCrmConstants.CREATED_FIELD] = true });
        })])
    });

    private static void AssertRow(JsonObject row, bool isSuccess, string message)
    {
        Assert.AreEqual(isSuccess, Outcome(row)[AcmeCrmConstants.OUTCOME_IS_SUCCESS_PROPERTY_NAME]!.GetValue<bool>());
        Assert.AreEqual(message, Outcome(row)[AcmeCrmConstants.OUTCOME_MESSAGE_PROPERTY_NAME]!.ToString());
    }

    private static JsonObject Outcome(JsonObject row) => row[AcmeCrmConstants.OUTCOME_PROPERTY_NAME]!.AsObject();

    private static JsonArray Sent(RecordedRequest request) => request.Json![AcmeCrmConstants.CONTACTS_FIELD]!.AsArray();

    private static System.Collections.Specialized.NameValueCollection Query(RecordedRequest request) =>
        System.Web.HttpUtility.ParseQueryString(request.Uri.Query);

    private static JsonObject Page(string? nextCursor, params JsonObject[] contacts) => new()
    {
        [AcmeCrmConstants.DATA_FIELD] = new JsonArray([.. contacts]),
        [AcmeCrmConstants.NEXT_CURSOR_FIELD] = nextCursor
    };

    private static JsonObject Contact(string id) => new() { [AcmeCrmConstants.ID_FIELD] = id, [AcmeCrmConstants.EMAIL_FIELD] = $"{id}@example.com" };

    private static JsonObject Person(string email) => new() { [AcmeCrmConstants.EMAIL_FIELD] = email };

    private static IAsyncEnumerable<JsonObject?> Inputs(params JsonObject?[] contacts) => contacts.ToAsyncEnumerable();
}
