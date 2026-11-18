using System.Security.Cryptography.X509Certificates;
using Flowgear.Sdk;

namespace Flowgear.Samples.MutualTls;

[FgConnection("Sample Mutual TLS", "An HTTPS endpoint and its client certificate.")]
public sealed class MutualTlsConnection
{
    [FgProperty(PropertyTypes.Default, "Endpoint URL", "The full HTTPS URL to call with the client certificate.")]
    public string EndpointUrl { get; set; } = string.Empty;

    // Flowgear renders the PFX upload control and supplies the loaded certificate at runtime.
    [FgProperty(
        PropertyTypes.CertificatePublicPrivateKey,
        "Client Certificate",
        "Upload a .pfx containing the client certificate and private key.")]
    public X509Certificate2? ClientCertificate { get; set; }

    [FgMethod.Connection.ConnectionTest]
    public async Task TestAsync(CancellationToken cancellationToken = default)
    {
        using var client = CreateClient(out var endpoint);
        using var response = await client.GetAsync(
            endpoint, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    internal HttpClient CreateClient(out Uri endpoint)
    {
        if (!Uri.TryCreate(EndpointUrl, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps ||
            string.IsNullOrEmpty(uri.Host) ||
            !string.IsNullOrEmpty(uri.UserInfo) ||
            !string.IsNullOrEmpty(uri.Fragment))
        {
            throw new InvalidOperationException(
                "Enter an absolute HTTPS Endpoint URL without credentials or a fragment.");
        }

        if (ClientCertificate is not { HasPrivateKey: true } certificate)
        {
            throw new InvalidOperationException(
                "Upload a Client Certificate (.pfx) containing its private key.");
        }

        // Disable redirects so the Connection controls where the certificate is offered.
        // Leave server certificate and hostname validation to the platform defaults.
        var handler = new HttpClientHandler
        {
            AllowAutoRedirect = false,
            ClientCertificateOptions = ClientCertificateOption.Manual
        };
        handler.ClientCertificates.Add(certificate);

        endpoint = uri;
        return new HttpClient(handler)
        {
            MaxResponseContentBufferSize = 1024 * 1024,
            Timeout = TimeSpan.FromSeconds(30)
        };
    }
}
