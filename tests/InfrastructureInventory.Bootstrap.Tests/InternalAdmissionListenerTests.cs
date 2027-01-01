using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json.Nodes;
using Kordra.Api;
using Kordra.BuildingBlocks.Security;
using Kordra.Modules.IdentityAccess.Infrastructure;
using Kordra.Modules.WorkflowOrchestration.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Xunit;

namespace Kordra.InfrastructureInventory.Bootstrap.Tests;

/// <summary>
/// 12.3d-2 offline (no database): the D2 certificate matrix, the D4 wire, the D1 listener over loopback mutual TLS with a stub
/// admission (only authenticated workers, no cookies or bearer headers, bounded concurrency and deadline), the private listener
/// manifest and worker credential loaders, and the D8 worker client that trusts only the pinned server.
/// </summary>
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public sealed class InternalAdmissionListenerTests
{
    private static readonly InternalAdmissionUtcClock Clock = new();

    [Fact]
    public void TheValidatorAcceptsOnlyAWorkerCertificateOfThisInstallation()
    {
        using var pki = new InternalAdmissionTestPki();
        using var validator = new InternalServiceCertificateValidator(pki.InstallationId, pki.Ca, Clock);
        Assert.Equal(new InternalServiceIdentity(pki.ServiceId, pki.WorkerPin), validator.Identify(pki.Worker));
        using var rsa = RSA.Create(3072);
        using var p384 = ECDsa.Create(ECCurve.NamedCurves.nistP384);
        foreach (AsymmetricAlgorithm key in new AsymmetricAlgorithm[] { rsa, p384 })
        {
            var strong = pki.Issue("CN=w", InternalAdmissionTestPki.ClientAuth, [InternalAdmissionTestPki.Uri(pki.InstallationId, pki.ServiceId)], key: key);
            Assert.Equal(pki.ServiceId, validator.Identify(strong)!.ServiceId);
        }
        foreach (var (name, certificate) in pki.Defective())
            Assert.True(validator.Identify(certificate) is null, name);
        Assert.Null(validator.Identify(null));
        Assert.Null(validator.Identify(pki.Server));
        Assert.Throws<ArgumentException>(() => new InternalServiceCertificateValidator(Guid.Empty, pki.Ca, Clock));
        Assert.Throws<ArgumentException>(() => new InternalServiceCertificateValidator(pki.InstallationId, pki.Worker, Clock));
    }

    [Fact]
    public void TheWireAcceptsOnlyTheExactSchemaVersionOneBody()
    {
        var body = Body();
        var parsed = InternalAdmissionWire.Parse(Bytes(body));
        Assert.NotNull(parsed);
        Assert.Equal((Guid.Parse((string)body["requestId"]!), 1L, "admit", 0L),
            (parsed.RequestId, parsed.ExpectedVersion, parsed.TransitionKind, parsed.CustodyEpoch));
        var maxValid = Body();
        maxValid["expectedVersion"] = long.MaxValue - 1;
        var parsedMax = InternalAdmissionWire.Parse(Bytes(maxValid));
        Assert.NotNull(parsedMax);
        Assert.Equal(long.MaxValue - 1, parsedMax.ExpectedVersion);
        var cases = new List<Action<JsonObject>>
        {
            b => b["serviceId"] = Guid.NewGuid().ToString("D"),
            b => b["actorId"] = Guid.NewGuid().ToString("D"),
            b => b["authorityEpoch"] = 1,
            b => b.Remove("bootId"),
            b => b["schemaVersion"] = 2,
            b => b["schemaVersion"] = "1",
            b => b["requestId"] = Guid.NewGuid().ToString("D").ToUpperInvariant(),
            b => b["tenantId"] = Guid.Empty.ToString("D"),
            b => b["stepId"] = Guid.NewGuid().ToString("N"),
            b => b["expectedVersion"] = 0,
            b => b["expectedVersion"] = -1,
            b => b["expectedVersion"] = long.MaxValue,
            b => b["expectedVersion"] = 1.5,
            b => b["expectedVersion"] = "1",
            b => b["custodyEpoch"] = -1,
            b => b["specificationHash"] = new string('A', 64),
            b => b["specificationHash"] = new string('a', 63),
            b => b["transitionKind"] = "deploy",
            b => b["operationId"] = new JsonObject { ["id"] = Guid.NewGuid().ToString("D") },
            b => b["instanceId"] = JsonNode.Parse("[[[[[[[[[1]]]]]]]]]"),
        };
        foreach (var mutate in cases)
        {
            var copy = Body();
            mutate(copy);
            Assert.Null(InternalAdmissionWire.Parse(Bytes(copy)));
        }
        var text = Body().ToJsonString();
        Assert.Null(InternalAdmissionWire.Parse(Encoding.UTF8.GetBytes(text.Replace("{\"schemaVersion\":1,", "{\"schemaVersion\":1,\"schemaVersion\":1,"))));
        Assert.Null(InternalAdmissionWire.Parse(Encoding.UTF8.GetBytes(text + new string(' ', InternalAdmissionWire.MaximumRequestBytes))));
        Assert.Null(InternalAdmissionWire.Parse(Encoding.UTF8.GetBytes("[" + text + "]")));
        Assert.Null(InternalAdmissionWire.Parse(Encoding.UTF8.GetBytes("not json")));
        Assert.Null(InternalAdmissionWire.Parse(ReadOnlyMemory<byte>.Empty));
    }

    [Fact]
    public void ResponsesCarryOnlyThePermitLocatorOrAFixedReason()
    {
        var now = new DateTimeOffset(2026, 11, 27, 6, 0, 0, TimeSpan.Zero);
        var permit = new WorkflowPermitIssued(Guid.NewGuid(), 2, 7, now, now.AddSeconds(2), false);
        var issued = WorkflowPermitAdmissionResult.Issued(permit);
        var json = JsonNode.Parse(InternalAdmissionWire.Serialize(issued))!.AsObject();
        Assert.Equal(["schemaVersion", "status", "permitId", "attempt", "authorityEpoch", "expiresAtUtc"], json.Select(p => p.Key).ToArray());
        Assert.Equal(("issued", permit.PermitId.ToString("D"), "2026-11-27T06:00:02.0000000Z"),
            ((string)json["status"]!, (string)json["permitId"]!, (string)json["expiresAtUtc"]!));
        Assert.Equal(200, InternalAdmissionWire.StatusCode(issued));
        foreach (var (result, status, reason) in new[]
        {
            (WorkflowPermitAdmissionResult.Denied("pin_not_current"), 403, "pin_not_current"),
            (WorkflowPermitAdmissionResult.Denied("request_invalid"), 400, "request_invalid"),
            (WorkflowPermitAdmissionResult.Denied("Npgsql said: secret"), 400, "request_invalid"),
            (WorkflowPermitAdmissionResult.Unavailable("overloaded"), 503, "overloaded"),
            (WorkflowPermitAdmissionResult.Unavailable("connection refused at 10.0.0.1"), 503, "unavailable"),
        })
        {
            var body = JsonNode.Parse(InternalAdmissionWire.Serialize(result))!.AsObject();
            Assert.Equal(3, body.Count);
            Assert.Equal(reason, (string)body["reasonCode"]!);
            Assert.Equal(status, InternalAdmissionWire.StatusCode(result));
        }
    }

    [Fact]
    public async Task TheListenerAdmitsOnlyAuthenticatedWorkersAndNeverUsesCookiesOrBearerHeaders()
    {
        using var pki = new InternalAdmissionTestPki();
        var seen = new List<(InternalServiceIdentity Caller, InternalAdmissionRequest Request)>();
        var permit = new WorkflowPermitIssued(Guid.NewGuid(), 1, 3, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddSeconds(2), false);
        var gate = new FairAsyncReaderWriterAdmissionGate();
        await using var app = InternalAdmissionListener.Build(pki.Settings(new IPEndPoint(IPAddress.Loopback, 0)),
            new StubAdmission((caller, request, _) =>
            {
                lock (seen) seen.Add((caller, request));
                return Task.FromResult(WorkflowPermitAdmissionResult.Issued(permit with { PermitId = request.RequestId }));
            }), gate, Clock);
        await app.StartAsync();
        var endpoint = new Uri(app.Urls.Single());

        using (var client = new WorkflowAdmissionClient(WorkerCredentialFile.Load(pki.WriteWorkerCredential(endpoint)), () => DateTimeOffset.UtcNow))
        {
            var call = Call();
            var response = await client.AdmitAsync(call);
            Assert.Equal(("issued", (Guid?)call.RequestId, 1, 3L), (response.Status, response.PermitId, response.Attempt, response.AuthorityEpoch));
            var (caller, request) = Assert.Single(seen);
            Assert.Equal(new InternalServiceIdentity(pki.ServiceId, pki.WorkerPin), caller);
            Assert.Equal((call.TenantId, call.InstanceId, call.StepId, call.OperationId, call.SpecificationHash, call.BootId),
                (request.TenantId, request.InstanceId, request.StepId, request.OperationId, request.SpecificationHash, request.BootId));
        }

        // The handshake refuses a missing certificate and every defective one; nothing reaches the admission.
        await Assert.ThrowsAnyAsync<HttpRequestException>(() => Raw(null).GetAsync(new Uri(endpoint, InternalAdmissionListener.ReadyPath)));
        var defective = pki.Defective();
        foreach (var name in new[] { "wrong-ca", "self-signed", "expired", "missing-eku", "other-installation", "two-uris" })
            await Assert.ThrowsAnyAsync<HttpRequestException>(() => Raw(defective[name]).GetAsync(new Uri(endpoint, InternalAdmissionListener.ReadyPath)));
        Assert.Single(seen);

        using var raw = Raw(pki.Worker);
        var ready = await raw.GetAsync(new Uri(endpoint, InternalAdmissionListener.ReadyPath));
        Assert.Equal(HttpStatusCode.OK, ready.StatusCode);
        Assert.Equal("{\"schemaVersion\":1,\"status\":\"ready\"}", await ready.Content.ReadAsStringAsync());
        foreach (var header in new[] { "Cookie", "Authorization" })
        {
            using var request = Post(endpoint, Bytes(Body()));
            request.Headers.TryAddWithoutValidation(header, header == "Cookie" ? "kordra=1" : "Bearer x");
            var refused = await raw.SendAsync(request);
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
            Assert.Contains("\"reasonCode\":\"request_invalid\"", await refused.Content.ReadAsStringAsync());
            Assert.False(refused.Headers.Contains("Set-Cookie"));
        }
        using (var wrongType = Post(endpoint, Bytes(Body())))
        {
            wrongType.Content!.Headers.ContentType = new("text/plain");
            Assert.Equal(HttpStatusCode.BadRequest, (await raw.SendAsync(wrongType)).StatusCode);
        }
        using (var oversized = Post(endpoint, new byte[InternalAdmissionWire.MaximumRequestBytes + 1]))
            Assert.Equal(HttpStatusCode.BadRequest, (await raw.SendAsync(oversized)).StatusCode);
        var unknown = Body();
        unknown["serviceId"] = Guid.NewGuid().ToString("D");
        using (var spoofed = Post(endpoint, Bytes(unknown)))
            Assert.Equal(HttpStatusCode.BadRequest, (await raw.SendAsync(spoofed)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await raw.GetAsync(new Uri(endpoint, "/internal/v1/other"))).StatusCode);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await raw.GetAsync(new Uri(endpoint, InternalAdmissionListener.AdmissionPath))).StatusCode);
        Assert.Single(seen);

        gate.Close();
        var closed = await raw.GetAsync(new Uri(endpoint, InternalAdmissionListener.ReadyPath));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, closed.StatusCode);
        await app.StopAsync();
    }

    [Fact]
    public async Task AtMostSixteenRunSixteenWaitAndAnyFurtherRequestIsRefusedAtOnce()
    {
        using var pki = new InternalAdmissionTestPki();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int entered = 0, active = 0, peak = 0;
        await using var app = InternalAdmissionListener.Build(pki.Settings(new IPEndPoint(IPAddress.Loopback, 0)),
            new StubAdmission(async (_, _, _) =>
            {
                Interlocked.Increment(ref entered);
                var now = Interlocked.Increment(ref active);
                for (var seen = Volatile.Read(ref peak); now > seen; seen = Volatile.Read(ref peak))
                    if (Interlocked.CompareExchange(ref peak, now, seen) == seen) break;
                // Holds its slot (ignoring the deadline) until the test releases it.
                await release.Task;
                Interlocked.Decrement(ref active);
                return WorkflowPermitAdmissionResult.Unavailable();
            }), new FairAsyncReaderWriterAdmissionGate(), Clock);
        await app.StartAsync();
        var endpoint = new Uri(app.Urls.Single());
        // Every connection completes its handshake first, so each request reaches the handler within milliseconds.
        var total = InternalAdmissionListener.MaximumInFlight + InternalAdmissionListener.MaximumQueued + 1;
        var connections = new List<RawConnection>();
        try
        {
            for (var i = 0; i < total; i++) connections.Add(await RawConnection.OpenAsync(endpoint, pki.Worker));
            foreach (var connection in connections.Take(InternalAdmissionListener.MaximumInFlight)) await connection.PostAsync(Bytes(Body()));
            for (var poll = 0; poll < 500 && Volatile.Read(ref entered) < InternalAdmissionListener.MaximumInFlight; poll++) await Task.Delay(10);
            Assert.Equal(InternalAdmissionListener.MaximumInFlight, Volatile.Read(ref entered));
            foreach (var connection in connections.Skip(InternalAdmissionListener.MaximumInFlight).Take(InternalAdmissionListener.MaximumQueued))
                await connection.PostAsync(Bytes(Body()));
            await Task.Delay(300);
            var refused = connections[^1];
            await refused.PostAsync(Bytes(Body()));
            var response = await refused.ReadAsync();
            Assert.StartsWith("HTTP/1.1 503", response);
            Assert.Contains("\"reasonCode\":\"overloaded\"", response);
            // Queued requests wait for a slot: only sixteen ever ran while the slots were held.
            Assert.Equal(InternalAdmissionListener.MaximumInFlight, Volatile.Read(ref entered));
            release.SetResult();
            foreach (var connection in connections.SkipLast(1)) Assert.StartsWith("HTTP/1.1 503", await connection.ReadAsync());
            Assert.True(peak <= InternalAdmissionListener.MaximumInFlight, "at most sixteen admissions run at once");
        }
        finally
        {
            release.TrySetResult();
            foreach (var connection in connections) connection.Dispose();
            await app.StopAsync();
        }
    }

    [Fact]
    public async Task AnAdmissionThatOutlivesItsDeadlineIsUnavailable()
    {
        using var pki = new InternalAdmissionTestPki();
        await using var app = InternalAdmissionListener.Build(pki.Settings(new IPEndPoint(IPAddress.Loopback, 0)),
            new StubAdmission(async (_, _, ct) =>
            {
                try { await Task.Delay(Timeout.Infinite, ct); }
                catch (OperationCanceledException) { }
                return WorkflowPermitAdmissionResult.Unavailable();
            }), new FairAsyncReaderWriterAdmissionGate(), Clock);
        await app.StartAsync();
        using var raw = Raw(pki.Worker);
        var timer = Stopwatch.StartNew();
        var response = await raw.SendAsync(Post(new Uri(app.Urls.Single()), Bytes(Body())));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.True(timer.Elapsed >= TimeSpan.FromSeconds(1.5) && timer.Elapsed < TimeSpan.FromSeconds(6), timer.Elapsed.ToString());
        await app.StopAsync();
    }

    [Fact]
    public async Task TheWorkerClientTrustsOnlyThePinnedServerAndFailsClosed()
    {
        using var pki = new InternalAdmissionTestPki();
        var reasons = new Queue<WorkflowPermitAdmissionResult>([WorkflowPermitAdmissionResult.Denied("pin_not_current"),
            WorkflowPermitAdmissionResult.Unavailable()]);
        await using var app = InternalAdmissionListener.Build(pki.Settings(new IPEndPoint(IPAddress.Loopback, 0)),
            new StubAdmission((_, _, _) => Task.FromResult(reasons.Dequeue())), new FairAsyncReaderWriterAdmissionGate(), Clock);
        await app.StartAsync();
        var endpoint = new Uri(app.Urls.Single());
        using (var client = new WorkflowAdmissionClient(WorkerCredentialFile.Load(pki.WriteWorkerCredential(endpoint)), () => DateTimeOffset.UtcNow))
        {
            Assert.True(await client.CheckReadyAsync());
            var denied = await client.AdmitAsync(Call());
            Assert.Equal(("denied", "pin_not_current"), (denied.Status, denied.ReasonCode));
            var unavailable = await client.AdmitAsync(Call());
            Assert.Equal(("unavailable", "unavailable"), (unavailable.Status, unavailable.ReasonCode));
        }
        // Another server key (wrong pin) and a closed port both fail closed before any request is sent.
        using (var wrongPin = new WorkflowAdmissionClient(WorkerCredentialFile.Load(pki.WriteWorkerCredential(endpoint,
            serverPin: new string('0', 64), name: "wrong-pin.json")), () => DateTimeOffset.UtcNow))
        {
            Assert.False(await wrongPin.CheckReadyAsync());
            Assert.Same(WorkflowAdmissionResponse.Unavailable, await wrongPin.AdmitAsync(Call()));
        }
        Assert.Empty(reasons);
        await app.StopAsync();
        using var closed = new WorkflowAdmissionClient(WorkerCredentialFile.Load(pki.WriteWorkerCredential(endpoint, name: "closed.json")),
            () => DateTimeOffset.UtcNow);
        Assert.False(await closed.CheckReadyAsync());
        Assert.Same(WorkflowAdmissionResponse.Unavailable, await closed.AdmitAsync(Call()));
    }

    [Fact]
    public void PrivateManifestAndCredentialFilesAreCheckedBeforeReading()
    {
        using var pki = new InternalAdmissionTestPki();
        var endpoint = new Uri("https://127.0.0.1:7443");
        var credential = WorkerCredentialFile.Load(pki.WriteWorkerCredential(endpoint));
        Assert.Equal((pki.InstallationId, pki.ServiceId, "https://127.0.0.1:7443/", pki.ServerPin, true),
            (credential.InstallationId, credential.ServiceId, credential.Endpoint.ToString(), credential.ServerSpkiSha256,
             credential.ClientCertificate.HasPrivateKey));
        var listener = InternalListenerManifest.Load(pki.WriteListenerManifest(new IPEndPoint(IPAddress.Loopback, 7443)));
        Assert.Equal((new IPEndPoint(IPAddress.Loopback, 7443), pki.InstallationId, true),
            (listener.Endpoint, listener.InstallationId, listener.ServerCertificate.HasPrivateKey));

        var invalidCredentials = new List<Action<Dictionary<string, object>>>
        {
            d => d["extra"] = 1,
            d => d.Remove("serverSpkiSha256"),
            d => d["serverSpkiSha256"] = new string('A', 64),
            d => d["endpoint"] = "https://api.internal:7443",
            d => d["endpoint"] = "http://127.0.0.1:7443",
            d => d["endpoint"] = "https://127.0.0.1",
            d => d["endpoint"] = "https://127.0.0.1:7443/internal",
            d => d["endpoint"] = "https://0.0.0.0:7443",
            d => d["installationCaPem"] = pki.Worker.ExportCertificatePem(),
            d => d["clientCertificatePem"] = pki.Worker.ExportCertificatePem() + pki.Server.ExportCertificatePem(),
            d => d["serviceId"] = Guid.Empty.ToString("D"),
        };
        var index = 0;
        foreach (var edit in invalidCredentials)
            Assert.Throws<InvalidOperationException>(() => WorkerCredentialFile.Load(pki.WriteWorkerCredential(endpoint, edit: edit, name: $"bad-{index++}.json")));
        Assert.Throws<InvalidOperationException>(() => InternalListenerManifest.Load(pki.WriteListenerManifest(new IPEndPoint(IPAddress.Loopback, 7443),
            d => d["port"] = 0, "bad-port.json")));
        Assert.Throws<InvalidOperationException>(() => InternalListenerManifest.Load(pki.WriteListenerManifest(new IPEndPoint(IPAddress.Loopback, 7443),
            d => d["serverPrivateKeyPem"] = pki.Server.ExportCertificatePem(), "bad-key.json")));

        // Permission and link checks run before any content is read.
        var shared = pki.WriteWorkerCredential(endpoint, name: "shared.json");
        File.SetUnixFileMode(shared, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead);
        Assert.Throws<InvalidOperationException>(() => WorkerCredentialFile.Load(shared));
        var link = Path.Combine(pki.Directory.FullName, "link.json");
        File.CreateSymbolicLink(link, pki.WriteWorkerCredential(endpoint, name: "target.json"));
        Assert.Throws<InvalidOperationException>(() => WorkerCredentialFile.Load(link));
        Assert.Throws<InvalidOperationException>(() => WorkerCredentialFile.Load("worker.json"));
        var path = pki.WriteWorkerCredential(endpoint, name: "dir-check.json");
        File.SetUnixFileMode(pki.Directory.FullName, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.OtherExecute);
        try
        {
            Assert.Throws<InvalidOperationException>(() => WorkerCredentialFile.Load(path));
            Assert.Throws<InvalidOperationException>(() => InternalListenerManifest.Load(path));
        }
        finally
        {
            File.SetUnixFileMode(pki.Directory.FullName, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        // Ancestor validation: group-writable, world-writable (even sticky non-system), and symlink ancestors are all refused.
        var ancestor = Directory.CreateDirectory(Path.Combine(pki.Directory.FullName, "ancestor"));
        var privateChild = Directory.CreateDirectory(Path.Combine(ancestor.FullName, "private"));
        File.SetUnixFileMode(privateChild.FullName, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        var nestedWorker = Path.Combine(privateChild.FullName, "worker.json");
        var nestedListener = Path.Combine(privateChild.FullName, "listener.json");
        File.Copy(pki.WriteWorkerCredential(endpoint, name: "seed-worker.json"), nestedWorker);
        File.Copy(pki.WriteListenerManifest(new IPEndPoint(IPAddress.Loopback, 7443), name: "seed-listener.json"), nestedListener);
        File.SetUnixFileMode(nestedWorker, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        File.SetUnixFileMode(nestedListener, UnixFileMode.UserRead | UnixFileMode.UserWrite);

        const UnixFileMode ownerRwx = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;
        try
        {
            // Group-writable non-sticky ancestor -> rejected for both loaders.
            File.SetUnixFileMode(ancestor.FullName, ownerRwx | UnixFileMode.GroupRead | UnixFileMode.GroupWrite | UnixFileMode.GroupExecute);
            Assert.Throws<InvalidOperationException>(() => WorkerCredentialFile.Load(nestedWorker));
            Assert.Throws<InvalidOperationException>(() => InternalListenerManifest.Load(nestedListener));

            // World-writable sticky non-system ancestor -> still rejected (only OS sticky roots like /tmp are exempt).
            File.SetUnixFileMode(ancestor.FullName, ownerRwx | UnixFileMode.GroupRead | UnixFileMode.GroupWrite | UnixFileMode.GroupExecute |
                UnixFileMode.OtherRead | UnixFileMode.OtherWrite | UnixFileMode.OtherExecute | UnixFileMode.StickyBit);
            Assert.Throws<InvalidOperationException>(() => WorkerCredentialFile.Load(nestedWorker));
            Assert.Throws<InvalidOperationException>(() => InternalListenerManifest.Load(nestedListener));

            // Symlink ancestor pointing to a tight 0755 ancestor -> rejected for both loaders.
            File.SetUnixFileMode(ancestor.FullName, ownerRwx | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
            var symlinkAncestor = Path.Combine(pki.Directory.FullName, "ancestor-link");
            Directory.CreateSymbolicLink(symlinkAncestor, ancestor.FullName);
            Assert.Throws<InvalidOperationException>(() => WorkerCredentialFile.Load(Path.Combine(symlinkAncestor, "private", "worker.json")));
            Assert.Throws<InvalidOperationException>(() => InternalListenerManifest.Load(Path.Combine(symlinkAncestor, "private", "listener.json")));

            // Tight non-symlink ancestor (0755) with 0700 parent and 0600 file -> accepted by both loaders.
            var loadedCred = WorkerCredentialFile.Load(nestedWorker);
            Assert.Equal(pki.InstallationId, loadedCred.InstallationId);
            var loadedListener = InternalListenerManifest.Load(nestedListener);
            Assert.Equal(pki.InstallationId, loadedListener.InstallationId);
        }
        finally
        {
            File.SetUnixFileMode(ancestor.FullName, ownerRwx);
        }

        // POSIX lstat owner verification: real OS sticky temp root is root-owned (UID 0), our test dir is owned by euid,
        // and canonical sticky roots owned by any non-root account (or non-writable ancestors owned by another account) are rejected.
        var systemStickyRoot = OperatingSystem.IsMacOS() ? "/private/tmp" : "/tmp";
        Assert.True(PrivateUnixFileGuard.TryGetOwnerUid(systemStickyRoot, out var stickyRootUid));
        Assert.Equal(0u, stickyRootUid);
        Assert.True(PrivateUnixFileGuard.TryGetOwnerUid(pki.Directory.FullName, out var testDirUid));
        Assert.Equal(PrivateUnixFileGuard.GetEffectiveUid(), testDirUid);

        const UnixFileMode stickyWorldWritable = ownerRwx | UnixFileMode.GroupRead | UnixFileMode.GroupWrite | UnixFileMode.GroupExecute |
            UnixFileMode.OtherRead | UnixFileMode.OtherWrite | UnixFileMode.OtherExecute | UnixFileMode.StickyBit;
        const UnixFileMode mode0755 = ownerRwx | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute;
        Assert.True(PrivateUnixFileGuard.IsTrustedAncestorDirectory("/tmp", stickyWorldWritable, ownerUid: 0u, effectiveUid: 1000u));
        Assert.True(PrivateUnixFileGuard.IsTrustedAncestorDirectory("/private/tmp", stickyWorldWritable, ownerUid: 0u, effectiveUid: 501u));
        Assert.False(PrivateUnixFileGuard.IsTrustedAncestorDirectory("/tmp", stickyWorldWritable, ownerUid: 1001u, effectiveUid: 1000u));
        Assert.False(PrivateUnixFileGuard.IsTrustedAncestorDirectory("/tmp", stickyWorldWritable, ownerUid: 1000u, effectiveUid: 1000u));
        Assert.False(PrivateUnixFileGuard.IsTrustedAncestorDirectory("/tmp", stickyWorldWritable & ~UnixFileMode.StickyBit, ownerUid: 0u, effectiveUid: 1000u));
        Assert.False(PrivateUnixFileGuard.IsTrustedAncestorDirectory("/var/custom", stickyWorldWritable, ownerUid: 0u, effectiveUid: 1000u));
        Assert.False(PrivateUnixFileGuard.IsTrustedAncestorDirectory("/home/attacker", mode0755, ownerUid: 1001u, effectiveUid: 1000u));
        Assert.True(PrivateUnixFileGuard.IsTrustedAncestorDirectory("/home/kordra", mode0755, ownerUid: 1000u, effectiveUid: 1000u));
        Assert.True(PrivateUnixFileGuard.IsTrustedAncestorDirectory("/etc/kordra", mode0755, ownerUid: 0u, effectiveUid: 1000u));
        Assert.False(PrivateUnixFileGuard.IsTrustedAncestorDirectory("/etc/kordra", mode0755 | UnixFileMode.GroupWrite, ownerUid: 0u, effectiveUid: 1000u));

        // A wildcard bind address is refused by the listener factory itself.
        var wildcard = InternalListenerManifest.Load(pki.WriteListenerManifest(new IPEndPoint(IPAddress.Any, 7443), name: "wildcard.json"));
        Assert.Throws<ArgumentException>(() => InternalAdmissionListener.Build(wildcard, new StubAdmission((_, _, _) =>
            Task.FromResult(WorkflowPermitAdmissionResult.Unavailable())), new FairAsyncReaderWriterAdmissionGate(), Clock));
    }

    internal static JsonObject Body() => new()
    {
        ["schemaVersion"] = 1, ["requestId"] = Guid.NewGuid().ToString("D"), ["tenantId"] = Guid.NewGuid().ToString("D"),
        ["instanceId"] = Guid.NewGuid().ToString("D"), ["stepId"] = Guid.NewGuid().ToString("D"),
        ["operationId"] = Guid.NewGuid().ToString("D"), ["expectedVersion"] = 1, ["specificationHash"] = new string('a', 64),
        ["transitionKind"] = "admit", ["bootId"] = Guid.NewGuid().ToString("D"), ["custodyEpoch"] = 0
    };

    private static WorkflowAdmissionCall Call() => new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
        1, new string('b', 64), "checkpoint", Guid.NewGuid(), 0);

    private static byte[] Bytes(JsonNode node) => Encoding.UTF8.GetBytes(node.ToJsonString());

    private static HttpRequestMessage Post(Uri endpoint, byte[] body)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, new Uri(endpoint, InternalAdmissionListener.AdmissionPath))
        { Content = new ByteArrayContent(body) };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        return request;
    }

    /// <summary>Test-only raw client: accepts any server certificate so the server-side checks are what is under test.</summary>
    private static HttpClient Raw(X509Certificate2? certificate) => new(new SocketsHttpHandler
    {
        UseProxy = false, AllowAutoRedirect = false, UseCookies = false, MaxConnectionsPerServer = 64,
        SslOptions = new()
        {
            EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13,
            ClientCertificates = certificate is null ? null : new X509CertificateCollection { certificate },
            RemoteCertificateValidationCallback = (_, _, _, _) => true
        }
    }) { Timeout = TimeSpan.FromSeconds(15) };

    /// <summary>One pre-authenticated TLS connection for exact request timing (HTTP/1.1 written by hand).</summary>
    private sealed class RawConnection : IDisposable
    {
        private readonly TcpClient tcp;
        private readonly SslStream tls;

        private RawConnection(TcpClient tcp, SslStream tls) { this.tcp = tcp; this.tls = tls; }

        internal static async Task<RawConnection> OpenAsync(Uri endpoint, X509Certificate2 certificate)
        {
            var tcp = new TcpClient();
            await tcp.ConnectAsync(IPAddress.Loopback, endpoint.Port);
            var tls = new SslStream(tcp.GetStream(), false);
            await tls.AuthenticateAsClientAsync(new SslClientAuthenticationOptions
            {
                TargetHost = "127.0.0.1",
                ClientCertificates = [certificate],
                EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13,
                RemoteCertificateValidationCallback = (_, _, _, _) => true
            });
            return new(tcp, tls);
        }

        internal async Task PostAsync(byte[] body)
        {
            await tls.WriteAsync(Encoding.ASCII.GetBytes($"POST {InternalAdmissionListener.AdmissionPath} HTTP/1.1\r\nHost: 127.0.0.1\r\n" +
                $"Content-Type: application/json\r\nContent-Length: {body.Length}\r\n\r\n"));
            await tls.WriteAsync(body);
            await tls.FlushAsync();
        }

        internal async Task<string> ReadAsync()
        {
            using var budget = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            var buffer = new byte[16 * 1024];
            var length = 0;
            while (true)
            {
                var read = await tls.ReadAsync(buffer.AsMemory(length), budget.Token);
                if (read == 0) break;
                length += read;
                var text = Encoding.ASCII.GetString(buffer, 0, length);
                var end = text.IndexOf("\r\n\r\n", StringComparison.Ordinal);
                var header = text.Split("\r\n").FirstOrDefault(h => h.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase));
                if (end >= 0 && header is not null && length >= end + 4 + int.Parse(header["Content-Length:".Length..].Trim(),
                        System.Globalization.CultureInfo.InvariantCulture))
                    return text;
            }
            return Encoding.ASCII.GetString(buffer, 0, length);
        }

        public void Dispose()
        {
            tls.Dispose();
            tcp.Dispose();
        }
    }

    private sealed class StubAdmission(
        Func<InternalServiceIdentity, InternalAdmissionRequest, CancellationToken, Task<WorkflowPermitAdmissionResult>> admit)
        : IWorkflowPermitAdmission
    {
        public Task<WorkflowPermitAdmissionResult> AdmitAsync(InternalServiceIdentity caller, InternalAdmissionRequest request,
            CancellationToken ct = default) => admit(caller, request, ct);
    }
}
