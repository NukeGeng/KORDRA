using System.Globalization;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;

namespace Kordra.Modules.WorkflowOrchestration.Infrastructure;

/// <summary>The workflow operation a worker asks a permit for; the service identity is the client certificate, never a field.</summary>
public sealed record WorkflowAdmissionCall(Guid RequestId, Guid TenantId, Guid InstanceId, Guid StepId, Guid OperationId,
    long ExpectedVersion, string SpecificationHash, string TransitionKind, Guid BootId, long CustodyEpoch);

/// <summary>
/// <c>issued</c> with the permit locator (id, attempt, epoch, expiry), or <c>denied</c>/<c>unavailable</c> with a reason code.
/// Every transport, TLS, timeout or shape failure is <c>unavailable</c>. A permit locator is not proof by itself: the worker's
/// own root re-checks it under the fence.
/// </summary>
public sealed record WorkflowAdmissionResponse(string Status, Guid? PermitId, int Attempt, long AuthorityEpoch,
    DateTimeOffset? ExpiresAtUtc, string? ReasonCode)
{
    public static WorkflowAdmissionResponse Unavailable { get; } = new("unavailable", null, 0, 0, null, "unavailable");
}

/// <summary>
/// 12.3d (D8) inactive worker client for <c>POST /internal/v1/workflow-admissions</c>. Connects only to the credential's exact
/// endpoint address (no DNS, no proxy), never follows redirects or stores cookies, presents the worker client certificate over
/// TLS 1.2 or 1.3, and trusts only the installation CA plus the pinned API server SPKI (no system roots, downloads or revocation
/// fetches). Each call has a 2 s deadline, a response limit of 8 KiB and no retry or fallback.
/// </summary>
public sealed class WorkflowAdmissionClient : IDisposable
{
    public const string AdmissionPath = "/internal/v1/workflow-admissions";
    public const string ReadyPath = "/internal/v1/ready";
    private const int MaximumResponseBytes = 8 * 1024;
    private const string ServerAuth = "1.3.6.1.5.5.7.3.1";
    private const string TimeFormat = "yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'";
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(2);
    private readonly WorkerCredential credential;
    private readonly Func<DateTimeOffset> now;
    private readonly HttpClient client;
    private readonly IPEndPoint target;

    public WorkflowAdmissionClient(WorkerCredential credential, Func<DateTimeOffset> now)
    {
        this.credential = credential ?? throw new ArgumentNullException(nameof(credential));
        this.now = now ?? throw new ArgumentNullException(nameof(now));
        target = new IPEndPoint(IPAddress.Parse(credential.Endpoint.Host.Trim('[', ']')), credential.Endpoint.Port);
        var handler = new SocketsHttpHandler
        {
            UseProxy = false,
            AllowAutoRedirect = false,
            UseCookies = false,
            Credentials = null,
            AutomaticDecompression = DecompressionMethods.None,
            MaxResponseHeadersLength = 16,
            ConnectCallback = ConnectAsync,
            SslOptions = new SslClientAuthenticationOptions
            {
                EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13,
                ClientCertificates = [credential.ClientCertificate],
                CertificateChainPolicy = Policy(credential.InstallationCa, now()),
                CertificateRevocationCheckMode = X509RevocationMode.NoCheck,
                RemoteCertificateValidationCallback = ValidateServer
            }
        };
        client = new(handler) { Timeout = Timeout.InfiniteTimeSpan, DefaultRequestVersion = HttpVersion.Version11,
            DefaultVersionPolicy = HttpVersionPolicy.RequestVersionExact };
    }

