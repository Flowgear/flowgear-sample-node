namespace AcmeCrm.Tests;

/// <summary>
/// Literals shared by the Acme CRM tests. Production names and messages come from <c>AcmeCrmConstants</c>.
/// </summary>
internal static class AcmeCrmTestConstants
{
    internal const string CALLBACK_URI = "https://app.flowgear.example/oauth/callback";
    internal const string CLIENT_ID = "client id";
    internal const string CLIENT_SECRET = "secret";
    internal const string ACCESS_TOKEN_1 = "access-1";
    internal const string REFRESH_TOKEN_1 = "refresh-1";
    internal const string ACCESS_TOKEN_2 = "access-2";
    internal const string REFRESH_TOKEN_2 = "refresh-2";
    internal const string ACCOUNT_NAME = "Contoso";
    internal const string TOKEN_PATH = "/oauth/token";
    internal const string ACCOUNT_PATH = "/v1/account";
    internal const string CONTACTS_PATH = "/v1/contacts";
    internal const string BLOCKED_EMAIL = "bad@example.com";
    internal const string BLOCKED_MESSAGE = "Email is blocked.";
    internal const string SECOND_PAGE_CURSOR = "page-2";
    internal const string CUSTOM_TEXT_FIELD = "loyalty_tier";
    internal const string CUSTOM_NUMBER_FIELD = "score";

    /// <summary>Custom fields as Acquire Metadata caches them: one text field and one number field.</summary>
    internal const string CUSTOM_FIELDS_JSON =
        $$"""[{"name":"{{CUSTOM_TEXT_FIELD}}","label":"Loyalty tier","type":"string"},{"name":"{{CUSTOM_NUMBER_FIELD}}","label":"Score","type":"number"}]""";
}
