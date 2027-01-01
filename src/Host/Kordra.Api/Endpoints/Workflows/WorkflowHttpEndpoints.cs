using System.Globalization;
using System.Text.Json;
using Kordra.Modules.IdentityAccess.Contracts;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.Extensions.Primitives;

namespace Kordra.Api;

public sealed record ParsedWorkflowReauthorization(Guid InstanceId, Guid RequestId, long ExpectedVersion)
{
    public override string ToString() => "ParsedWorkflowReauthorization [selection only]";
}

public enum WorkflowHttpMutationStatus
{
    Accepted,
    Invalid,
    Denied,
    NotFound,
    Conflict,
    PreconditionFailed,
    CapacityExceeded,
    Unavailable,
    Unknown
}

public sealed record WorkflowHttpMutationResult(
    WorkflowHttpMutationStatus Status,
    Guid? InstanceId = null,
    long Version = 0,
    string? SpecificationHash = null,
    string? State = null,
    bool Replayed = false,
    Guid? OpaqueOperationId = null);

public enum WorkflowHttpReadStatus { Ok, NotFound, Invalid, Denied, Unavailable, Unknown }

public sealed record WorkflowHttpReadResult(WorkflowHttpReadStatus Status, ReadOnlyMemory<byte> Payload = default);

/// <summary>
/// 12.3f scope-safe HTTP handler port for Durable Workflow v1 routes. Not registered in default local-pilot DI until
/// explicit two-process activation passes <see cref="WorkflowActivationGate"/>.
/// </summary>
public interface IWorkflowHttpCommandHandler
{
    Task<WorkflowHttpMutationResult> StartAsync(SessionSelection subject, ParsedWorkflowStart request, Guid correlationId, CancellationToken ct);
    Task<WorkflowHttpReadResult> ReadAsync(SessionSelection subject, Guid instanceId, long? beforeVersion, Guid correlationId, CancellationToken ct);
    Task<WorkflowHttpMutationResult> CancelAsync(SessionSelection subject, ParsedWorkflowCancellation request, Guid correlationId, CancellationToken ct);
    Task<WorkflowHttpMutationResult> ReconcileAsync(SessionSelection subject, ParsedWorkflowReconciliation request, Guid correlationId, CancellationToken ct);
    Task<WorkflowHttpMutationResult> ReauthorizeAsync(SessionSelection subject, ParsedWorkflowReauthorization request, Guid correlationId, CancellationToken ct);
}

/// <summary>Closed decoder for <c>POST /api/v1/workflows/{id}/reauthorizations</c> (Durable Workflow v1).</summary>
public static class WorkflowReauthorizationRequestParser
{
    private static readonly string[] Fields = ["schemaVersion", "requestId"];

    public static ParsedWorkflowReauthorization Parse(string instance, ReadOnlyMemory<byte> body, StringValues ifMatch)
    {
        if (body.Length > ReleaseRequestParser.MaximumBodyBytes) throw new ReleaseBodyLimitException();
        if (!ReleaseRequestParser.GuidValue(instance, out var instanceId)) throw Invalid();
        var expectedVersion = WorkflowEtag.ParseRequired(ifMatch, instanceId);
        using var document = JsonDocument.Parse(body, new JsonDocumentOptions { MaxDepth = 2 });
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object) throw Invalid();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in root.EnumerateObject())
            if (Array.IndexOf(Fields, property.Name) < 0 || !seen.Add(property.Name)) throw Invalid();
        if (seen.Count != Fields.Length || root.GetProperty("schemaVersion").GetRawText() != "1" ||
            root.GetProperty("requestId").ValueKind != JsonValueKind.String ||
            !ReleaseRequestParser.GuidValue(root.GetProperty("requestId").GetString(), out var requestId))
            throw Invalid();
        return new(instanceId, requestId, expectedVersion);
    }

    private static FormatException Invalid() => new("Invalid workflow reauthorization request.");
}

public static class WorkflowEtag
{
    public static string Format(Guid instanceId, long version) =>
        $"\"wfl-v1:{instanceId.ToString("D")}:{version.ToString(CultureInfo.InvariantCulture)}\"";

