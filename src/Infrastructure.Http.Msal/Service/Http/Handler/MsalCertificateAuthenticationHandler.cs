using Anarchy.Toolkit.Infrastructure.Http.Msal.Service.Http.Handler.Exceptions;
using Microsoft.Identity.Client;
using System.Net.Http.Headers;
using System.Security.Cryptography.X509Certificates;

namespace Anarchy.Toolkit.Infrastructure.Http.Msal.Service.Http.Handler;

/// <summary>
/// MSAL Authentication Handler using certificate-based OAuth 2.0 client credentials authentication
/// </summary>
/// <remarks>
/// Before each request, acquires an access token for the configured scope via
/// <see cref="IConfidentialClientApplication.AcquireTokenForClient"/> (MSAL caches tokens) and sets it as the
/// <c>Authorization: Bearer</c> header. The confidential client application, including certificate loading, is
/// created lazily on the first request. The certificate is disposed with the handler after active token acquisitions
/// finish. Usually added via
/// <see cref="Anarchy.Toolkit.Infrastructure.Http.Msal.Configuration.Common.MsalCertificateHttpClientConfiguration{TClient}"/>.
/// </remarks>
public class MsalCertificateAuthenticationHandler : DelegatingHandler
{
    private readonly object _lifetimeLock = new();
    private readonly Lazy<IConfidentialClientApplication> _app;
    private readonly string _scope;
    private X509Certificate2? _certificate;
    private int _activeTokenAcquisitions;
    private bool _isDisposed;

    /// <summary>
    /// MSAL Authentication Handler using certificate-based OAuth 2.0 client credentials authentication
    /// </summary>
    /// <param name="clientId">Client ID of the application</param>
    /// <param name="authority">Authority URL (e.g., https://login.microsoftonline.com/{tenant})</param>
    /// <param name="scope">Scope for which the access token is requested</param>
    /// <param name="publicCertificate">Public certificate in PEM format</param>
    /// <param name="privateKey">Private key for the certificate</param>
    public MsalCertificateAuthenticationHandler(string clientId,
                                                string authority,
                                                string scope,
                                                string publicCertificate,
                                                string privateKey)
        : this(clientId, authority, scope, publicCertificate, privateKey, httpClientFactory: null)
    {
    }

    internal MsalCertificateAuthenticationHandler(string clientId,
                                                  string authority,
                                                  string scope,
                                                  string publicCertificate,
                                                  string privateKey,
                                                  IMsalHttpClientFactory? httpClientFactory)
    {
        _scope = scope;
        _app = new Lazy<IConfidentialClientApplication>(() => CreateApplication(
            clientId,
            authority,
            publicCertificate,
            privateKey,
            httpClientFactory));
    }

    /// <inheritdoc/>
    /// <exception cref="CertificatePrivateKeyMissingException">
    /// The certificate loaded on first use has no private key.
    /// </exception>
    /// <exception cref="AccessTokenAcquisitionException">MSAL failed to acquire an access token.</exception>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
                                                                 CancellationToken cancellationToken)
    {
        var accessToken = await GetAccessTokenAsync(cancellationToken);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        return await base.SendAsync(request, cancellationToken);
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            lock (_lifetimeLock)
            {
                _isDisposed = true;

                if (_activeTokenAcquisitions == 0)
                {
                    DisposeCertificate();
                }
            }
        }

        base.Dispose(disposing);
    }

    private IConfidentialClientApplication CreateApplication(string clientId,
                                                              string authority,
                                                              string publicCertificate,
                                                              string privateKey,
                                                              IMsalHttpClientFactory? httpClientFactory)
    {
        X509Certificate2? certificate = null;

        try
        {
            certificate = LoadCertificate(publicCertificate, privateKey);
            var builder = ConfidentialClientApplicationBuilder
                .Create(clientId)
                .WithAuthority(authority)
                .WithCertificate(certificate);
            if (httpClientFactory is not null)
            {
                builder.WithHttpClientFactory(httpClientFactory);
            }

            var app = builder.Build();
            _certificate = certificate;
            return app;
        }
        catch
        {
            certificate?.Dispose();
            throw;
        }
    }

    private static X509Certificate2 LoadCertificate(string publicCertificate, string privateKey)
    {
        var cert = X509Certificate2.CreateFromPem(publicCertificate, privateKey);

        try
        {
            if (!cert.HasPrivateKey)
            {
                throw new CertificatePrivateKeyMissingException();
            }

            return cert;
        }
        catch
        {
            cert.Dispose();
            throw;
        }
    }

    private async Task<string> GetAccessTokenAsync(CancellationToken cancellationToken)
    {
        var app = BeginTokenAcquisition();

        try
        {
            var result = await app.AcquireTokenForClient([_scope])
                .ExecuteAsync(cancellationToken);

            return result.AccessToken;
        }
        catch (MsalException ex)
        {
            throw new AccessTokenAcquisitionException(ex);
        }
        finally
        {
            EndTokenAcquisition();
        }
    }

    private IConfidentialClientApplication BeginTokenAcquisition()
    {
        lock (_lifetimeLock)
        {
            if (_isDisposed)
            {
                throw new ObjectDisposedException(nameof(MsalCertificateAuthenticationHandler));
            }

            _activeTokenAcquisitions++;
        }

        try
        {
            return _app.Value;
        }
        catch
        {
            EndTokenAcquisition();
            throw;
        }
    }

    private void EndTokenAcquisition()
    {
        lock (_lifetimeLock)
        {
            _activeTokenAcquisitions--;

            if (_isDisposed && _activeTokenAcquisitions == 0)
            {
                DisposeCertificate();
            }
        }
    }

    private void DisposeCertificate()
    {
        var certificate = _certificate;
        _certificate = null;
        certificate?.Dispose();
    }
}
