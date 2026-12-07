using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Flowgear.Sdk;
using Flowgear.Sdk.Types;

namespace Flowgear.Samples.AcmeCrm;

/// <summary>
/// Reads and writes contacts in bulk through an OAuth-protected REST API.
/// </summary>
/// <remarks>
/// <para>
/// Both Methods stream: List Contacts yields contacts page by page, and Upsert Contacts reads its
/// input and sends it in batches. Large data sets therefore never need to fit in memory.
/// Contacts are <see cref="JsonObject"/> records because each account can add custom fields;
/// the templates describe their fields to the designer.
/// </para>
/// <para>
/// Each Method does its first real unit of work, the first page or the first batch, before it
/// returns. A bad Connection or bad first record therefore fails the Step that received it,
/// not the Step that first reads a result.
/// </para>
/// <para>
/// <see cref="SupportedClusters.Anywhere"/> lets Workflows on the cloud runtime and on local
/// runtimes use the Node. A local runtime can reach the API whenever its network allows, and a
/// Connector for an on-premises system needs one. Restrict a Node to
/// <see cref="SupportedClusters.CloudRuntime"/> only when it needs services available only in
/// the cloud.
/// </para>
/// </remarks>
[FgNode("v2.SampleAcmeCrm", "Sample Acme CRM", SupportedClusters.Anywhere, "acme-crm.svg")]
public sealed class AcmeCrmNode
{
    /// <summary>
    /// Reads contacts, following the API's pages.
    /// </summary>
    /// <param name="connection">The signed-in Acme CRM Connection.</param>
    /// <param name="modifiedSince">
    /// Only read contacts changed after this time. Leave empty to read all contacts. A time with no
    /// time zone is taken to be UTC.
    /// </param>
    /// <param name="cancellationToken">Signalled when the Workflow is stopped.</param>
    /// <param name="log">Writes to the Workflow log. Flowgear supplies it.</param>
    /// <returns>The contacts, returned as <c>Response</c>, one row per contact.</returns>
    /// <remarks>
    /// The first page is read before the Method returns. Later pages are read only as downstream
    /// Steps consume contacts. Paging stops with an error if the API returns an oversized page,
    /// repeats a page, or exceeds <see cref="AcmeCrmConstants.MAX_PAGES"/> pages, so a provider that
    /// ignores the cursor cannot make it run forever.
    /// </remarks>
    [FgMethod.Invoke(NodeTypes.Connector, "List Contacts", "Reads contacts, optionally only those changed since a date.",
        AcmeCrmConstants.RESPONSE_RETURN)]
    public async Task<IAsyncEnumerable<JsonObject>> ListContactsAsync(
        [FgParameter(AcmeCrmConstants.CONNECTION_PARAMETER, AcmeCrmConstants.CONNECTION_PARAMETER_DESCRIPTION)]
        AcmeCrmConnection connection,
        [FgParameter(AcmeCrmConstants.MODIFIED_SINCE_PARAMETER, "Only read contacts changed after this time. Leave empty to read all contacts.")]
        DateTime? modifiedSince = null,
        CancellationToken cancellationToken = default,
        [FgLogger] Action<LogLevel, object?, Exception?>? log = null)
    {
        var client = CreateClient(connection);
        var firstPage = await client.ListContactsAsync(modifiedSince, cursor: null, cancellationToken);

        return ReadRemainingPagesAsync(client, modifiedSince, firstPage, log, cancellationToken);
    }

