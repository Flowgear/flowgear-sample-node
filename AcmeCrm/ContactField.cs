using System.Text.Json;

namespace Flowgear.Samples.AcmeCrm;

/// <summary>
/// A custom contact field defined in the Acme CRM account, as stored in <see cref="AcmeCrmConnection.ContactFields"/>.
/// </summary>
/// <param name="Name">The field's API name, used as the JSON property on a contact.</param>
/// <param name="Label">The field's label in Acme CRM.</param>
/// <param name="Type">One of <c>string</c>, <c>number</c>, <c>boolean</c> or <c>date</c>.</param>
internal sealed record ContactField(string Name, string Label, string Type)
{
    /// <summary>
    /// Matches the API's snake_case JSON.
    /// </summary>
    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };
}
