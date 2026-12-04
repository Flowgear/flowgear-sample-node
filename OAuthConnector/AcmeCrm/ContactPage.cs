using System.Text.Json.Nodes;

namespace Flowgear.Samples.AcmeCrm;

/// <summary>
/// One page of contacts from the list endpoint.
/// </summary>
/// <param name="Contacts">The contacts on this page, at most <see cref="AcmeCrmConstants.PAGE_SIZE"/>.</param>
/// <param name="NextCursor">The cursor for the next page, or <see langword="null"/> on the last page.</param>
internal sealed record ContactPage(List<JsonObject> Contacts, string? NextCursor)
{
    /// <summary>
    /// The ID of the first contact, used to spot a provider that returns the same page again.
    /// </summary>
    public string? FirstId => Contacts.Count == 0 ? null : Contacts[0][AcmeCrmConstants.ID_FIELD]?.ToString();
}
