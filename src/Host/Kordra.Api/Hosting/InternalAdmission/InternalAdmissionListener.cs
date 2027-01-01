using System.Net;
using System.Net.Http.Headers;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using Kordra.BuildingBlocks.Security;
using Kordra.Modules.IdentityAccess.Contracts;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.AspNetCore.Server.Kestrel.Https;

namespace Kordra.Api;

/// <summary>
/// The loaded listener manifest: the exact bind endpoint, the installation, its private CA and the server certificate with its
/// private key. Built from <see cref="InternalListenerManifest"/> or by tests; never from environment variables or arguments.
/// </summary>
public sealed record InternalListenerSettings(IPEndPoint Endpoint, Guid InstallationId, X509Certificate2 InstallationCa,
    X509Certificate2 ServerCertificate)
{
    public override string ToString() => "InternalListenerSettings [redacted]";
}

/// <summary>
/// 12.3d (D1, D4) internal admission listener: a separate Kestrel <see cref="WebApplication"/>, never the browser API
/// pipeline. It binds exactly one non-wildcard address, speaks HTTP/1.1 over TLS 1.2 or 1.3 (the D1 floor decision of
/// 2026-11-27; 1.3 is negotiated when both sides support it) and requires a client certificate that passes
/// <see cref="InternalServiceCertificateValidator"/> in the handshake and again on every request. Only
/// <c>POST /internal/v1/workflow-admissions</c> and <c>GET /internal/v1/ready</c> exist; no cookie, authentication, CORS,
/// CSRF or static middleware. Requests carrying <c>Cookie</c> or <c>Authorization</c> are rejected and no response ever sets a
/// cookie. At most 16 admissions run with 16 more queued (beyond that <c>unavailable</c> at once), each within 2 s. No runtime
/// composition builds this listener in 12.3d; only tests do.
/// </summary>
public static class InternalAdmissionListener
{
    public const string AdmissionPath = "/internal/v1/workflow-admissions";
    public const string ReadyPath = "/internal/v1/ready";
    public const int MaximumInFlight = 16;
    public const int MaximumQueued = 16;
    public static readonly TimeSpan Deadline = TimeSpan.FromSeconds(2);

