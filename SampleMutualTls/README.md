# Sample Mutual TLS

This Flowgear v2 custom Node makes an HTTPS GET using a client certificate uploaded to a Connection. The workflow receives the response body as text.

## Enable certificate upload

Declare the following property on a class marked `[FgConnection]` and use that class as the Node Method's Connection parameter.

```csharp
[FgProperty(PropertyTypes.CertificatePublicPrivateKey, "Client Certificate",
    "Upload a .pfx containing the client certificate and private key.")]
public X509Certificate2? ClientCertificate { get; set; }
```

The Console renders a `.pfx` upload control and prompts for the file password. Flowgear uses that password to import the file and supplies the certificate as an `X509Certificate2` at runtime. The sample adds that instance to `HttpClientHandler.ClientCertificates`. See the [Flowgear v2 Connection editor documentation](https://help.flowgear.net/v2/reference/screens/connection-details-screen).

## Build and publish

From the `SampleMutualTls` folder with the .NET 10 SDK installed, run:

```sh
dotnet publish SampleMutualTls.csproj -c Release -o artifacts/publish
(cd artifacts/publish && zip ../SampleMutualTls.0.0.0.1.zip *.dll *.deps.json)
```

In the Flowgear Console, open **Settings → Nodes → Publish Node**, select the owning Account and **V2**, then upload `artifacts/SampleMutualTls.0.0.0.1.zip`. See [Custom Nodes v2](https://help.flowgear.net/v2/features/custom-nodes) for the publishing steps.

## Configure and run

1. Create a **Sample Mutual TLS** Connection in the target Environment.
2. Set **Endpoint URL** to the full HTTPS URL of a GET endpoint that requires a client certificate. The selected Runtime must trust the endpoint's server certificate, and the endpoint must trust the uploaded client certificate.
3. Upload the client `.pfx` containing its private key, enter the password if required, and save the Connection.
4. Click **Test**. The Node performs an authenticated GET and expects a 2xx status.
5. Add **Sample Mutual TLS → Get** to a workflow and select the Connection. The method returns the response as **Body** and fails if the response exceeds 1 MiB.

The endpoint is configured on the Connection so workflow inputs cannot change the destination. Redirects are disabled and standard server certificate validation applies.
