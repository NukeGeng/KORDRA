using System.Globalization;
using System.Text.Json;
using Kordra.Modules.IdentityAccess.Infrastructure;

namespace Kordra.Api;

/// <summary>
/// One schemaVersion 1 internal admission request. It names the workflow operation only: the service comes from mTLS, and the
/// body never carries a service, actor, grant or epoch.
/// </summary>
public sealed record InternalAdmissionRequest(Guid RequestId, Guid TenantId, Guid InstanceId, Guid StepId, Guid OperationId,
    long ExpectedVersion, string SpecificationHash, string TransitionKind, Guid BootId, long CustodyEpoch)
{
    public override string ToString() => "InternalAdmissionRequest [redacted]";
}

/// <summary>Outcome of one admission: <c>issued</c> after a durable commit (or the exact replay of one), <c>denied</c> or
/// <c>unavailable</c> with a fixed reason code. Never carries evidence, tokens or secrets.</summary>
public sealed record WorkflowPermitAdmissionResult(string Status, WorkflowPermitIssued? Permit, string? ReasonCode)
{
    public static WorkflowPermitAdmissionResult Issued(WorkflowPermitIssued permit) =>
        new("issued", permit ?? throw new ArgumentNullException(nameof(permit)), null);
    public static WorkflowPermitAdmissionResult Denied(string reason) => new("denied", null, InternalAdmissionWire.DenyCode(reason));
    public static WorkflowPermitAdmissionResult Unavailable(string reason = "unavailable") =>
        new("unavailable", null, reason is "overloaded" or "unknown" ? reason : "unavailable");
}

/// <summary>
/// 12.3d (D4) wire of <c>POST /internal/v1/workflow-admissions</c>: request at most 16 KiB and depth 8 with exactly the
/// schemaVersion 1 fields (unknown or duplicate fields are invalid), response at most 8 KiB. Reason codes are a fixed
/// allowlist; any other refusal is reported as <c>unavailable</c>.
/// </summary>
public static class InternalAdmissionWire
{
    public const int MaximumRequestBytes = 16 * 1024;
    public const int MaximumResponseBytes = 8 * 1024;
    public const int MaximumDepth = 8;
    private const string TimeFormat = "yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'";
    private static readonly string[] Fields = ["schemaVersion", "requestId", "tenantId", "instanceId", "stepId", "operationId",
        "expectedVersion", "specificationHash", "transitionKind", "bootId", "custodyEpoch"];

    /// <summary>Denial reasons the issuer and the IAM owner functions can return; nothing else leaves the listener.</summary>
    public static IReadOnlySet<string> DenyCodes { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        "request_invalid", "delegation_not_current", "binding_conflict", "evidence_invalid", "authority_expired",
        "authority_not_current", "session_revoked", "release_not_current", "resource_not_current", "policy_not_current",
        "scope_denied", "permit_conflict", "service_not_admitted", "operation_already_consumed", "attempts_exhausted",
        "pin_not_current"
    };

    public static string DenyCode(string? reason) => reason is not null && DenyCodes.Contains(reason) ? reason : "request_invalid";

    /// <summary>The exact request, or null for anything else (size, depth, shape, duplicate or unknown fields, types).</summary>
    public static InternalAdmissionRequest? Parse(ReadOnlyMemory<byte> body)
    {
        if (body.Length is 0 or > MaximumRequestBytes) return null;
        try
        {
            using var document = JsonDocument.Parse(body, new JsonDocumentOptions { MaxDepth = MaximumDepth });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return null;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in root.EnumerateObject())
                if (!Fields.Contains(property.Name, StringComparer.Ordinal) || !seen.Add(property.Name)) return null;
            if (seen.Count != Fields.Length || root.GetProperty("schemaVersion").GetRawText() != "1" ||
                !Id(root, "requestId", out var request) || !Id(root, "tenantId", out var tenant) ||
                !Id(root, "instanceId", out var instance) || !Id(root, "stepId", out var step) ||
                !Id(root, "operationId", out var operation) || !Id(root, "bootId", out var boot) ||
                !Count(root, "expectedVersion", out var expected) || expected < 1 || expected >= long.MaxValue ||
                !Count(root, "custodyEpoch", out var custody) ||
                Text(root, "specificationHash") is not { Length: 64 } hash || !hash.All(char.IsAsciiHexDigitLower) ||
                Text(root, "transitionKind") is not { } kind || !WorkflowDelegationAuthority.PilotKinds.Contains(kind))
                return null;
            return new(request, tenant, instance, step, operation, expected, hash, kind, boot, custody);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>The schemaVersion 1 response body; issued results carry only the permit locator, attempt, epoch and expiry.</summary>
    public static byte[] Serialize(WorkflowPermitAdmissionResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            writer.WriteNumber("schemaVersion", 1);
            writer.WriteString("status", result.Status);
            if (result.Status == "issued" && result.Permit is { } permit)
            {
                writer.WriteString("permitId", permit.PermitId.ToString("D"));
                writer.WriteNumber("attempt", permit.Attempt);
                writer.WriteNumber("authorityEpoch", permit.AuthorityEpoch);
                writer.WriteString("expiresAtUtc", permit.ExpiresAtUtc.UtcDateTime.ToString(TimeFormat, CultureInfo.InvariantCulture));
            }
            else
            {
                writer.WriteString("reasonCode", result.ReasonCode ?? "unavailable");
            }
            writer.WriteEndObject();
        }
        var bytes = buffer.ToArray();
        return bytes.Length <= MaximumResponseBytes ? bytes : throw new InvalidOperationException("Internal admission response too large.");
    }

    /// <summary>HTTP status for a result: 200 issued, 400 invalid request, 403 other denials, 503 unavailable.</summary>
    public static int StatusCode(WorkflowPermitAdmissionResult result) => result.Status switch
    {
        "issued" => 200,
        "denied" when result.ReasonCode == "request_invalid" => 400,
        "denied" => 403,
        _ => 503
    };

    private static bool Id(JsonElement root, string name, out Guid value)
    {
        value = Guid.Empty;
        return Text(root, name) is { } text && ReleaseRequestParser.GuidValue(text, out value);
    }

    private static bool Count(JsonElement root, string name, out long value)
    {
        value = 0;
        var element = root.GetProperty(name);
        return element.ValueKind == JsonValueKind.Number && element.TryGetInt64(out value) && value >= 0 &&
            element.GetRawText() == value.ToString(CultureInfo.InvariantCulture);
    }

    private static string? Text(JsonElement root, string name) =>
        root.GetProperty(name) is { ValueKind: JsonValueKind.String } element ? element.GetString() : null;
}