    /// <summary>
    /// Creates or updates contacts in batches of up to <see cref="AcmeCrmConstants.MAX_BATCH_SIZE"/>.
    /// </summary>
    /// <param name="connection">The signed-in Acme CRM Connection.</param>
    /// <param name="matchOn">The field that identifies an existing contact.</param>
    /// <param name="contacts">The contacts to save. Each needs a value for the match field.</param>
    /// <param name="cancellationToken">Signalled when the Workflow is stopped.</param>
    /// <param name="log">Writes to the Workflow log. Flowgear supplies it.</param>
    /// <returns>
    /// One row per input contact, in input order, returned as <c>Response</c>. Each row holds the
    /// API's result fields and an <c>Outcome</c> object with <c>IsSuccess</c>, <c>Message</c> and
    /// <c>Request</c>, a copy of the input contact.
    /// </returns>
    /// <remarks>
    /// <para>
    /// The first batch is sent before the Method returns. If the first contact is empty, has no
    /// match value or is rejected by the API, the Method throws, so nothing else runs.
    /// </para>
    /// <para>
    /// Once the first contact has been saved, a later contact that is empty, has no match value or
    /// is rejected becomes a failed row, and the contacts after it still run. A contact without a
    /// match value is never sent. A failed request, such as a lost connection or an expired
    /// sign-in, still stops the Step.
    /// </para>
    /// </remarks>
    [FgMethod.Invoke(NodeTypes.Connector, "Upsert Contacts", "Creates or updates contacts in bulk.", AcmeCrmConstants.RESPONSE_RETURN)]
    public async Task<IAsyncEnumerable<JsonObject>> UpsertContactsAsync(
        [FgParameter(AcmeCrmConstants.CONNECTION_PARAMETER, AcmeCrmConstants.CONNECTION_PARAMETER_DESCRIPTION)]
        AcmeCrmConnection connection,
        [FgParameter(AcmeCrmConstants.MATCH_ON_PARAMETER, "The field that identifies an existing contact.")]
        ContactMatchField matchOn,
        [FgParameter(AcmeCrmConstants.CONTACTS_PARAMETER, "The contacts to create or update.")]
        IAsyncEnumerable<JsonObject?> contacts,
        CancellationToken cancellationToken = default,
        [FgLogger] Action<LogLevel, object?, Exception?>? log = null)
    {
        // An unbound stream is not an empty one: fail before touching the Connection.
        if (contacts is null)
        {
            throw new InvalidOperationException(AcmeCrmConstants.FormatNotProvided(AcmeCrmConstants.CONTACTS_PARAMETER));
        }

        var matchField = ContactSchema.GetFieldName(matchOn);
        var client = CreateClient(connection);

        var input = contacts.GetAsyncEnumerator(cancellationToken);
        int recordsRead;
        List<UpsertOutcome> firstOutcomes;
        try
        {
            var firstBatch = await ReadBatchAsync(input, matchField, firstRecordNumber: 1);
            recordsRead = firstBatch.Count;
            firstOutcomes = recordsRead == 0 ? [] : await SendFirstBatchAsync(client, matchField, firstBatch, cancellationToken);
        }
        catch
        {
            await input.DisposeAsync();
            throw;
        }

        if (recordsRead == 0)
        {
            // Nothing to send: release the input now rather than when the empty result is read.
            await input.DisposeAsync();
            return AsyncEnumerable.Empty<JsonObject>();
        }

        return WriteRemainingBatchesAsync(client, matchField, input, recordsRead, firstOutcomes, log, cancellationToken);
    }

    /// <summary>
    /// Offers the List Contacts templates.
    /// </summary>
    /// <param name="connection">The Connection whose cached metadata adds custom fields.</param>
    /// <param name="templateKey"><see langword="null"/> to list templates, or the key of the template to return in full.</param>
    [FgMethod.GetTemplates(nameof(ListContactsAsync))]
    public IAsyncEnumerable<Template> GetListContactsTemplatesAsync(
        [FgParameter(AcmeCrmConstants.CONNECTION_PARAMETER, AcmeCrmConstants.CONNECTION_PARAMETER_DESCRIPTION)]
        AcmeCrmConnection connection,
        string? templateKey) =>
        AcmeCrmTemplates.GetListContactsTemplates(connection, templateKey).ToAsyncEnumerable();

