using Anarchy.Toolkit.Infrastructure.Http.Msal.Service.Http.Handler;
using Anarchy.Toolkit.Infrastructure.Http.Msal.Service.Http.Handler.Exceptions;
using Anarchy.Toolkit.Testing.Fake.Http;
using AwesomeAssertions;
using Microsoft.Identity.Client;
using Moq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Anarchy.Toolkit.Tests.Unit.Infrastructure.Http.Msal.Service.Http.Handler;

public class MsalCertificateAuthenticationHandlerTest
{
    [Fact]
    public async Task SendAsync_WhenDisposedBeforeFirstRequest_DoesNotInitializeAndThrowsObjectDisposedException()
    {
        var handler = CreateHandler("not a certificate", "not a private key");
        using var invoker = new HttpMessageInvoker(handler, disposeHandler: false);
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/");
        handler.Dispose();

        await Assert.ThrowsAsync<ObjectDisposedException>(
            () => invoker.SendAsync(request, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task SendAsync_WhenApplicationInitializationFails_DoesNotRetainTheCertificate()
    {
        var (publicCertificate, privateKey) = CreateCertificatePem();
        var handler = CreateHandler(publicCertificate, privateKey, authority: "not a valid authority");
        using var invoker = new HttpMessageInvoker(handler, disposeHandler: false);
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/");

        await Assert.ThrowsAnyAsync<Exception>(
            () => invoker.SendAsync(request, TestContext.Current.CancellationToken));

        GetCertificate(handler).Should().BeNull();
        handler.Dispose();
    }

    [Fact]
    public async Task SendAsync_WhenPrivateKeyPemIsMissing_ThrowsAndDoesNotRetainTheCertificate()
    {
        var (publicCertificate, _) = CreateCertificatePem();
        var handler = CreateHandler(publicCertificate, privateKey: null!);
        using var invoker = new HttpMessageInvoker(handler, disposeHandler: false);
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/");

        await Assert.ThrowsAnyAsync<CryptographicException>(
            () => invoker.SendAsync(request, TestContext.Current.CancellationToken));

        GetCertificate(handler).Should().BeNull();
        handler.Dispose();
    }

    [Fact]
    public async Task Dispose_WhenTokenAcquisitionIsActive_DefersCertificateReleaseUntilItCompletes()
    {
        var requestReceived = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseResponse = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var tokenClient = new HttpClient(new DelegateHttpMessageHandler(async (_, token) => {
            requestReceived.TrySetResult();
            await releaseResponse.Task.WaitAsync(token);
            return new HttpResponseMessage(HttpStatusCode.BadRequest)
            {
                Content = new StringContent("""{"error":"invalid_client","error_description":"Rejected by test handler"}""")
            };
        }));
        var factory = new Mock<IMsalHttpClientFactory>();
        factory.Setup(x => x.GetHttpClient()).Returns(tokenClient);
        using var acquisitionCancellation = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken);
        acquisitionCancellation.CancelAfter(TimeSpan.FromSeconds(15));

        var (publicCertificate, privateKey) = CreateCertificatePem();
        using var handler = CreateHandler(publicCertificate, privateKey, httpClientFactory: factory.Object);
        using var invoker = new HttpMessageInvoker(handler, disposeHandler: false);
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/");
        var sendTask = invoker.SendAsync(request, acquisitionCancellation.Token);

        try
        {
            await requestReceived.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

            var certificate = GetCertificate(handler);
            certificate.Should().NotBeNull();
            certificate!.Handle.Should().NotBe(IntPtr.Zero);

            handler.Dispose();

            // Handler disposal must not invalidate the certificate used by the active MSAL request.
            certificate.Handle.Should().NotBe(IntPtr.Zero);
            releaseResponse.TrySetResult();

            await Assert.ThrowsAsync<AccessTokenAcquisitionException>(() => sendTask);

            certificate.Handle.Should().Be(IntPtr.Zero);
        }
        finally
        {
            acquisitionCancellation.Cancel();
            releaseResponse.TrySetResult();

            try
            {
                using var response = await sendTask;
            }
            catch (Exception) when (sendTask.IsCompleted)
            {
                // Observe a request completed or canceled while unwinding an earlier assertion.
            }
        }
    }

    private static MsalCertificateAuthenticationHandler CreateHandler(string publicCertificate,
                                                                        string privateKey,
                                                                        string clientId = "11111111-1111-1111-1111-111111111111",
                                                                        string authority = "https://login.microsoftonline.com/tenant",
                                                                        IMsalHttpClientFactory? httpClientFactory = null) =>
        new(clientId, authority, "https://graph.microsoft.com/.default", publicCertificate, privateKey, httpClientFactory)
        {
            InnerHandler = new DelegateHttpMessageHandler((_, _) =>
                Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)))
        };

    private static (string PublicCertificate, string PrivateKey) CreateCertificatePem()
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest(
            "CN=msal-handler-test",
            rsa,
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(
            DateTimeOffset.UtcNow.AddMinutes(-1),
            DateTimeOffset.UtcNow.AddHours(1));

        return (certificate.ExportCertificatePem(), rsa.ExportPkcs8PrivateKeyPem());
    }

    private static X509Certificate2? GetCertificate(MsalCertificateAuthenticationHandler handler) =>
        typeof(MsalCertificateAuthenticationHandler)
            .GetField("_certificate", BindingFlags.Instance | BindingFlags.NonPublic)
            ?.GetValue(handler) as X509Certificate2;

}
