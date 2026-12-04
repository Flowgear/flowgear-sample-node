using System.Text.Json.Nodes;

namespace AcmeCrm.Tests;

/// <summary>
/// A request captured by <see cref="FakeAcmeCrm"/>.
/// </summary>
internal sealed record RecordedRequest(HttpMethod Method, Uri Uri, string? BearerToken, string? Body)
{
    /// <summary>The request path, such as <c>/v1/contacts</c>.</summary>
    public string Path => Uri.AbsolutePath;

    /// <summary>The body parsed as JSON, or <see langword="null"/> when there is none.</summary>
    public JsonNode? Json => Body is null ? null : JsonNode.Parse(Body);
}
