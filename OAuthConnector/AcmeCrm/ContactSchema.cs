using System.Text.Json;

namespace Flowgear.Samples.AcmeCrm;

/// <summary>
/// The fields every Acme CRM contact has, plus helpers for the account's custom fields.
/// </summary>
internal static class ContactSchema
{
    /// <summary>
    /// Standard fields with a sample value each. Templates show the samples in the designer.
    /// </summary>
    /// <remarks>
    /// Read-only fields are set by Acme CRM, so they appear in List Contacts output but not in
    /// Upsert Contacts input.
    /// </remarks>
    public static readonly IReadOnlyList<(string Name, Type Type, object Sample, bool ReadOnly)> StandardFields =
    [
        (AcmeCrmConstants.ID_FIELD, typeof(string), AcmeCrmConstants.SAMPLE_CONTACT_ID, true),
        (AcmeCrmConstants.EMAIL_FIELD, typeof(string), "ada@example.com", false),
        (AcmeCrmConstants.FIRST_NAME_FIELD, typeof(string), "Ada", false),
        (AcmeCrmConstants.LAST_NAME_FIELD, typeof(string), "Lovelace", false),
        (AcmeCrmConstants.EXTERNAL_ID_FIELD, typeof(string), "ERP-1001", false),
        (AcmeCrmConstants.UPDATED_AT_FIELD, typeof(DateTime), new DateTime(2026, 1, 15, 9, 30, 0, DateTimeKind.Utc), true)
    ];

    /// <summary>
    /// Maps a match option to the contact's JSON field name.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="matchOn"/> is not a defined option.</exception>
    public static string GetFieldName(ContactMatchField matchOn) => matchOn switch
    {
        ContactMatchField.Email => AcmeCrmConstants.EMAIL_FIELD,
        ContactMatchField.ExternalId => AcmeCrmConstants.EXTERNAL_ID_FIELD,
        _ => throw new ArgumentException(AcmeCrmConstants.FormatUnsupportedMatchField(matchOn), nameof(matchOn))
    };

    /// <summary>
    /// Reads the custom fields cached by Acquire Metadata. Empty until it has run.
    /// </summary>
    public static IReadOnlyList<ContactField> GetCustomFields(AcmeCrmConnection connection)
    {
        if (string.IsNullOrWhiteSpace(connection.ContactFields))
        {
            return [];
        }

        return JsonSerializer.Deserialize<List<ContactField>>(connection.ContactFields, ContactField.JsonOptions) ?? [];
    }

    /// <summary>
    /// Maps an Acme CRM field type to the CLR type and sample value shown in templates.
    /// </summary>
    /// <remarks>Unknown types are described as text, using the field's label as the sample.</remarks>
    public static (Type Type, object Sample) Describe(ContactField field) => field.Type switch
    {
        AcmeCrmConstants.NUMBER_FIELD_TYPE => (typeof(decimal), 0m),
        AcmeCrmConstants.BOOLEAN_FIELD_TYPE => (typeof(bool), false),
        AcmeCrmConstants.DATE_FIELD_TYPE => (typeof(DateTime), AcmeCrmConstants.SAMPLE_DATE),
        _ => (typeof(string), field.Label)
    };
}
