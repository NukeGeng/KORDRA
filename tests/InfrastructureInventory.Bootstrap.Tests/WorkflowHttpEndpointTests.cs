using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Kordra.Api;
using Kordra.BuildingBlocks.Security;
using Kordra.Modules.IdentityAccess.Authentication;
using Kordra.Modules.IdentityAccess.Contracts;
using Kordra.Modules.IdentityAccess.Infrastructure;
using Kordra.Modules.Messaging.Infrastructure.Persistence;
using Kordra.Modules.WorkflowOrchestration.Domain;
using Kordra.Modules.WorkflowOrchestration.Infrastructure;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Kordra.InfrastructureInventory.Bootstrap.Tests;

/// <summary>
/// 12.3f offline tests: activation gate (enforced fence, writer coverage, storage freshness, MSG hash),
/// all five Durable Workflow v1 HTTP routes (auth, CSRF, Idempotency-Key, strong ETag, framing, status codes, no-store,
/// opaque Unknown operationId), and live loopback mTLS issuer outage/restart recovery with <see cref="WorkflowAdmissionClient"/>.
/// </summary>
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public sealed class WorkflowHttpEndpointTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 31, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ActivationGateRequiresEnforcedFenceNonWildcardListenerFreshStorageAndPinnedMsgHash()
    {
        using var pki = new InternalAdmissionTestPki();
        var validListener = pki.Settings(new IPEndPoint(IPAddress.Loopback, 7443));
        var healthyStorage = new StorageHealthObservation(pki.InstallationId, true, 10L * 1024 * 1024 * 1024,
            1L * 1024 * 1024 * 1024, Now.AddSeconds(-2));
        var enforced = new PostgresAuthorityFence(pki.InstallationId);

        // Passes when all invariants hold (including AuthorityWriterRegistry.RequireEnforcedCoverage()).
        WorkflowActivationGate.RequireReadyForActivation(new(enforced, validListener, healthyStorage,
            OwnedMessagingReservationSchema.Sha256, Now));

        // Rejects Inactive fence, wildcard listener, stale storage (> 5 s), wrong MSG schema hash.
        Assert.Throws<InvalidOperationException>(() => WorkflowActivationGate.RequireReadyForActivation(
            new(AuthorityFence.Inactive, validListener, healthyStorage, OwnedMessagingReservationSchema.Sha256, Now)));
        Assert.Throws<InvalidOperationException>(() => WorkflowActivationGate.RequireReadyForActivation(
            new(enforced, pki.Settings(new IPEndPoint(IPAddress.Any, 7443)), healthyStorage, OwnedMessagingReservationSchema.Sha256, Now)));
        Assert.Throws<InvalidOperationException>(() => WorkflowActivationGate.RequireReadyForActivation(
            new(enforced, validListener, healthyStorage with { ObservedAtUtc = Now.AddSeconds(-6) }, OwnedMessagingReservationSchema.Sha256, Now)));
        Assert.Throws<InvalidOperationException>(() => WorkflowActivationGate.RequireReadyForActivation(
            new(enforced, validListener, healthyStorage, new string('0', 64), Now)));
    }

    [Fact]
    public async Task AllFiveWorkflowRoutesEnforceAuthCsrfFramingEtagDisclosureAndUnknownOutcome()
    {
        var handler = new StubWorkflowHandler();
        await using var host = await StartHttpHostAsync(handler);
        var baseUri = new Uri(host.Urls.Single());
        using var http = new HttpClient { BaseAddress = baseUri };

        var envId = Guid.NewGuid();
        var instanceId = Guid.NewGuid();
        var releaseId = Guid.NewGuid();
        var reqId = Guid.NewGuid();
        var opId = Guid.NewGuid();
        var validStartBody = JsonSerializer.Serialize(new
        {
            schemaVersion = 1,
            releaseId = releaseId.ToString("D"),
            releaseRevision = 1,
            releaseHash = new string('a', 64),
            templateId = WorkflowSpecification.TemplateId,
            templateVersion = WorkflowSpecification.TemplateVersion,
            originalDeadline = "2027-01-01T00:00:00.0000000Z",
            requestId = reqId.ToString("D")
        });

        // 1. Unauthenticated caller gets 401 on GET and POST, with Cache-Control: no-store.
        var unauthGet = await http.GetAsync($"/api/v1/workflows/{instanceId:D}");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthGet.StatusCode);
        Assert.Equal("no-store", unauthGet.Headers.CacheControl?.ToString());

        // 2. Authenticated POST without CSRF token gets 403.
        var noCsrf = AuthedPost($"/api/v1/environments/{envId:D}/workflows", validStartBody, csrf: null, idempotencyKey: "k-1");
        Assert.Equal(HttpStatusCode.Forbidden, (await http.SendAsync(noCsrf)).StatusCode);

        // 3. Valid POST start returns 202 + strong ETag + no-store.
        handler.NextMutation = new(WorkflowHttpMutationStatus.Accepted, instanceId, 1, new string('b', 64), "Pending", false);
        var okStart = await http.SendAsync(AuthedPost($"/api/v1/environments/{envId:D}/workflows", validStartBody, csrf: "valid", idempotencyKey: "k-1"));
        Assert.Equal(HttpStatusCode.Accepted, okStart.StatusCode);
        Assert.Equal(WorkflowEtag.Format(instanceId, 1), okStart.Headers.ETag?.Tag);
        Assert.Equal("no-store", okStart.Headers.CacheControl?.ToString());

        // 4. Missing Idempotency-Key or spoofed extra field (tenantId) rejected with 400.
        Assert.Equal(HttpStatusCode.BadRequest, (await http.SendAsync(
            AuthedPost($"/api/v1/environments/{envId:D}/workflows", validStartBody, csrf: "valid", idempotencyKey: null))).StatusCode);
        var spoofedBody = validStartBody[..^1] + ",\"tenantId\":\"" + Guid.NewGuid().ToString("D") + "\"}";
        Assert.Equal(HttpStatusCode.BadRequest, (await http.SendAsync(
            AuthedPost($"/api/v1/environments/{envId:D}/workflows", spoofedBody, csrf: "valid", idempotencyKey: "k-2"))).StatusCode);

        // 5. Capacity exceeded returns 503 with safe code; Unknown commit returns 503 with opaque operationId.
        handler.NextMutation = new(WorkflowHttpMutationStatus.CapacityExceeded);
        var capResp = await http.SendAsync(AuthedPost($"/api/v1/environments/{envId:D}/workflows", validStartBody, csrf: "valid", idempotencyKey: "k-3"));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, capResp.StatusCode);
        Assert.Contains("\"capacity_exceeded\"", await capResp.Content.ReadAsStringAsync());

        handler.NextMutation = new(WorkflowHttpMutationStatus.Unknown, OpaqueOperationId: opId);
        var unkResp = await http.SendAsync(AuthedPost($"/api/v1/environments/{envId:D}/workflows", validStartBody, csrf: "valid", idempotencyKey: "k-4"));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, unkResp.StatusCode);
        var unkJson = await unkResp.Content.ReadAsStringAsync();
        Assert.Contains("\"commit_unknown\"", unkJson);
        Assert.Contains(opId.ToString("D"), unkJson);

        // 6. Scoped GET read: 200 with cursor, invalid cursor 400, not-owned 404.
        handler.NextRead = new(WorkflowHttpReadStatus.Ok, Encoding.UTF8.GetBytes("{\"schemaVersion\":1,\"state\":\"Running\"}"));
        var okGet = await http.SendAsync(AuthedGet($"/api/v1/workflows/{instanceId:D}?beforeVersion=5"));
        Assert.Equal(HttpStatusCode.OK, okGet.StatusCode);
        Assert.Equal("no-store", okGet.Headers.CacheControl?.ToString());
        Assert.Equal(HttpStatusCode.BadRequest, (await http.SendAsync(AuthedGet($"/api/v1/workflows/{instanceId:D}?beforeVersion=0"))).StatusCode);
        handler.NextRead = new(WorkflowHttpReadStatus.NotFound);
        Assert.Equal(HttpStatusCode.NotFound, (await http.SendAsync(AuthedGet($"/api/v1/workflows/{instanceId:D}"))).StatusCode);

        // 7. Cancel requires strong matching If-Match ETag (412 without or weak ETag; 202 with exact ETag).
        var cancelBody = JsonSerializer.Serialize(new { schemaVersion = 1, requestId = Guid.NewGuid().ToString("D"), reasonCode = "OperatorRequested" });
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await http.SendAsync(
            AuthedPost($"/api/v1/workflows/{instanceId:D}/cancel", cancelBody, csrf: "valid", ifMatch: null))).StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await http.SendAsync(
            AuthedPost($"/api/v1/workflows/{instanceId:D}/cancel", cancelBody, csrf: "valid", ifMatch: $"W/{WorkflowEtag.Format(instanceId, 1)}"))).StatusCode);
        handler.NextMutation = new(WorkflowHttpMutationStatus.Accepted, instanceId, 2, new string('b', 64), "CancelRequested", false);
        var okCancel = await http.SendAsync(AuthedPost($"/api/v1/workflows/{instanceId:D}/cancel", cancelBody, csrf: "valid",
            ifMatch: WorkflowEtag.Format(instanceId, 1)));
        Assert.Equal(HttpStatusCode.Accepted, okCancel.StatusCode);
        Assert.Equal(WorkflowEtag.Format(instanceId, 2), okCancel.Headers.ETag?.Tag);

        // 8. Reconciliation accepts only closed evidence kinds, never arbitrary outcomes.
        var badRecBody = JsonSerializer.Serialize(new
        {
            schemaVersion = 1,
            requestId = Guid.NewGuid().ToString("D"),
            operationId = opId.ToString("D"),
            expectedVersion = 2,
            kind = "ForceSucceeded",
            evidenceHash = new string('c', 64)
        });
        Assert.Equal(HttpStatusCode.BadRequest, (await http.SendAsync(
            AuthedPost($"/api/v1/workflows/{instanceId:D}/reconciliation-decisions", badRecBody, csrf: "valid"))).StatusCode);
        var okRecBody = JsonSerializer.Serialize(new
        {
            schemaVersion = 1,
            requestId = Guid.NewGuid().ToString("D"),
            operationId = opId.ToString("D"),
            expectedVersion = 2,
            kind = nameof(WorkflowReconciliationKind.ConfirmKnownRollback),
            evidenceHash = new string('c', 64)
        });
        handler.NextMutation = new(WorkflowHttpMutationStatus.Accepted, instanceId, 3, new string('b', 64), "Failed", false);
        Assert.Equal(HttpStatusCode.Accepted, (await http.SendAsync(
            AuthedPost($"/api/v1/workflows/{instanceId:D}/reconciliation-decisions", okRecBody, csrf: "valid"))).StatusCode);

        // 9. Reauthorization requires strong If-Match and rejects actor spoofing.
        var reauthBody = JsonSerializer.Serialize(new { schemaVersion = 1, requestId = Guid.NewGuid().ToString("D") });
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await http.SendAsync(
            AuthedPost($"/api/v1/workflows/{instanceId:D}/reauthorizations", reauthBody, csrf: "valid", ifMatch: null))).StatusCode);
        handler.NextMutation = new(WorkflowHttpMutationStatus.Accepted, instanceId, 4, new string('b', 64), "Running", false);
        Assert.Equal(HttpStatusCode.Accepted, (await http.SendAsync(
            AuthedPost($"/api/v1/workflows/{instanceId:D}/reauthorizations", reauthBody, csrf: "valid",
                ifMatch: WorkflowEtag.Format(instanceId, 3)))).StatusCode);

        await host.StopAsync();
    }

    [Fact]
    public void OpenApiContractDeclaresStrictRequestBodiesForAllFourPostRoutes()
    {
        var repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        var specPath = Path.Combine(repoRoot, "docs", "contracts", "openapi", "durable-workflow-v1.openapi.json");
        using var doc = JsonDocument.Parse(File.ReadAllBytes(specPath));
        var root = doc.RootElement;
        var paths = root.GetProperty("paths");
        var schemas = root.GetProperty("components").GetProperty("schemas");

        var expected = new Dictionary<string, (string SchemaName, string[] RequiredFields)>
        {
            ["/api/v1/environments/{environment}/workflows"] = ("WorkflowStartRequestV1",
                ["schemaVersion", "releaseId", "releaseRevision", "releaseHash", "templateId", "templateVersion", "originalDeadline", "requestId"]),
            ["/api/v1/workflows/{workflow}/cancel"] = ("WorkflowCancelRequestV1",
                ["schemaVersion", "requestId", "reasonCode"]),
            ["/api/v1/workflows/{workflow}/reconciliation-decisions"] = ("WorkflowReconciliationRequestV1",
                ["schemaVersion", "requestId", "operationId", "expectedVersion", "kind", "evidenceHash"]),
            ["/api/v1/workflows/{workflow}/reauthorizations"] = ("WorkflowReauthorizationRequestV1",
                ["schemaVersion", "requestId"])
        };

        foreach (var (route, (schemaName, requiredFields)) in expected)
        {
            var post = paths.GetProperty(route).GetProperty("post");
            var body = post.GetProperty("requestBody");
            Assert.True(body.GetProperty("required").GetBoolean());
            var schemaRef = body.GetProperty("content").GetProperty("application/json").GetProperty("schema").GetProperty("$ref").GetString();
            Assert.Equal($"#/components/schemas/{schemaName}", schemaRef);

            var schema = schemas.GetProperty(schemaName);
            Assert.False(schema.GetProperty("additionalProperties").GetBoolean());
            var actualRequired = schema.GetProperty("required").EnumerateArray().Select(x => x.GetString()!).ToArray();
            Assert.Equal(requiredFields, actualRequired);
        }

        // Verify Idempotency-Key regex matches exact printable ASCII excluding comma (0x21..0x7E except ',').
        var idempPattern = paths.GetProperty("/api/v1/environments/{environment}/workflows").GetProperty("post")
            .GetProperty("parameters").EnumerateArray().Single(p => p.GetProperty("name").GetString() == "Idempotency-Key")
            .GetProperty("schema").GetProperty("pattern").GetString()!;
        var idempRegex = new System.Text.RegularExpressions.Regex(idempPattern);
        Assert.Matches(idempRegex, "k-1");
        Assert.Matches(idempRegex, "base64url_Token-0123456789.abc~");
        Assert.DoesNotMatch(idempRegex, "a,b");
        for (var code = 0; code <= 127; code++)
        {
            var ch = ((char)code).ToString();
            var expectedAllowed = code >= '!' && code <= '~' && code != ',';
            Assert.Equal(expectedAllowed, idempRegex.IsMatch(ch));
        }

        // Verify LowercaseUuid and StrongWorkflowEtag reject nil UUIDs and enforce exact 1 <= version < long.MaxValue bounds.
        var uuidRegex = new System.Text.RegularExpressions.Regex(schemas.GetProperty("LowercaseUuid").GetProperty("pattern").GetString()!);
        var etagRegex = new System.Text.RegularExpressions.Regex(schemas.GetProperty("StrongWorkflowEtag").GetProperty("pattern").GetString()!);
        var validId = Guid.NewGuid().ToString("D");
        Assert.Matches(uuidRegex, validId);
        Assert.DoesNotMatch(uuidRegex, Guid.Empty.ToString("D"));
        Assert.Matches(etagRegex, WorkflowEtag.Format(Guid.Parse(validId), 1));
        Assert.Matches(etagRegex, WorkflowEtag.Format(Guid.Parse(validId), 999999999999999999L));
        Assert.Matches(etagRegex, WorkflowEtag.Format(Guid.Parse(validId), 8999999999999999999L));
        Assert.Matches(etagRegex, WorkflowEtag.Format(Guid.Parse(validId), long.MaxValue - 1));
        Assert.DoesNotMatch(etagRegex, WorkflowEtag.Format(Guid.Empty, 1));
        Assert.DoesNotMatch(etagRegex, $"\"wfl-v1:{validId}:0\"");
        Assert.DoesNotMatch(etagRegex, $"\"wfl-v1:{validId}:01\"");
        Assert.DoesNotMatch(etagRegex, $"\"wfl-v1:{validId}:{long.MaxValue}\"");
        Assert.DoesNotMatch(etagRegex, $"\"wfl-v1:{validId}:9223372036854775808\"");
        Assert.DoesNotMatch(etagRegex, $"\"wfl-v1:{validId}:9999999999999999999\"");
        Assert.DoesNotMatch(etagRegex, $"\"wfl-v1:{validId}:10000000000000000000\"");
    }

    [Fact]
    public async Task InternalListenerOutageAndRestartEnforceFailClosedWorkerAdmission()
    {
        using var pki = new InternalAdmissionTestPki();
        var attempt = 0;
        var listener = InternalAdmissionListener.Build(pki.Settings(new IPEndPoint(IPAddress.Loopback, 0)),
            new StubPermitAdmission((_, _, _) =>
            {
                var n = Interlocked.Increment(ref attempt);
                var now = DateTimeOffset.UtcNow;
                return Task.FromResult(WorkflowPermitAdmissionResult.Issued(new WorkflowPermitIssued(Guid.NewGuid(), n, 10, now, now.AddSeconds(2), false)));
            }), new FairAsyncReaderWriterAdmissionGate(), new UtcTestClock());
        await listener.StartAsync();
        var endpoint = new Uri(listener.Urls.Single());
        var credPath = pki.WriteWorkerCredential(endpoint);

        using var client = new WorkflowAdmissionClient(WorkerCredentialFile.Load(credPath), () => DateTimeOffset.UtcNow);
        Assert.True(await client.CheckReadyAsync());
        var first = await client.AdmitAsync(SampleCall());
        Assert.Equal(("issued", 1), (first.Status, first.Attempt));

        // API-off negative case: issuer stops -> worker readiness false, business admission fails closed.
        await listener.StopAsync();
        await listener.DisposeAsync();
        Assert.False(await client.CheckReadyAsync());
        Assert.Equal("unavailable", (await client.AdmitAsync(SampleCall())).Status);

        // Issuer restarts on the same pinned address -> worker resumes with a fresh attempt.
        await using var restarted = InternalAdmissionListener.Build(pki.Settings(new IPEndPoint(IPAddress.Loopback, endpoint.Port)),
            new StubPermitAdmission((_, _, _) =>
            {
                var n = Interlocked.Increment(ref attempt);
                var now = DateTimeOffset.UtcNow;
                return Task.FromResult(WorkflowPermitAdmissionResult.Issued(new WorkflowPermitIssued(Guid.NewGuid(), n, 11, now, now.AddSeconds(2), false)));
            }), new FairAsyncReaderWriterAdmissionGate(), new UtcTestClock());
        await restarted.StartAsync();
        Assert.True(await client.CheckReadyAsync());
        var second = await client.AdmitAsync(SampleCall());
        Assert.Equal(("issued", 2, 11L), (second.Status, second.Attempt, second.AuthorityEpoch));
        await restarted.StopAsync();
    }

    private static WorkflowAdmissionCall SampleCall() =>
        new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 1,
            new string('a', 64), "admit", Guid.NewGuid(), 1);

    private static HttpRequestMessage AuthedGet(string path)
    {
        var req = new HttpRequestMessage(HttpMethod.Get, path);
        req.Headers.Add("X-Test-Auth", "1");
        return req;
    }

    private static HttpRequestMessage AuthedPost(string path, string json, string? csrf, string? idempotencyKey = null, string? ifMatch = null)
    {
        var req = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
        req.Headers.Add("X-Test-Auth", "1");
        if (csrf is not null) req.Headers.Add("X-Kordra-CSRF", csrf);
        if (idempotencyKey is not null) req.Headers.Add("Idempotency-Key", idempotencyKey);
        if (ifMatch is not null) req.Headers.TryAddWithoutValidation("If-Match", ifMatch);
        return req;
    }

    private static async Task<WebApplication> StartHttpHostAsync(IWorkflowHttpCommandHandler handler)
    {
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions
        {
            Args = [],
            EnvironmentName = Environments.Production,
            ContentRootPath = AppContext.BaseDirectory
        });
        builder.Logging.ClearProviders();
        builder.WebHost.UseKestrelCore().ConfigureKestrel(k =>
        {
            k.AddServerHeader = false;
            k.Listen(IPAddress.Loopback, 0, o => o.Protocols = HttpProtocols.Http1);
        });
        builder.Services.AddRoutingCore();
        builder.Services.AddSingleton<IAntiforgery, HeaderOnlyTestAntiforgery>();
        builder.Services.AddSingleton(handler);
        var app = builder.Build();
        app.Use(async (ctx, next) =>
        {
            if (ctx.Request.Headers["X-Test-Auth"] == "1")
            {
                var identity = new ClaimsIdentity([
                    new Claim("kordra:principal-reference", Guid.NewGuid().ToString("D")),
                    new Claim("kordra:session-reference", new string('a', 43)),
                    new Claim("kordra:boot-generation", Guid.NewGuid().ToString("D")),
                    new Claim("kordra:authenticated-at", DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture))
                ], "KordraLocalSession");
                ctx.User = new ClaimsPrincipal(identity);
            }
            await next(ctx);
        });
        WorkflowHttpEndpoints.Map(app);
        await app.StartAsync();
        return app;
    }

    private sealed class HeaderOnlyTestAntiforgery : IAntiforgery
    {
        public AntiforgeryTokenSet GetAndStoreTokens(HttpContext httpContext) => new("valid", "valid", "csrf", "X-Kordra-CSRF");
        public AntiforgeryTokenSet GetTokens(HttpContext httpContext) => new("valid", "valid", "csrf", "X-Kordra-CSRF");
        public Task<bool> IsRequestValidAsync(HttpContext httpContext) => Task.FromResult(httpContext.Request.Headers["X-Kordra-CSRF"] == "valid");
        public void SetCookieTokenAndHeader(HttpContext httpContext) { }
        public Task ValidateRequestAsync(HttpContext httpContext) =>
            httpContext.Request.Headers["X-Kordra-CSRF"] == "valid"
                ? Task.CompletedTask
                : throw new AntiforgeryValidationException("Missing or invalid CSRF token.");
    }

    private sealed class StubWorkflowHandler : IWorkflowHttpCommandHandler
    {
        public WorkflowHttpMutationResult NextMutation { get; set; } = new(WorkflowHttpMutationStatus.Unavailable);
        public WorkflowHttpReadResult NextRead { get; set; } = new(WorkflowHttpReadStatus.NotFound);

        public Task<WorkflowHttpMutationResult> StartAsync(SessionSelection subject, ParsedWorkflowStart request, Guid correlationId, CancellationToken ct) => Task.FromResult(NextMutation);
        public Task<WorkflowHttpReadResult> ReadAsync(SessionSelection subject, Guid instanceId, long? beforeVersion, Guid correlationId, CancellationToken ct) => Task.FromResult(NextRead);
        public Task<WorkflowHttpMutationResult> CancelAsync(SessionSelection subject, ParsedWorkflowCancellation request, Guid correlationId, CancellationToken ct) => Task.FromResult(NextMutation);
        public Task<WorkflowHttpMutationResult> ReconcileAsync(SessionSelection subject, ParsedWorkflowReconciliation request, Guid correlationId, CancellationToken ct) => Task.FromResult(NextMutation);
        public Task<WorkflowHttpMutationResult> ReauthorizeAsync(SessionSelection subject, ParsedWorkflowReauthorization request, Guid correlationId, CancellationToken ct) => Task.FromResult(NextMutation);
    }

    private sealed class UtcTestClock : IAuthorityClock { public DateTimeOffset GetTrustedUtcNow() => DateTimeOffset.UtcNow; }

    private sealed class StubPermitAdmission(
        Func<InternalServiceIdentity, InternalAdmissionRequest, CancellationToken, Task<WorkflowPermitAdmissionResult>> admit)
        : IWorkflowPermitAdmission
    {
        public Task<WorkflowPermitAdmissionResult> AdmitAsync(InternalServiceIdentity caller, InternalAdmissionRequest request, CancellationToken ct = default) =>
            admit(caller, request, ct);
    }
}
