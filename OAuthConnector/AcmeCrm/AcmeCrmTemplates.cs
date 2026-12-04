using Flowgear.Sdk.Types;

namespace Flowgear.Samples.AcmeCrm;

/// <summary>
/// Builds the templates the designer offers for each Method.
/// </summary>
/// <remarks>
/// <para>
/// A template is a ready-made Step: preset Parameter values plus the shape of the data going in
/// and out. Templates matter most when a Method passes <c>JsonObject</c> records, because the
/// CLR type says nothing about their fields. Here the fields come from the standard contact
/// fields plus the custom fields that Acquire Metadata cached on the Connection.
/// </para>
/// <para>
/// Flowgear calls a GetTemplates Method twice: without a key to list the templates (key, name
/// and description only), then with the chosen key to get that one template in full. Parameter
/// and return names are the <c>FgParameter</c> display names and the Method's return value name.
/// </para>
/// <para>
/// Scalar fields carry a <c>Sample</c>. Object and collection fields carry no sample or value,
/// only child <c>Properties</c>. Only a Parameter the template should set has a <c>Value</c>.
/// </para>
/// </remarks>
internal static class AcmeCrmTemplates
{
    /// <summary>
    /// Templates for List Contacts.
    /// </summary>
    public static IEnumerable<Template> GetListContactsTemplates(AcmeCrmConnection connection, string? templateKey)
    {
        Template[] summaries =
        [
            Summary(AcmeCrmConstants.ALL_CONTACTS_TEMPLATE, "All contacts", "Reads every contact in the account."),
            Summary(AcmeCrmConstants.CHANGED_CONTACTS_TEMPLATE, "Contacts changed since a date",
                $"Reads contacts created or updated after {AcmeCrmConstants.MODIFIED_SINCE_PARAMETER}, for incremental syncs.")
        ];

        return Select(summaries, templateKey, template =>
        {
            template.Parameters = new(StringComparer.Ordinal)
            {
                [AcmeCrmConstants.CONNECTION_PARAMETER] = new Property(typeof(AcmeCrmConnection))
            };

            if (template.Key == AcmeCrmConstants.CHANGED_CONTACTS_TEMPLATE)
            {
                // A sample only: a List template must run as selected and return every contact.
                template.Parameters[AcmeCrmConstants.MODIFIED_SINCE_PARAMETER] = new Property(
                    typeof(DateTime),
                    sample: AcmeCrmConstants.SAMPLE_DATE,
                    description: "Only contacts changed after this time are read.");
            }

            template.Returns = new(StringComparer.Ordinal)
            {
                [AcmeCrmConstants.RESPONSE_RETURN] = Collection(
                    DescribeContactFields(connection, includeReadOnly: true),
                    "The contacts read from Acme CRM.")
            };
        });
    }

    /// <summary>
    /// Templates for Upsert Contacts, one per match field.
    /// </summary>
    public static IEnumerable<Template> GetUpsertContactsTemplates(AcmeCrmConnection connection, string? templateKey)
    {
        Template[] summaries =
        [
            Summary(AcmeCrmConstants.MATCH_ON_EMAIL_TEMPLATE, "Upsert contacts by email",
                "Creates contacts, or updates the contact with the same email address."),
            Summary(AcmeCrmConstants.MATCH_ON_EXTERNAL_ID_TEMPLATE, "Upsert contacts by external ID",
                "Creates contacts, or updates the contact with the same external_id.")
        ];

        return Select(summaries, templateKey, template =>
        {
            var matchOn = template.Key == AcmeCrmConstants.MATCH_ON_EMAIL_TEMPLATE ? ContactMatchField.Email : ContactMatchField.ExternalId;

            template.Parameters = new(StringComparer.Ordinal)
            {
                [AcmeCrmConstants.CONNECTION_PARAMETER] = new Property(typeof(AcmeCrmConnection)),

                // A value, not just a sample: choosing the template sets the Parameter.
                [AcmeCrmConstants.MATCH_ON_PARAMETER] = new Property(typeof(ContactMatchField), sample: matchOn, value: matchOn),
                [AcmeCrmConstants.CONTACTS_PARAMETER] = Collection(
                    DescribeContactFields(connection, includeReadOnly: false),
                    $"The contacts to save. Each one needs {ContactSchema.GetFieldName(matchOn)}.")
            };

            template.Returns = new(StringComparer.Ordinal)
            {
                [AcmeCrmConstants.RESPONSE_RETURN] = Collection(DescribeUpsertRow(connection), "One row per input contact, in input order.")
            };
        });
    }

