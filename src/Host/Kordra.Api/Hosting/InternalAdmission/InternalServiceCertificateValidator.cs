using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Kordra.Modules.IdentityAccess.Contracts;

namespace Kordra.Api;

/// <summary>
/// The authenticated internal caller: the service named by the certificate URI SAN and the SPKI SHA-256 pin of the presented
/// leaf. Authentication only; IAM decides under the fence whether that pin is current for the service.
/// </summary>
public sealed record InternalServiceIdentity(Guid ServiceId, string SpkiSha256)
{
    public override string ToString() => "InternalServiceIdentity [redacted]";
}

/// <summary>
/// 12.3d (D2) validates a worker client certificate without any database or network I/O: custom root trust of exactly the
/// installation CA (no system store, no AIA/OCSP downloads, no revocation check), a leaf issued directly by that CA, not a CA
/// itself, EKU clientAuth, valid at trusted time, ECDSA P-256/P-384 or RSA of at least 3072 bits, and exactly one SAN entry:
/// the URI <c>urn:kordra:installation:&lt;installation&gt;:service:&lt;service&gt;</c> of this installation. Revocation goes
/// through the IAM registry (pin expiry, retire/revoke and the epoch) on every request, never through CRL or OCSP.
/// </summary>
public sealed class InternalServiceCertificateValidator : IDisposable
{
    private const string ClientAuth = "1.3.6.1.5.5.7.3.2";
    private const string SubjectAlternativeName = "2.5.29.17";
    private const string EcPublicKey = "1.2.840.10045.2.1";
    private const string RsaPublicKey = "1.2.840.113549.1.1.1";
    private const string P256 = "1.2.840.10045.3.1.7";
    private const string P384 = "1.3.132.0.34";
    private readonly Guid installationId;
    private readonly byte[] authority;
    private readonly X509Certificate2 handshakeAuthority;
    private readonly IAuthorityClock clock;

    public InternalServiceCertificateValidator(Guid installationId, X509Certificate2 installationCa, IAuthorityClock clock)
    {
        ArgumentNullException.ThrowIfNull(installationCa);
        ArgumentNullException.ThrowIfNull(clock);
        if (installationId == Guid.Empty) throw new ArgumentException("A trusted installation is required.", nameof(installationId));
        if (installationCa.Extensions.OfType<X509BasicConstraintsExtension>().SingleOrDefault() is not { CertificateAuthority: true })
            throw new ArgumentException("The installation CA must be a CA certificate.", nameof(installationCa));
        this.installationId = installationId;
        this.clock = clock;
        authority = installationCa.RawData;
        handshakeAuthority = X509CertificateLoader.LoadCertificate(authority);
    }

    /// <summary>The caller identity, or null when any check fails (fail closed; never throws for a presented certificate).</summary>
    public InternalServiceIdentity? Identify(X509Certificate? presented)
    {
        if (presented is null) return null;
        try
        {
            using var leaf = X509CertificateLoader.LoadCertificate(presented.GetRawCertData());
            var now = clock.GetTrustedUtcNow();
            if (now.Offset != TimeSpan.Zero || leaf.NotBefore.ToUniversalTime() > now.UtcDateTime ||
                leaf.NotAfter.ToUniversalTime() <= now.UtcDateTime || !StrongKey(leaf) || !ClientLeaf(leaf) ||
                ServiceOf(leaf) is not { } service)
                return null;
            using var ca = X509CertificateLoader.LoadCertificate(authority);
            using var chain = new X509Chain { ChainPolicy = Policy(ca, now) };
            if (!chain.Build(leaf) || chain.ChainElements.Count != 2 ||
                !chain.ChainElements[1].Certificate.RawData.AsSpan().SequenceEqual(authority))
                return null;
            return new(service, ServiceCertificatePin.FromCertificate(leaf));
        }
        catch
        {
            return null;
        }
    }

    /// <summary>The same offline custody for the platform's own handshake chain: installation CA only, no downloads.</summary>
    public X509ChainPolicy HandshakePolicy()
    {
        DateTimeOffset now;
        try { now = clock.GetTrustedUtcNow(); }
        catch { now = DateTimeOffset.UnixEpoch; }
        return Policy(handshakeAuthority, now);
    }

    private static X509ChainPolicy Policy(X509Certificate2 ca, DateTimeOffset now)
    {
        var policy = new X509ChainPolicy
        {
            TrustMode = X509ChainTrustMode.CustomRootTrust,
            RevocationMode = X509RevocationMode.NoCheck,
            DisableCertificateDownloads = true,
            VerificationTime = now.UtcDateTime
        };
        policy.CustomTrustStore.Add(ca);
        policy.ApplicationPolicy.Add(new Oid(ClientAuth));
        return policy;
    }

    private static bool ClientLeaf(X509Certificate2 leaf) =>
        leaf.Extensions.OfType<X509BasicConstraintsExtension>().SingleOrDefault() is not { CertificateAuthority: true } &&
        leaf.Extensions.OfType<X509EnhancedKeyUsageExtension>().SingleOrDefault() is { } usage &&
        usage.EnhancedKeyUsages.Cast<Oid>().Any(oid => oid.Value == ClientAuth);

    private static bool StrongKey(X509Certificate2 leaf)
    {
        switch (leaf.PublicKey.Oid.Value)
        {
            case EcPublicKey:
                if (leaf.PublicKey.EncodedParameters?.RawData is not { Length: > 0 } parameters) return false;
                var reader = new AsnReader(parameters, AsnEncodingRules.DER);
                var curve = reader.ReadObjectIdentifier();
                return !reader.HasData && curve is P256 or P384;
            case RsaPublicKey:
                using (var rsa = leaf.GetRSAPublicKey()) return rsa is not null && rsa.KeySize >= 3072;
            default:
                return false;
        }
    }

    private Guid? ServiceOf(X509Certificate2 leaf)
    {
        var extensions = leaf.Extensions.Cast<X509Extension>().Where(e => e.Oid?.Value == SubjectAlternativeName).ToArray();
        if (extensions.Length != 1) return null;
        var outer = new AsnReader(extensions[0].RawData, AsnEncodingRules.DER);
        var names = outer.ReadSequence();
        outer.ThrowIfNotEmpty();
        var uri = new Asn1Tag(TagClass.ContextSpecific, 6);
        if (!names.HasData || names.PeekTag() != uri) return null;
        var text = names.ReadCharacterString(UniversalTagNumber.IA5String, uri);
        if (names.HasData) return null;
        var prefix = "urn:kordra:installation:" + installationId.ToString("D") + ":service:";
        return text.StartsWith(prefix, StringComparison.Ordinal) &&
            ReleaseRequestParser.GuidValue(text[prefix.Length..], out var service) ? service : null;
    }

    public void Dispose() => handshakeAuthority.Dispose();
}
