using System.Text.Json.Nodes;

namespace Flowgear.Samples.AcmeCrm;

/// <summary>
/// The result for one contact sent to Upsert Contacts, and the <c>Response</c> row it becomes.
/// </summary>
/// <param name="IsSuccess">Whether the contact was saved.</param>
/// <param name="Message">A short, user-facing outcome: created, updated, or why it failed.</param>
/// <param name="Response">
/// The row returned to the Workflow: Acme CRM's result fields plus an <c>Outcome</c> object with
/// <c>IsSuccess</c>, <c>Message</c> and <c>Request</c>, a copy of the input contact.
/// </param>
internal sealed record UpsertOutcome(bool IsSuccess, string Message, JsonObject Response)
{
    /// <summary>
    /// A contact that was not sent, or that the API rejected.
    /// </summary>
    /// <param name="contact">The input contact, or <see langword="null"/> when the input item was empty.</param>
    /// <param name="message">Why the contact was not saved.</param>
    /// <param name="apiResult">The API's result for the contact, when it was sent.</param>
    public static UpsertOutcome Failed(JsonObject? contact, string message, JsonObject? apiResult = null) =>
        Create(isSuccess: false, message, contact, apiResult ?? []);

    /// <summary>
    /// Turns the API's result for a sent contact into an outcome. A result with an <c>error</c> failed.
    /// </summary>
    public static UpsertOutcome FromApiResult(JsonObject contact, JsonObject apiResult)
    {
        if (apiResult[AcmeCrmConstants.ERROR_FIELD]?.ToString() is { Length: > 0 } error)
        {
            return Failed(contact, error, apiResult);
        }

        var created = apiResult[AcmeCrmConstants.CREATED_FIELD] is JsonValue value && value.TryGetValue(out bool isCreated) && isCreated;
        var message = created ? AcmeCrmConstants.CONTACT_CREATED_MESSAGE : AcmeCrmConstants.CONTACT_UPDATED_MESSAGE;
        return Create(isSuccess: true, message, contact, apiResult);
    }

    /// <summary>
    /// Adds the <c>Outcome</c> object to the API's result fields.
    /// </summary>
    /// <remarks>
    /// <c>Outcome</c> replaces any provider field of the same name, so a Workflow can always rely on
    /// it. Only the input contact is copied, not the whole row.
    /// </remarks>
    private static UpsertOutcome Create(bool isSuccess, string message, JsonObject? contact, JsonObject response)
    {
        response[AcmeCrmConstants.OUTCOME_PROPERTY_NAME] = new JsonObject
        {
            [AcmeCrmConstants.OUTCOME_IS_SUCCESS_PROPERTY_NAME] = isSuccess,
            [AcmeCrmConstants.OUTCOME_MESSAGE_PROPERTY_NAME] = message,
            [AcmeCrmConstants.OUTCOME_REQUEST_PROPERTY_NAME] = contact?.DeepClone()
        };

        return new UpsertOutcome(isSuccess, message, response);
    }
}
