using Flowgear.Sdk;

namespace Flowgear.Samples.MutualTls;

[FgNode("v2.SampleMutualTls", "Sample Mutual TLS", SupportedClusters.Anywhere)]
public sealed class MutualTlsNode
{
    [FgMethod.Invoke(NodeTypes.Processor, "Get", "Sends an HTTPS GET using the Connection's client certificate.", "Body")]
    public async Task<string> GetAsync(
        [FgParameter("Connection", "The endpoint and client certificate to use.")]
        MutualTlsConnection connection,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(connection);

        using var client = connection.CreateClient(out var endpoint);
        using var response = await client.GetAsync(endpoint, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(cancellationToken);
    }
}