    public static WebApplication Build(InternalListenerSettings settings, IWorkflowPermitAdmission admission,
        FairAsyncReaderWriterAdmissionGate gate, IAuthorityClock clock)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(admission);
        ArgumentNullException.ThrowIfNull(gate);
        ArgumentNullException.ThrowIfNull(clock);
        var address = settings.Endpoint.Address;
        if (address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any) || address.Equals(IPAddress.None) ||
            address.Equals(IPAddress.IPv6None) || address.Equals(IPAddress.Broadcast) || address.IsIPv6Multicast)
            throw new ArgumentException("The internal listener binds one explicit address, never a wildcard.", nameof(settings));
        if (!settings.ServerCertificate.HasPrivateKey)
            throw new ArgumentException("The internal listener certificate must include its private key.", nameof(settings));

        var validator = new InternalServiceCertificateValidator(settings.InstallationId, settings.InstallationCa, clock);
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions
        {
            Args = [],
            ApplicationName = typeof(InternalAdmissionListener).Assembly.GetName().Name,
            EnvironmentName = Environments.Production,
            ContentRootPath = AppContext.BaseDirectory
        });
        builder.Logging.ClearProviders();
        builder.WebHost.UseKestrelCore().ConfigureKestrel(server =>
        {
            server.AddServerHeader = false;
            server.Limits.MaxRequestBodySize = InternalAdmissionWire.MaximumRequestBytes;
            server.Limits.MaxRequestHeaderCount = 32;
            server.Limits.MaxRequestHeadersTotalSize = 16 * 1024;
            server.Limits.MaxRequestLineSize = 1024;
            server.Listen(settings.Endpoint, listen =>
            {
                listen.Protocols = HttpProtocols.Http1;
                listen.UseHttps(new HttpsConnectionAdapterOptions
                {
                    ServerCertificate = settings.ServerCertificate,
                    SslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13,
                    ClientCertificateMode = ClientCertificateMode.RequireCertificate,
                    CheckCertificateRevocation = false,
                    ClientCertificateValidation = (certificate, _, _) => validator.Identify(certificate) is not null,
                    // The platform's own chain build gets the same offline custody: installation CA only, no downloads.
                    OnAuthenticate = (_, options) => options.CertificateChainPolicy = validator.HandshakePolicy()
                });
            });
        });
        builder.Services.AddRoutingCore();
        var app = builder.Build();
        var limiter = new InternalAdmissionLimiter(MaximumInFlight, MaximumQueued);
        app.Lifetime.ApplicationStopped.Register(validator.Dispose);
        app.Use(async (context, next) =>
        {
            context.Response.OnStarting(() =>
            {
                context.Response.Headers.Remove("Set-Cookie");
                return Task.CompletedTask;
            });
            if (context.Request.Headers.ContainsKey("Cookie") || context.Request.Headers.ContainsKey("Authorization"))
            {
                await WriteAsync(context, WorkflowPermitAdmissionResult.Denied("request_invalid"));
                return;
            }
            // Re-authenticate on every request; a kept-alive connection never outlives its certificate.
            if (validator.Identify(context.Connection.ClientCertificate) is not { } caller)
            {
                await WriteAsync(context, WorkflowPermitAdmissionResult.Denied("scope_denied"));
                return;
            }
            context.Features.Set(new InternalCaller(caller));
            await next(context);
        });
        app.MapPost(AdmissionPath, (HttpContext context) => AdmitAsync(context, admission, limiter));
        app.MapGet(ReadyPath, (HttpContext context) => ReadyAsync(context, gate));
        return app;
    }

    private static async Task AdmitAsync(HttpContext context, IWorkflowPermitAdmission admission, InternalAdmissionLimiter limiter)
    {
        var caller = context.Features.Get<InternalCaller>()!.Identity;
        if (!limiter.TryEnter())
        {
            await WriteAsync(context, WorkflowPermitAdmissionResult.Unavailable("overloaded"));
            return;
        }
        try
        {
            using var budget = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted);
            budget.CancelAfter(Deadline);
            if (!await limiter.WaitAsync(budget.Token))
            {
                await WriteAsync(context, WorkflowPermitAdmissionResult.Unavailable());
                return;
            }
            try
            {
                var request = MediaTypeHeaderValue.TryParse(context.Request.ContentType, out var media) &&
                    media.MediaType == "application/json" && media.Parameters.Count == 0 &&
                    await ReadBodyAsync(context.Request, budget.Token) is { } body ? InternalAdmissionWire.Parse(body) : null;
                var result = request is null ? WorkflowPermitAdmissionResult.Denied("request_invalid")
                    : await admission.AdmitAsync(caller, request, budget.Token);
                await WriteAsync(context, result);
            }
            catch (OperationCanceledException) when (!context.RequestAborted.IsCancellationRequested)
            {
                await WriteAsync(context, WorkflowPermitAdmissionResult.Unavailable());
            }
            finally
            {
                limiter.Release();
            }
        }
        finally
        {
            limiter.Exit();
        }
    }

    private static async Task ReadyAsync(HttpContext context, FairAsyncReaderWriterAdmissionGate gate)
    {
        var ready = !gate.IsClosed;
        var bytes = ready ? "{\"schemaVersion\":1,\"status\":\"ready\"}"u8.ToArray() : "{\"schemaVersion\":1,\"status\":\"unavailable\"}"u8.ToArray();
        context.Response.StatusCode = ready ? StatusCodes.Status200OK : StatusCodes.Status503ServiceUnavailable;
        await WriteBytesAsync(context, bytes);
    }

    private static async Task<byte[]?> ReadBodyAsync(HttpRequest request, CancellationToken ct)
    {
        if (request.ContentLength is > InternalAdmissionWire.MaximumRequestBytes) return null;
        var buffer = new byte[InternalAdmissionWire.MaximumRequestBytes + 1];
        var length = 0;
        try
        {
            int read;
            while ((read = await request.Body.ReadAsync(buffer.AsMemory(length), ct)) > 0)
            {
                length += read;
                if (length > InternalAdmissionWire.MaximumRequestBytes) return null;
            }
        }
        catch (Microsoft.AspNetCore.Http.BadHttpRequestException)
        {
            return null;
        }
        return buffer[..length];
    }

    private static Task WriteAsync(HttpContext context, WorkflowPermitAdmissionResult result)
    {
        context.Response.StatusCode = InternalAdmissionWire.StatusCode(result);
        // A rejected request may leave its body unread; never let the client reuse that connection.
        if (result.ReasonCode == "request_invalid") context.Response.Headers.Connection = "close";
        return WriteBytesAsync(context, InternalAdmissionWire.Serialize(result));
    }

    private static async Task WriteBytesAsync(HttpContext context, byte[] bytes)
    {
        context.Response.ContentType = "application/json";
        context.Response.Headers.CacheControl = "no-store";
        context.Response.ContentLength = bytes.Length;
        await context.Response.Body.WriteAsync(bytes, context.RequestAborted);
    }

    private sealed record InternalCaller(InternalServiceIdentity Identity);
}

/// <summary>At most <c>inFlight</c> admissions run and <c>queued</c> more wait; any further request is refused at once.</summary>
internal sealed class InternalAdmissionLimiter(int inFlight, int queued)
{
    private readonly SemaphoreSlim slots = new(inFlight, inFlight);
    private int admitted;

    public bool TryEnter()
    {
        if (Interlocked.Increment(ref admitted) <= inFlight + queued) return true;
        Interlocked.Decrement(ref admitted);
        return false;
    }

    public void Exit() => Interlocked.Decrement(ref admitted);

    public async Task<bool> WaitAsync(CancellationToken ct)
    {
        try
        {
            await slots.WaitAsync(ct);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    public void Release() => slots.Release();
}
