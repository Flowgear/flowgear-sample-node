namespace Flowgear.Samples.AcmeCrm;

/// <summary>
/// Every name, limit and message the Node uses, in one place.
/// </summary>
/// <remarks>
/// Parameter and return names are part of the Workflow contract: templates and Step mappings use
/// them as keys, so the Methods' attributes and the templates read them from here. Provider wire
/// names, limits and messages live here too, so adapting the sample to a real API means editing
/// one file. Tests use the same constants and formatters rather than copying literals.
/// </remarks>
internal static class AcmeCrmConstants
{
    // Parameter and return names, shared by the Methods' attributes and the templates.

    /// <summary>The Connection Parameter on every Method.</summary>
    internal const string CONNECTION_PARAMETER = "Connection";

    /// <summary>The designer description of <see cref="CONNECTION_PARAMETER"/>.</summary>
    internal const string CONNECTION_PARAMETER_DESCRIPTION = "The Acme CRM Connection.";

    /// <summary>The optional filter on List Contacts.</summary>
    internal const string MODIFIED_SINCE_PARAMETER = "ModifiedSince";

    /// <summary>The match field choice on Upsert Contacts.</summary>
    internal const string MATCH_ON_PARAMETER = "MatchOn";

    /// <summary>The streamed input of Upsert Contacts.</summary>
    internal const string CONTACTS_PARAMETER = "Contacts";

    /// <summary>The return value name of both Methods: one JSON row per item.</summary>
    internal const string RESPONSE_RETURN = "Response";

    // The Outcome object added to every Upsert Contacts row.

    /// <summary>The property that holds the outcome of an Upsert Contacts row.</summary>
    internal const string OUTCOME_PROPERTY_NAME = "Outcome";

    /// <summary>Whether the row's contact was saved.</summary>
    internal const string OUTCOME_IS_SUCCESS_PROPERTY_NAME = "IsSuccess";

    /// <summary>A short, user-facing outcome for the row.</summary>
    internal const string OUTCOME_MESSAGE_PROPERTY_NAME = "Message";

    /// <summary>A copy of the input contact that produced the row.</summary>
    internal const string OUTCOME_REQUEST_PROPERTY_NAME = "Request";

    /// <summary>The row message when the API created a contact.</summary>
    internal const string CONTACT_CREATED_MESSAGE = "Contact created.";

    /// <summary>The row message when the API updated an existing contact.</summary>
    internal const string CONTACT_UPDATED_MESSAGE = "Contact updated.";

    // Template keys. Workflows store the key of the template they were built from.

    /// <summary>List Contacts: every contact.</summary>
    internal const string ALL_CONTACTS_TEMPLATE = "all-contacts";

    /// <summary>List Contacts: contacts changed since a date.</summary>
    internal const string CHANGED_CONTACTS_TEMPLATE = "changed-contacts";

    /// <summary>Upsert Contacts: match on email.</summary>
    internal const string MATCH_ON_EMAIL_TEMPLATE = "match-on-email";

    /// <summary>Upsert Contacts: match on external ID.</summary>
    internal const string MATCH_ON_EXTERNAL_ID_TEMPLATE = "match-on-external-id";

    // Endpoints. Acme CRM is made up: replace these with your provider's.

    /// <summary>The OAuth authorization endpoint.</summary>
    internal const string AUTHORIZE_URL = "https://auth.acmecrm.example/oauth/authorize";

    /// <summary>The OAuth token endpoint.</summary>
    internal const string TOKEN_URL = "https://auth.acmecrm.example/oauth/token";

    /// <summary>The base address for API requests. Paths below are relative to it.</summary>
    internal const string API_BASE_URL = "https://api.acmecrm.example/v1/";

    /// <summary>Returns the signed-in account.</summary>
    internal const string ACCOUNT_PATH = "account";

    /// <summary>Returns the account's custom contact field definitions.</summary>
    internal const string CONTACT_FIELDS_PATH = "contact-fields";