    public async Task<WorkflowAdmissionResponse> AdmitAsync(WorkflowAdmissionCall call, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(call);
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(ct);
        budget.CancelAfter(Deadline);
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(credential.Endpoint, AdmissionPath))
            {
                Version = HttpVersion.Version11,
                VersionPolicy = HttpVersionPolicy.RequestVersionExact,
                Content = new ByteArrayContent(Body(call))
            };
            request.Content.Headers.ContentType = new("application/json");
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, budget.Token);
            if (response.Content.Headers.ContentLength is > MaximumResponseBytes || response.Content.Headers.ContentEncoding.Count != 0 ||
                (int)response.StatusCode is not (200 or 400 or 403 or 503))
                return WorkflowAdmissionResponse.Unavailable;
            await using var stream = await response.Content.ReadAsStreamAsync(budget.Token);
            var buffer = new byte[MaximumResponseBytes + 1];
            var length = 0;
            int read;
            while ((read = await stream.ReadAsync(buffer.AsMemory(length), budget.Token)) > 0)
            {
                length += read;
                if (length > MaximumResponseBytes) return WorkflowAdmissionResponse.Unavailable;
            }
            return Parse(buffer.AsMemory(0, length), (int)response.StatusCode) ?? WorkflowAdmissionResponse.Unavailable;
        }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException or IOException or
            AuthenticationException or SocketException)
        {
            return WorkflowAdmissionResponse.Unavailable;
        }
    }

    /// <summary>Service-authenticated mTLS readiness check against <c>GET /internal/v1/ready</c>. Fails closed on any error.</summary>
    public async Task<bool> CheckReadyAsync(CancellationToken ct = default)
    {
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(ct);
        budget.CancelAfter(Deadline);
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(credential.Endpoint, ReadyPath))
            {
                Version = HttpVersion.Version11,
                VersionPolicy = HttpVersionPolicy.RequestVersionExact
            };
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, budget.Token);
            if ((int)response.StatusCode != 200 || response.Content.Headers.ContentLength is > MaximumResponseBytes ||
                response.Content.Headers.ContentEncoding.Count != 0)
                return false;
            await using var stream = await response.Content.ReadAsStreamAsync(budget.Token);
            var buffer = new byte[MaximumResponseBytes + 1];
            var length = 0;
            int read;
            while ((read = await stream.ReadAsync(buffer.AsMemory(length), budget.Token)) > 0)
            {
                length += read;
                if (length > MaximumResponseBytes) return false;
            }
            using var document = JsonDocument.Parse(buffer.AsMemory(0, length), new JsonDocumentOptions { MaxDepth = 2 });
            var root = document.RootElement;
            return root.ValueKind == JsonValueKind.Object &&
                root.TryGetProperty("schemaVersion", out var version) && version.GetRawText() == "1" &&
                root.TryGetProperty("status", out var status) && status.ValueKind == JsonValueKind.String &&
                status.GetString() == "ready";
        }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException or IOException or
            AuthenticationException or SocketException or JsonException)
        {
            return false;
        }
    }

    private static byte[] Body(WorkflowAdmissionCall call)
    {
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            writer.WriteNumber("schemaVersion", 1);
            writer.WriteString("requestId", call.RequestId.ToString("D"));
            writer.WriteString("tenantId", call.TenantId.ToString("D"));
            writer.WriteString("instanceId", call.InstanceId.ToString("D"));
            writer.WriteString("stepId", call.StepId.ToString("D"));
            writer.WriteString("operationId", call.OperationId.ToString("D"));
            writer.WriteNumber("expectedVersion", call.ExpectedVersion);
            writer.WriteString("specificationHash", call.SpecificationHash);
            writer.WriteString("transitionKind", call.TransitionKind);
            writer.WriteString("bootId", call.BootId.ToString("D"));
            writer.WriteNumber("custodyEpoch", call.CustodyEpoch);
            writer.WriteEndObject();
        }
        return buffer.ToArray();
    }

    /// <summary>The exact schemaVersion 1 response consistent with its HTTP status, or null.</summary>
    private static WorkflowAdmissionResponse? Parse(ReadOnlyMemory<byte> body, int status)
    {
        try
        {
            using var document = JsonDocument.Parse(body, new JsonDocumentOptions { MaxDepth = 2 });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("schemaVersion", out var version) ||
                version.GetRawText() != "1" || !root.TryGetProperty("status", out var state) || state.ValueKind != JsonValueKind.String)
                return null;
            var names = root.EnumerateObject().Select(p => p.Name).ToArray();
            if (names.Length != names.Distinct(StringComparer.Ordinal).Count()) return null;
            switch (state.GetString())
            {
                case "issued" when status == 200 && names.Length == 6 && Id(root, "permitId", out var permit) &&
                    root.TryGetProperty("attempt", out var attempt) && attempt.TryGetInt32(out var attemptValue) && attemptValue >= 1 &&
                    root.TryGetProperty("authorityEpoch", out var epoch) && epoch.TryGetInt64(out var epochValue) && epochValue >= 1 &&
                    root.TryGetProperty("expiresAtUtc", out var expires) && expires.ValueKind == JsonValueKind.String &&
                    DateTimeOffset.TryParseExact(expires.GetString(), TimeFormat, CultureInfo.InvariantCulture,
                        DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var expiry):
                    return new("issued", permit, attemptValue, epochValue, expiry, null);
                case "denied" when status is 400 or 403 && names.Length == 3 && Reason(root) is { } denied:
                    return new("denied", null, 0, 0, null, denied);
                case "unavailable" when status == 503 && names.Length == 3 && Reason(root) is { } unavailable:
                    return new("unavailable", null, 0, 0, null, unavailable);
                default:
                    return null;
            }
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? Reason(JsonElement root) =>
        root.TryGetProperty("reasonCode", out var reason) && reason.ValueKind == JsonValueKind.String &&
        reason.GetString() is { Length: >= 1 and <= 64 } text && text.All(c => c is (>= 'a' and <= 'z') or '_') ? text : null;

    private static bool Id(JsonElement root, string name, out Guid value)
    {
        value = Guid.Empty;
        return root.TryGetProperty(name, out var element) && element.ValueKind == JsonValueKind.String &&
            element.GetString() is { } text && Guid.TryParseExact(text, "D", out value) && value != Guid.Empty;
    }

    private async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken ct)
    {
        // Only the credential's exact address and port; no name resolution.
        if (!string.Equals(context.DnsEndPoint.Host.Trim('[', ']'), credential.Endpoint.Host.Trim('[', ']'), StringComparison.OrdinalIgnoreCase) ||
            context.DnsEndPoint.Port != target.Port)
            throw new HttpRequestException("Unexpected internal admission endpoint.");
        var socket = new Socket(target.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(target, ct);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    private bool ValidateServer(object sender, X509Certificate? certificate, X509Chain? supplied, SslPolicyErrors errors)
    {
        try
        {
            if (certificate is null || (errors & SslPolicyErrors.RemoteCertificateNotAvailable) != 0) return false;
            using var leaf = X509CertificateLoader.LoadCertificate(certificate.GetRawCertData());
            var at = now();
            if (at.Offset != TimeSpan.Zero || leaf.NotBefore.ToUniversalTime() > at.UtcDateTime || leaf.NotAfter.ToUniversalTime() <= at.UtcDateTime ||
                Convert.ToHexStringLower(SHA256.HashData(leaf.PublicKey.ExportSubjectPublicKeyInfo())) != credential.ServerSpkiSha256 ||
                leaf.Extensions.OfType<X509EnhancedKeyUsageExtension>().SingleOrDefault() is not { } usage ||
                !usage.EnhancedKeyUsages.Cast<Oid>().Any(oid => oid.Value == ServerAuth))
                return false;
            using var ca = X509CertificateLoader.LoadCertificate(credential.InstallationCa.RawData);
            using var chain = new X509Chain { ChainPolicy = Policy(ca, at) };
            return chain.Build(leaf) && chain.ChainElements[^1].Certificate.RawData.AsSpan().SequenceEqual(ca.RawData);
        }
        catch
        {
            return false;
        }
    }

    private static X509ChainPolicy Policy(X509Certificate2 ca, DateTimeOffset at)
    {
        var policy = new X509ChainPolicy
        {
            TrustMode = X509ChainTrustMode.CustomRootTrust,
            RevocationMode = X509RevocationMode.NoCheck,
            DisableCertificateDownloads = true,
            VerificationTime = at.UtcDateTime
        };
        policy.CustomTrustStore.Add(ca);
        policy.ApplicationPolicy.Add(new Oid(ServerAuth));
        return policy;
    }

    public void Dispose() => client.Dispose();
}