    public static long ParseRequired(StringValues ifMatch, Guid expectedInstanceId)
    {
        if (ifMatch.Count == 0) throw new ReleasePreconditionException();
        if (ifMatch.Count != 1 || ifMatch[0] is not { Length: >= 12 and <= 128 } raw ||
            raw.StartsWith("W/", StringComparison.Ordinal) || raw[0] != '"' || raw[^1] != '"')
            throw new ReleasePreconditionException();
        var parts = raw[1..^1].Split(':');
        if (parts.Length != 3 || parts[0] != "wfl-v1" ||
            !ReleaseRequestParser.GuidValue(parts[1], out var id) || id != expectedInstanceId ||
            !long.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var version) ||
            version is < 1 or long.MaxValue || parts[2] != version.ToString(CultureInfo.InvariantCulture))
            throw new ReleasePreconditionException();
        return version;
    }
}

/// <summary>
/// 12.3f canonical HTTP routes for Durable Workflow v1 (start, scoped metadata read, cancel, evidence-bound reconciliation,
/// reauthorization). Enforces <see cref="AuthorityWriterRegistry.RequireEnforcedCoverage"/> at mapping time, requires
/// authenticated session + CSRF + exact JSON framing + strong ETag where mandated, and sets <c>Cache-Control: no-store</c>.
/// </summary>
public static class WorkflowHttpEndpoints
{
    public static void Map(WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        AuthorityWriterRegistry.RequireEnforcedCoverage();

        app.MapPost("/api/v1/environments/{environment}/workflows",
            (HttpContext c, string environment) => StartAsync(c, environment));
        app.MapGet("/api/v1/workflows/{workflow}",
            (HttpContext c, string workflow) => ReadAsync(c, workflow));
        app.MapPost("/api/v1/workflows/{workflow}/cancel",
            (HttpContext c, string workflow) => CancelAsync(c, workflow));
        app.MapPost("/api/v1/workflows/{workflow}/reconciliation-decisions",
            (HttpContext c, string workflow) => ReconcileAsync(c, workflow));
        app.MapPost("/api/v1/workflows/{workflow}/reauthorizations",
            (HttpContext c, string workflow) => ReauthorizeAsync(c, workflow));
    }

    private static async Task StartAsync(HttpContext context, string environment)
    {
        NoStore(context);
        var correlation = Guid.NewGuid();
        var subject = LocalAuthenticationEndpoints.CurrentSessionSelection(context);
        if (subject is null) { await FailAsync(context, 401, correlation); return; }
        try
        {
            await ValidateMutationPreludeAsync(context);
            var bytes = await ReleaseRequestParser.ReadBodyAsync(context.Request.Body, context.RequestAborted);
            var parsed = WorkflowStartRequestParser.Parse(environment, bytes, context.Request.Headers["Idempotency-Key"]);
            var handler = context.RequestServices.GetRequiredService<IWorkflowHttpCommandHandler>();
            var result = await handler.StartAsync(subject, parsed, correlation, context.RequestAborted);
            await WriteMutationAsync(context, result, correlation);
        }
        catch (AntiforgeryValidationException) { await FailAsync(context, 403, correlation); }
        catch (ReleaseBodyLimitException) { await FailAsync(context, 413, correlation); }
        catch (ReleasePreconditionException) { await FailAsync(context, 412, correlation); }
        catch (Exception error) when (error is FormatException or JsonException) { await FailAsync(context, 400, correlation); }
        catch { await FailAsync(context, 503, correlation); }
    }

