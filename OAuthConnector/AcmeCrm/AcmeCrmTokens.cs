namespace Flowgear.Samples.AcmeCrm;

/// <summary>
/// Tokens returned by the Acme CRM token endpoint.
/// </summary>
/// <param name="AccessToken">The new access token.</param>
/// <param name="RefreshToken">The new refresh token, or <see langword="null"/> when the provider did not send one.</param>
internal sealed record AcmeCrmTokens(string AccessToken, string? RefreshToken);