    /// <summary>Returns one page of contacts.</summary>
    internal const string CONTACTS_PATH = "contacts";

    /// <summary>Creates or updates up to <see cref="MAX_BATCH_SIZE"/> contacts.</summary>
    internal const string BATCH_UPSERT_PATH = "contacts/batch-upsert";

    /// <summary>The content type of API request bodies.</summary>
    internal const string JSON_MEDIA_TYPE = "application/json";

    /// <summary>The authorization scheme for API requests.</summary>
    internal const string BEARER_SCHEME = "Bearer";

    /// <summary>The scopes requested when the Connection's Scope is empty.</summary>
    internal const string DEFAULT_SCOPE = "contacts.read contacts.write";

    // OAuth wire names (RFC 6749).

    internal const string RESPONSE_TYPE_FIELD = "response_type";
    internal const string CODE_FIELD = "code";
    internal const string CLIENT_ID_FIELD = "client_id";
    internal const string CLIENT_SECRET_FIELD = "client_secret";
    internal const string REDIRECT_URI_FIELD = "redirect_uri";
    internal const string SCOPE_FIELD = "scope";
    internal const string GRANT_TYPE_FIELD = "grant_type";
    internal const string AUTHORIZATION_CODE_GRANT = "authorization_code";
    internal const string REFRESH_TOKEN_GRANT = "refresh_token";
    internal const string ACCESS_TOKEN_FIELD = "access_token";
    internal const string REFRESH_TOKEN_FIELD = "refresh_token";
    internal const string ERROR_FIELD = "error";

    /// <summary>Reported when the token endpoint's error response has no <c>error</c> code.</summary>
    internal const string UNKNOWN_OAUTH_ERROR = "unknown_error";

    // API wire names.

    internal const string DATA_FIELD = "data";
    internal const string NEXT_CURSOR_FIELD = "next_cursor";
    internal const string LIMIT_QUERY = "limit";
    internal const string MODIFIED_SINCE_QUERY = "modified_since";
    internal const string CURSOR_QUERY = "cursor";
    internal const string MATCH_ON_FIELD = "match_on";
    internal const string CONTACTS_FIELD = "contacts";
    internal const string RESULTS_FIELD = "results";
    internal const string NAME_FIELD = "name";
    internal const string ID_FIELD = "id";
    internal const string CREATED_FIELD = "created";
    internal const string EMAIL_FIELD = "email";
    internal const string EXTERNAL_ID_FIELD = "external_id";
    internal const string FIRST_NAME_FIELD = "first_name";
    internal const string LAST_NAME_FIELD = "last_name";
    internal const string UPDATED_AT_FIELD = "updated_at";

    // Custom field types returned by the contact-fields endpoint. Anything else is treated as text.

    internal const string NUMBER_FIELD_TYPE = "number";
    internal const string BOOLEAN_FIELD_TYPE = "boolean";
    internal const string DATE_FIELD_TYPE = "date";

    // Template samples.

    /// <summary>The sample contact ID shown in templates.</summary>
    internal const string SAMPLE_CONTACT_ID = "ct_01HZX3";

    /// <summary>The sample shown for date fields in templates.</summary>
    internal static readonly DateTime SAMPLE_DATE = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>The sample rejection shown for the <c>error</c> field of Upsert Contacts rows.</summary>
    internal const string SAMPLE_REJECTION = "Email is blocked.";

    // Limits.

    /// <summary>
    /// The most contacts the batch upsert endpoint accepts in one request, as Acme CRM documents.
    /// </summary>
    internal const int MAX_BATCH_SIZE = 100;

    /// <summary>
    /// Contacts requested per page. Acme CRM documents 100 as the maximum <c>limit</c>.
    /// </summary>
    internal const int PAGE_SIZE = 100;

    /// <summary>
    /// The most pages one List Contacts call reads: one million contacts at <see cref="PAGE_SIZE"/>.
    /// </summary>
    /// <remarks>
    /// A provider that ignores the cursor could otherwise return pages forever. The repeated-page
    /// check compares only neighbouring pages, so this cap is what stops two pages that alternate.
    /// </remarks>
    internal const int MAX_PAGES = 10_000;