    private static async Task ReadAsync(HttpContext context, string workflow)
    {
        NoStore(context);
        var correlation = Guid.NewGuid();
        var subject = LocalAuthenticationEndpoints.CurrentSessionSelection(context);
        if (subject is null) { await FailAsync(context, 401, correlation); return; }
        try
        {
            if (!ReleaseRequestParser.GuidValue(workflow, out var instanceId) ||
                context.Request.ContentLength is > 0 || context.Request.Headers.ContainsKey("Transfer-Encoding"))
            {
                await FailAsync(context, 400, correlation);
                return;
            }
            long? beforeVersion = null;
            if (context.Request.Query.Count > 0)
            {
                if (context.Request.Query.Count != 1 || !context.Request.Query.TryGetValue("beforeVersion", out var values) ||
                    values.Count != 1 || values[0] is not { Length: >= 1 } raw ||
                    !long.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var parsedCursor) ||
                    parsedCursor < 1 || raw != parsedCursor.ToString(CultureInfo.InvariantCulture))
                {
                    await FailAsync(context, 400, correlation);
                    return;
                }
                beforeVersion = parsedCursor;
            }
            var handler = context.RequestServices.GetRequiredService<IWorkflowHttpCommandHandler>();
            var result = await handler.ReadAsync(subject, instanceId, beforeVersion, correlation, context.RequestAborted);
            if (result.Status == WorkflowHttpReadStatus.Ok)
            {
                if (result.Payload.Length is < 1 or > 256 * 1024) { await FailAsync(context, 503, correlation); return; }
                context.Response.StatusCode = 200;
                context.Response.ContentType = "application/json; charset=utf-8";
                context.Response.ContentLength = result.Payload.Length;
                await context.Response.Body.WriteAsync(result.Payload, context.RequestAborted);
                return;
            }
            await FailAsync(context, result.Status switch
            {
                WorkflowHttpReadStatus.Invalid => 400,
                WorkflowHttpReadStatus.Denied => 403,
                WorkflowHttpReadStatus.NotFound => 404,
                _ => 503
            }, correlation);
        }
        catch (FormatException) { await FailAsync(context, 400, correlation); }
        catch { await FailAsync(context, 503, correlation); }
    }

    private static async Task CancelAsync(HttpContext context, string workflow)
    {
        NoStore(context);
        var correlation = Guid.NewGuid();
        var subject = LocalAuthenticationEndpoints.CurrentSessionSelection(context);
        if (subject is null) { await FailAsync(context, 401, correlation); return; }
        try
        {
            await ValidateMutationPreludeAsync(context);
            if (!ReleaseRequestParser.GuidValue(workflow, out var instanceId)) throw new FormatException();
            var expectedVersion = WorkflowEtag.ParseRequired(context.Request.Headers.IfMatch, instanceId);
            var bytes = await ReleaseRequestParser.ReadBodyAsync(context.Request.Body, context.RequestAborted);
            var parsed = WorkflowOperatorRequestParser.ParseCancellation(workflow, bytes, expectedVersion);
            var handler = context.RequestServices.GetRequiredService<IWorkflowHttpCommandHandler>();
            var result = await handler.CancelAsync(subject, parsed, correlation, context.RequestAborted);
            await WriteMutationAsync(context, result, correlation);
        }
        catch (AntiforgeryValidationException) { await FailAsync(context, 403, correlation); }
        catch (ReleaseBodyLimitException) { await FailAsync(context, 413, correlation); }
        catch (ReleasePreconditionException) { await FailAsync(context, 412, correlation); }
        catch (Exception error) when (error is FormatException or JsonException) { await FailAsync(context, 400, correlation); }
        catch { await FailAsync(context, 503, correlation); }
    }

    private static async Task ReconcileAsync(HttpContext context, string workflow)
    {
        NoStore(context);
        var correlation = Guid.NewGuid();
        var subject = LocalAuthenticationEndpoints.CurrentSessionSelection(context);
        if (subject is null) { await FailAsync(context, 401, correlation); return; }
        try
        {
            await ValidateMutationPreludeAsync(context);
            var bytes = await ReleaseRequestParser.ReadBodyAsync(context.Request.Body, context.RequestAborted);
            var parsed = WorkflowOperatorRequestParser.ParseReconciliation(workflow, bytes);
            var handler = context.RequestServices.GetRequiredService<IWorkflowHttpCommandHandler>();
            var result = await handler.ReconcileAsync(subject, parsed, correlation, context.RequestAborted);
            await WriteMutationAsync(context, result, correlation);
        }
        catch (AntiforgeryValidationException) { await FailAsync(context, 403, correlation); }
        catch (ReleaseBodyLimitException) { await FailAsync(context, 413, correlation); }
        catch (Exception error) when (error is FormatException or JsonException) { await FailAsync(context, 400, correlation); }
        catch { await FailAsync(context, 503, correlation); }
    }

    private static async Task ReauthorizeAsync(HttpContext context, string workflow)
    {
        NoStore(context);
        var correlation = Guid.NewGuid();
        var subject = LocalAuthenticationEndpoints.CurrentSessionSelection(context);
        if (subject is null) { await FailAsync(context, 401, correlation); return; }
        try
        {
            await ValidateMutationPreludeAsync(context);
            var bytes = await ReleaseRequestParser.ReadBodyAsync(context.Request.Body, context.RequestAborted);
            var parsed = WorkflowReauthorizationRequestParser.Parse(workflow, bytes, context.Request.Headers.IfMatch);
            var handler = context.RequestServices.GetRequiredService<IWorkflowHttpCommandHandler>();
            var result = await handler.ReauthorizeAsync(subject, parsed, correlation, context.RequestAborted);
            await WriteMutationAsync(context, result, correlation);
        }
        catch (AntiforgeryValidationException) { await FailAsync(context, 403, correlation); }
        catch (ReleaseBodyLimitException) { await FailAsync(context, 413, correlation); }
        catch (ReleasePreconditionException) { await FailAsync(context, 412, correlation); }
        catch (Exception error) when (error is FormatException or JsonException) { await FailAsync(context, 400, correlation); }
        catch { await FailAsync(context, 503, correlation); }
    }

    private static async Task ValidateMutationPreludeAsync(HttpContext context)
    {
        await context.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(context);
        if (context.Request.Query.Count != 0 || !context.Request.HasJsonContentType() ||
            context.Request.Headers.ContentEncoding.Count != 0 || !ReleaseRequestParser.ValidFraming(context.Request))
            throw new FormatException("Invalid workflow mutation framing.");
    }

    private static Task WriteMutationAsync(HttpContext context, WorkflowHttpMutationResult result, Guid correlation)
    {
        if (result.Status == WorkflowHttpMutationStatus.Accepted)
        {
            if (result.InstanceId is not { } id || id == Guid.Empty || result.Version < 1)
                return FailAsync(context, 503, correlation);
            context.Response.StatusCode = 202;
            context.Response.Headers.ETag = WorkflowEtag.Format(id, result.Version);
            return context.Response.WriteAsJsonAsync(new
            {
                schemaVersion = 1,
                correlationId = correlation.ToString("D"),
                instanceId = id.ToString("D"),
                version = result.Version,
                specificationHash = result.SpecificationHash,
                state = result.State,
                replayed = result.Replayed
            }, context.RequestAborted);
        }

        if (result.Status == WorkflowHttpMutationStatus.Unknown)
        {
            context.Response.StatusCode = 503;
            return context.Response.WriteAsJsonAsync(new
            {
                schemaVersion = 1,
                correlationId = correlation.ToString("D"),
                code = "commit_unknown",
                operationId = result.OpaqueOperationId?.ToString("D")
            }, context.RequestAborted);
        }

        if (result.Status == WorkflowHttpMutationStatus.CapacityExceeded)
            return FailAsync(context, 503, correlation, "capacity_exceeded");

        return FailAsync(context, result.Status switch
        {
            WorkflowHttpMutationStatus.Invalid => 400,
            WorkflowHttpMutationStatus.Denied => 403,
            WorkflowHttpMutationStatus.NotFound => 404,
            WorkflowHttpMutationStatus.Conflict => 409,
            WorkflowHttpMutationStatus.PreconditionFailed => 412,
            _ => 503
        }, correlation);
    }

    private static void NoStore(HttpContext context)
    {
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers.Pragma = "no-cache";
    }

    private static Task FailAsync(HttpContext context, int status, Guid correlation, string? codeOverride = null)
    {
        NoStore(context);
        if (context.Response.HasStarted || context.RequestAborted.IsCancellationRequested)
        {
            context.Abort();
            return Task.CompletedTask;
        }
        context.Response.StatusCode = status;
        var code = codeOverride ?? status switch
        {
            400 => "invalid_request",
            401 => "session_invalid",
            403 => "request_denied",
            404 => "workflow_not_found",
            409 => "conflict",
            412 => "precondition_failed",
            413 => "body_too_large",
            _ => "workflow_unavailable"
        };
        return context.Response.WriteAsJsonAsync(new
        {
            schemaVersion = 1,
            correlationId = correlation.ToString("D"),
            code
        }, context.RequestAborted);
    }
}