    /// <summary>
    /// Offers the Upsert Contacts templates.
    /// </summary>
    /// <param name="connection">The Connection whose cached metadata adds custom fields.</param>
    /// <param name="templateKey"><see langword="null"/> to list templates, or the key of the template to return in full.</param>
    [FgMethod.GetTemplates(nameof(UpsertContactsAsync))]
    public IAsyncEnumerable<Template> GetUpsertContactsTemplatesAsync(
        [FgParameter(AcmeCrmConstants.CONNECTION_PARAMETER, AcmeCrmConstants.CONNECTION_PARAMETER_DESCRIPTION)]
        AcmeCrmConnection connection,
        string? templateKey) =>
        AcmeCrmTemplates.GetUpsertContactsTemplates(connection, templateKey).ToAsyncEnumerable();

    /// <summary>
    /// Checks the Connection was supplied and creates a client for it.
    /// </summary>
    private static AcmeCrmClient CreateClient(AcmeCrmConnection? connection) =>
        new(connection ?? throw new InvalidOperationException(AcmeCrmConstants.FormatNotProvided(AcmeCrmConstants.CONNECTION_PARAMETER)));

    /// <summary>
    /// Yields the first page, then reads and yields each later page as the stream is consumed.
    /// </summary>
    private static async IAsyncEnumerable<JsonObject> ReadRemainingPagesAsync(
        AcmeCrmClient client,
        DateTime? modifiedSince,
        ContactPage page,
        Action<LogLevel, object?, Exception?>? log,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var count = 0;
        var pagesRead = 1;
        while (true)
        {
            foreach (var contact in page.Contacts)
            {
                count++;
                yield return contact;
            }

            if (page.NextCursor is null)
            {
                break;
            }

            if (pagesRead >= AcmeCrmConstants.MAX_PAGES)
            {
                throw new InvalidOperationException(AcmeCrmConstants.FormatPageCapReached());
            }

            var next = await client.ListContactsAsync(modifiedSince, page.NextCursor, cancellationToken);
            pagesRead++;
            EnsurePageAdvanced(page, next);
            page = next;
        }

        log?.Invoke(LogLevel.Information, AcmeCrmConstants.FormatContactsRead(count), null);
    }

    /// <summary>
    /// Throws when a page repeats the previous one, so a provider that ignores the cursor cannot loop forever.
    /// </summary>
    /// <remarks>
    /// A page repeats when it hands back the same cursor or starts with the same contact.
    /// Two pages that alternate are stopped by <see cref="AcmeCrmConstants.MAX_PAGES"/> instead.
    /// </remarks>
    private static void EnsurePageAdvanced(ContactPage previous, ContactPage next)
    {
        var sameCursor = next.NextCursor is not null && next.NextCursor == previous.NextCursor;
        var sameFirstContact = next.FirstId is not null && next.FirstId == previous.FirstId;

        if (sameCursor || sameFirstContact)
        {
            throw new InvalidOperationException(AcmeCrmConstants.REPEATED_PAGE);
        }
    }

    /// <summary>
    /// Sends the first batch, throwing if its first contact cannot be saved.
    /// </summary>
    /// <remarks>
    /// Throwing here, while the Method is awaited, stops the Step before any result is read. The
    /// rest of the first batch has already been sent when the API rejects the first contact.
    /// </remarks>
    private static async Task<List<UpsertOutcome>> SendFirstBatchAsync(
        AcmeCrmClient client,
        string matchField,
        List<PendingContact> batch,
        CancellationToken cancellationToken)
    {
        if (batch[0].Problem is { } problem)
        {
            throw new InvalidOperationException(problem);
        }

        var outcomes = await SendBatchAsync(client, matchField, batch, cancellationToken);
        if (!outcomes[0].IsSuccess)
        {
            throw new InvalidOperationException(AcmeCrmConstants.FormatContactRejected(batch[0].RecordNumber, outcomes[0].Message));
        }

        return outcomes;
    }