    /// <summary>How much of an API error body is included in an exception message.</summary>
    internal const int MAX_ERROR_DETAIL_LENGTH = 500;

    /// <summary>How long one API request may take, applied through cancellation.</summary>
    internal static readonly TimeSpan REQUEST_TIMEOUT = TimeSpan.FromSeconds(100);

    /// <summary>
    /// How long a pooled connection is reused, so DNS changes are picked up by the shared client.
    /// </summary>
    internal static readonly TimeSpan POOLED_CONNECTION_LIFETIME = TimeSpan.FromMinutes(5);

    // Messages a Workflow author sees.

    internal const string NOT_SIGNED_IN = "The Connection is not signed in. Click Connect your Account on the Connection.";
    internal const string CLIENT_NOT_CONFIGURED = "Enter the ClientId and ClientSecret on the Connection.";
    internal const string NO_AUTHORIZATION_CODE = "The Acme CRM sign-in redirect did not include an authorization code.";
    internal const string NO_ACCESS_TOKEN = "Acme CRM's token response did not include an access token.";
    internal const string REPEATED_PAGE = "Acme CRM returned the same page twice. Paging stopped so it cannot run forever.";

    /// <summary>A required Parameter is unbound. Every Flowgear Node uses this wording.</summary>
    internal static string FormatNotProvided(string parameterName) => $"{parameterName} was not provided.";

    internal static string FormatSignInDeclined(string error) => $"Acme CRM did not complete the sign-in: {error}.";

    /// <summary>
    /// Reports only the OAuth error code, because token endpoint responses can echo request values.
    /// </summary>
    internal static string FormatTokenRequestRejected(int statusCode, string error) =>
        $"Acme CRM rejected the token request ({statusCode}): {error}. Click Connect your Account to sign in again.";

    internal static string FormatApiError(int statusCode, string? reason, string method, string path, string detail) =>
        $"Acme CRM returned {statusCode} {reason} for {method} {path}: {detail}";

    internal static string FormatNotJsonObject(string method, string path) =>
        $"Acme CRM returned a response that is not a JSON object for {method} {path}.";

    internal static string FormatTimedOut(string method, string path) =>
        $"Acme CRM did not respond to {method} {path} within {REQUEST_TIMEOUT.TotalSeconds} seconds.";

    internal static string FormatOversizedPage(int count) =>
        $"Acme CRM returned {count} contacts for a page of {PAGE_SIZE}. Paging stopped so it cannot run forever.";

    internal static string FormatPageCapReached() =>
        $"List Contacts stopped after {MAX_PAGES} pages. Use ModifiedSince to read fewer contacts at a time.";

    internal static string FormatResultCountMismatch(int results, int contacts) =>
        $"Acme CRM returned {results} results for {contacts} contacts.";

    internal static string FormatUnexpectedResult(int recordNumber) =>
        $"Acme CRM returned a result for contact {recordNumber} that is not a JSON object.";

    internal static string FormatEmptyContact(int recordNumber) => $"Contact {recordNumber} is empty.";

    internal static string FormatMissingMatchValue(int recordNumber, string matchField) =>
        $"Contact {recordNumber} has no {matchField}.";

    internal static string FormatContactRejected(int recordNumber, string error) =>
        $"Contact {recordNumber} was not saved: {error}";

    internal static string FormatUnsupportedMatchField(ContactMatchField matchOn) =>
        $"MatchOn '{matchOn}' is not supported. Choose {string.Join(" or ", Enum.GetNames<ContactMatchField>())}.";

    internal static string FormatUnknownTemplate(string templateKey) => $"There is no template '{templateKey}'.";

    internal static string FormatContactsRead(int count) => $"Read {count} contacts from Acme CRM.";

    internal static string FormatContactsUpserted(int saved, int total) =>
        $"Upserted {saved} of {total} contacts; {total - saved} failed.";
}