    /// <summary>
    /// A list entry: key, name and description only, so listing templates stays cheap.
    /// </summary>
    private static Template Summary(string key, string name, string description) =>
        new() { Key = key, Name = name, Description = description };

    /// <summary>
    /// Returns the summaries when no key is given, or the one chosen template filled in by <paramref name="populate"/>.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="templateKey"/> is not one of the summaries' keys.</exception>
    private static IEnumerable<Template> Select(Template[] summaries, string? templateKey, Action<Template> populate)
    {
        if (templateKey is null)
        {
            return summaries;
        }

        var template = summaries.SingleOrDefault(summary => summary.Key == templateKey)
            ?? throw new ArgumentException(AcmeCrmConstants.FormatUnknownTemplate(templateKey), nameof(templateKey));

        populate(template);
        return [template];
    }

    /// <summary>
    /// Describes one Upsert Contacts row: the API's result fields plus the <c>Outcome</c> object.
    /// </summary>
    /// <remarks>
    /// <c>Outcome.Request</c> mirrors the <c>Contacts</c> input fields, because it is a copy of the
    /// input contact that produced the row.
    /// </remarks>
    private static Dictionary<string, Property> DescribeUpsertRow(AcmeCrmConnection connection) => new(StringComparer.Ordinal)
    {
        [AcmeCrmConstants.ID_FIELD] = new Property(typeof(string), sample: AcmeCrmConstants.SAMPLE_CONTACT_ID, description: "The saved contact's ID."),
        [AcmeCrmConstants.CREATED_FIELD] = new Property(typeof(bool), sample: true, description: "Whether a new contact was created."),
        [AcmeCrmConstants.ERROR_FIELD] = new Property(typeof(string), sample: AcmeCrmConstants.SAMPLE_REJECTION, description: "Why Acme CRM rejected the contact."),
        [AcmeCrmConstants.OUTCOME_PROPERTY_NAME] = Container(new(StringComparer.Ordinal)
        {
            [AcmeCrmConstants.OUTCOME_IS_SUCCESS_PROPERTY_NAME] = new Property(typeof(bool), sample: true),
            [AcmeCrmConstants.OUTCOME_MESSAGE_PROPERTY_NAME] = new Property(typeof(string), sample: AcmeCrmConstants.CONTACT_CREATED_MESSAGE),
            [AcmeCrmConstants.OUTCOME_REQUEST_PROPERTY_NAME] = Container(
                DescribeContactFields(connection, includeReadOnly: false),
                "The input contact that produced this row.")
        }, "Whether the contact was saved, and the input that produced the row.")
    };

    /// <summary>
    /// Describes the fields of one contact: the standard fields and the cached custom fields.
    /// </summary>
    private static Dictionary<string, Property> DescribeContactFields(AcmeCrmConnection connection, bool includeReadOnly)
    {
        var fields = new Dictionary<string, Property>(StringComparer.Ordinal);

        foreach (var (name, type, sample, readOnly) in ContactSchema.StandardFields)
        {
            if (includeReadOnly || !readOnly)
            {
                fields[name] = new Property(type, sample);
            }
        }

        foreach (var field in ContactSchema.GetCustomFields(connection))
        {
            var (type, sample) = ContactSchema.Describe(field);
            fields[field.Name] = new Property(type, sample, description: field.Label);
        }

        return fields;
    }

    /// <summary>
    /// A streamed collection. <see cref="IAsyncEnumerable{T}"/> marks it as a stream; the child
    /// properties describe one item.
    /// </summary>
    private static Property Collection(Dictionary<string, Property> itemFields, string description) =>
        new(typeof(IAsyncEnumerable<object>), sample: null, value: null, properties: itemFields, description: description);

    /// <summary>
    /// A nested object, described only by its child properties.
    /// </summary>
    private static Property Container(Dictionary<string, Property> fields, string description) =>
        new(typeof(object), sample: null, value: null, properties: fields, description: description);
}