    /// <summary>
    /// Yields the first batch's rows, then reads, sends and yields each later batch.
    /// </summary>
    /// <remarks>
    /// Owns <paramref name="input"/> and disposes it when the stream ends or is abandoned.
    /// </remarks>
    private static async IAsyncEnumerable<JsonObject> WriteRemainingBatchesAsync(
        AcmeCrmClient client,
        string matchField,
        IAsyncEnumerator<JsonObject?> input,
        int recordsRead,
        List<UpsertOutcome> outcomes,
        Action<LogLevel, object?, Exception?>? log,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var saved = 0;

        await using (input)
        {
            while (outcomes.Count > 0)
            {
                foreach (var outcome in outcomes)
                {
                    saved += outcome.IsSuccess ? 1 : 0;
                    yield return outcome.Response;
                }

                var batch = await ReadBatchAsync(input, matchField, recordsRead + 1);
                recordsRead += batch.Count;
                outcomes = await SendBatchAsync(client, matchField, batch, cancellationToken);
            }
        }

        // Counts only: never log contact data.
        log?.Invoke(LogLevel.Information, AcmeCrmConstants.FormatContactsUpserted(saved, recordsRead), null);
    }

    /// <summary>
    /// Reads up to <see cref="AcmeCrmConstants.MAX_BATCH_SIZE"/> input contacts, noting any that cannot be sent.
    /// </summary>
    private static async Task<List<PendingContact>> ReadBatchAsync(
        IAsyncEnumerator<JsonObject?> input,
        string matchField,
        int firstRecordNumber)
    {
        var batch = new List<PendingContact>();

        while (batch.Count < AcmeCrmConstants.MAX_BATCH_SIZE && await input.MoveNextAsync())
        {
            var recordNumber = firstRecordNumber + batch.Count;
            var contact = input.Current;
            var matchValue = contact?[matchField] is JsonValue value ? value.ToString() : null;
            batch.Add(new PendingContact(recordNumber, contact, FindProblem(contact, matchValue, matchField, recordNumber)));
        }

        return batch;
    }

    /// <summary>
    /// Says why a contact cannot be sent, or returns <see langword="null"/> when it can.
    /// </summary>
    /// <remarks>
    /// <paramref name="matchValue"/> is <see langword="null"/> when the field is missing, an object
    /// or a list; none of those can identify a contact.
    /// </remarks>
    private static string? FindProblem(JsonObject? contact, string? matchValue, string matchField, int recordNumber)
    {
        if (contact is null)
        {
            return AcmeCrmConstants.FormatEmptyContact(recordNumber);
        }

        if (string.IsNullOrWhiteSpace(matchValue))
        {
            return AcmeCrmConstants.FormatMissingMatchValue(recordNumber, matchField);
        }

        return null;
    }

    /// <summary>
    /// Sends a batch's valid contacts in one request and returns one outcome per contact, in input order.
    /// </summary>
    private static async Task<List<UpsertOutcome>> SendBatchAsync(
        AcmeCrmClient client,
        string matchField,
        List<PendingContact> batch,
        CancellationToken cancellationToken)
    {
        var valid = batch.Where(pending => pending.Problem is null).ToList();
        var apiResults = valid.Count == 0
            ? []
            : await client.UpsertContactsAsync(matchField, [.. valid.Select(pending => pending.Contact!)], cancellationToken);

        var apiResultByRecord = valid
            .Zip(apiResults, (pending, result) => (pending.RecordNumber, result))
            .ToDictionary(pair => pair.RecordNumber, pair => pair.result);

        return [.. batch.Select(pending => pending.Problem is { } problem
            ? UpsertOutcome.Failed(pending.Contact, problem)
            : UpsertOutcome.FromApiResult(pending.Contact!, apiResultByRecord[pending.RecordNumber]))];
    }

    /// <summary>
    /// An input contact waiting to be sent, or one that cannot be sent because of <paramref name="Problem"/>.
    /// </summary>
    private sealed record PendingContact(int RecordNumber, JsonObject? Contact, string? Problem);
}
