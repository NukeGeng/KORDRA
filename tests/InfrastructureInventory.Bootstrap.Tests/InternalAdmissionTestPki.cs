using System.Formats.Asn1;
using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using Kordra.Api;
using Kordra.Modules.IdentityAccess.Contracts;

namespace Kordra.InfrastructureInventory.Bootstrap.Tests;

/// <summary>
/// 12.3d (D10) test-only PKI: an in-memory ECDSA P-256 installation CA with short-lived server and worker certificates, plus
/// every defective worker certificate of the negative TLS matrix. Nothing is written to the repository; private files go to a
/// fresh temporary directory with mode 0700/0600 and are deleted with it.
/// </summary>
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
internal sealed class InternalAdmissionTestPki : IDisposable
{
    internal const string ClientAuth = "1.3.6.1.5.5.7.3.2";
    internal const string ServerAuth = "1.3.6.1.5.5.7.3.1";
    private readonly ECDsa caKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    private readonly List<IDisposable> owned = [];
    private readonly DateTimeOffset now = DateTimeOffset.UtcNow;

    internal InternalAdmissionTestPki(Guid? installationId = null)
    {
        InstallationId = installationId ?? Guid.NewGuid();
        Ca = CreateCa("CN=kordra-test-installation-ca", caKey);
        Server = Issue("CN=kordra-test-internal-api", ServerAuth, null, server: true);
        ServiceId = Guid.NewGuid();
        Worker = WorkerFor(ServiceId);
        var tempRoot = OperatingSystem.IsMacOS() ? "/private/tmp" : Path.GetTempPath();
        Directory = System.IO.Directory.CreateDirectory(Path.Combine(tempRoot, "kordra-internal-" + Guid.NewGuid().ToString("N")));
        File.SetUnixFileMode(Directory.FullName, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    internal Guid InstallationId { get; }
    internal Guid ServiceId { get; }
    internal X509Certificate2 Ca { get; }
    internal X509Certificate2 Server { get; }
    internal X509Certificate2 Worker { get; }
    internal DirectoryInfo Directory { get; }
    internal string ServerPin => ServiceCertificatePin.FromCertificate(Server);
    internal string WorkerPin => ServiceCertificatePin.FromCertificate(Worker);

    internal static string Uri(Guid installation, Guid service) => $"urn:kordra:installation:{installation:D}:service:{service:D}";

    internal X509Certificate2 WorkerFor(Guid service) => Issue("CN=kordra-test-worker", ClientAuth, [Uri(InstallationId, service)]);

    /// <summary>Each certificate the validator must refuse, by case name.</summary>
    internal IReadOnlyDictionary<string, X509Certificate2> Defective()
    {
        var other = ECDsa.Create(ECCurve.NamedCurves.nistP256); owned.Add(other);
        var otherCa = CreateCa("CN=kordra-test-other-ca", other);
        var weak = RSA.Create(2048); owned.Add(weak);
        var p521 = ECDsa.Create(ECCurve.NamedCurves.nistP521); owned.Add(p521);
        var self = ECDsa.Create(ECCurve.NamedCurves.nistP256); owned.Add(self);
        var selfRequest = Request("CN=kordra-test-self", self, ClientAuth, [Uri(InstallationId, ServiceId)]);
        return new Dictionary<string, X509Certificate2>(StringComparer.Ordinal)
        {
            ["wrong-ca"] = Issue("CN=w", ClientAuth, [Uri(InstallationId, ServiceId)], authority: (otherCa, other)),
            ["self-signed"] = Keep(selfRequest.CreateSelfSigned(now.AddMinutes(-5), now.AddMinutes(30))),
            ["expired"] = Issue("CN=w", ClientAuth, [Uri(InstallationId, ServiceId)], from: now.AddHours(-2), until: now.AddHours(-1)),
            ["not-yet-valid"] = Issue("CN=w", ClientAuth, [Uri(InstallationId, ServiceId)], from: now.AddHours(1), until: now.AddHours(2)),
            ["missing-eku"] = Issue("CN=w", null, [Uri(InstallationId, ServiceId)]),
            ["server-eku-only"] = Issue("CN=w", ServerAuth, [Uri(InstallationId, ServiceId)]),
            ["missing-san"] = Issue("CN=w", ClientAuth, null),
            ["wrong-san"] = Issue("CN=w", ClientAuth, ["urn:kordra:service:" + ServiceId.ToString("D")]),
            ["uppercase-service"] = Issue("CN=w", ClientAuth, [Uri(InstallationId, ServiceId).ToUpperInvariant()]),
            ["two-uris"] = Issue("CN=w", ClientAuth, [Uri(InstallationId, ServiceId), Uri(InstallationId, Guid.NewGuid())]),
            ["uri-and-dns"] = Issue("CN=w", ClientAuth, [Uri(InstallationId, ServiceId)], dns: "worker.invalid"),
            ["other-installation"] = Issue("CN=w", ClientAuth, [Uri(Guid.NewGuid(), ServiceId)]),
            ["empty-service"] = Issue("CN=w", ClientAuth, [Uri(InstallationId, Guid.Empty)]),
            ["weak-rsa-2048"] = Issue("CN=w", ClientAuth, [Uri(InstallationId, ServiceId)], key: weak),
            ["curve-p521"] = Issue("CN=w", ClientAuth, [Uri(InstallationId, ServiceId)], key: p521),
            ["ca-flag"] = Issue("CN=w", ClientAuth, [Uri(InstallationId, ServiceId)], ca: true),
            ["the-ca-itself"] = Keep(X509CertificateLoader.LoadCertificate(Ca.RawData)),
        };
    }

    internal X509Certificate2 Issue(string subject, string? usage, string[]? uris, bool server = false,
        (X509Certificate2 Certificate, ECDsa Key)? authority = null, DateTimeOffset? from = null, DateTimeOffset? until = null,
        string? dns = null, AsymmetricAlgorithm? key = null, bool ca = false)
    {
        var leafKey = key ?? Keep(ECDsa.Create(ECCurve.NamedCurves.nistP256));
        var request = Request(subject, leafKey, usage, uris, server, dns, ca);
        var (issuer, issuerKey) = authority ?? (Ca, caKey);
        using var signed = request.Create(issuer.SubjectName, X509SignatureGenerator.CreateForECDsa(issuerKey),
            from ?? now.AddMinutes(-5), until ?? now.AddMinutes(30), RandomNumberGenerator.GetBytes(16));
        using var paired = leafKey switch
        {
            ECDsa ec => signed.CopyWithPrivateKey(ec),
            RSA rsa => signed.CopyWithPrivateKey(rsa),
            _ => throw new ArgumentException("Unsupported key.")
        };
        // PKCS#12 re-import so every platform TLS stack (including macOS) can use the key.
        return Keep(X509CertificateLoader.LoadPkcs12(paired.Export(X509ContentType.Pkcs12), null, X509KeyStorageFlags.Exportable));
    }

    /// <summary>A private worker credential file for <see cref="Worker"/> (or another certificate) and the given endpoint.</summary>
    internal string WriteWorkerCredential(Uri endpoint, string? serverPin = null, X509Certificate2? worker = null, Guid? service = null,
        Action<Dictionary<string, object>>? edit = null, string name = "worker.json")
    {
        var certificate = worker ?? Worker;
        var document = new Dictionary<string, object>
        {
            ["schemaVersion"] = 1, ["installationId"] = InstallationId.ToString("D"), ["serviceId"] = (service ?? ServiceId).ToString("D"),
            ["endpoint"] = endpoint.GetLeftPart(UriPartial.Authority), ["serverSpkiSha256"] = serverPin ?? ServerPin,
            ["installationCaPem"] = Ca.ExportCertificatePem(), ["clientCertificatePem"] = certificate.ExportCertificatePem(),
            ["clientPrivateKeyPem"] = PrivateKeyPem(certificate)
        };
        edit?.Invoke(document);
        return WritePrivate(name, JsonSerializer.Serialize(document));
    }

    /// <summary>A private listener manifest for <see cref="Server"/> bound to <paramref name="endpoint"/>.</summary>
    internal string WriteListenerManifest(IPEndPoint endpoint, Action<Dictionary<string, object>>? edit = null, string name = "listener.json")
    {
        var document = new Dictionary<string, object>
        {
            ["schemaVersion"] = 1, ["installationId"] = InstallationId.ToString("D"), ["address"] = endpoint.Address.ToString(),
            ["port"] = endpoint.Port, ["installationCaPem"] = Ca.ExportCertificatePem(),
            ["serverCertificatePem"] = Server.ExportCertificatePem(), ["serverPrivateKeyPem"] = PrivateKeyPem(Server)
        };
        edit?.Invoke(document);
        return WritePrivate(name, JsonSerializer.Serialize(document));
    }

    internal string WritePrivate(string name, string content)
    {
        var path = Path.Combine(Directory.FullName, name);
        File.WriteAllText(path, content);
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        return path;
    }

    internal InternalListenerSettings Settings(IPEndPoint endpoint) =>
        new(endpoint, InstallationId, Keep(X509CertificateLoader.LoadCertificate(Ca.RawData)), Server);

    private static string PrivateKeyPem(X509Certificate2 certificate)
    {
        using var ec = certificate.GetECDsaPrivateKey();
        if (ec is not null) return ec.ExportPkcs8PrivateKeyPem();
        using var rsa = certificate.GetRSAPrivateKey() ?? throw new ArgumentException("No private key.");
        return rsa.ExportPkcs8PrivateKeyPem();
    }

    private X509Certificate2 CreateCa(string subject, ECDsa key)
    {
        var request = new CertificateRequest(subject, key, HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign, true));
        request.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(request.PublicKey, false));
        return Keep(request.CreateSelfSigned(now.AddMinutes(-10), now.AddHours(2)));
    }

    private static CertificateRequest Request(string subject, AsymmetricAlgorithm key, string? usage, string[]? uris,
        bool server = false, string? dns = null, bool ca = false)
    {
        var request = key switch
        {
            ECDsa ec => new CertificateRequest(subject, ec, HashAlgorithmName.SHA256),
            RSA rsa => new CertificateRequest(subject, rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1),
            _ => throw new ArgumentException("Unsupported key.")
        };
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(ca, false, 0, ca));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
        if (usage is not null) request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid(usage)], false));
        if (server)
        {
            var names = new SubjectAlternativeNameBuilder();
            names.AddIpAddress(IPAddress.Loopback);
            request.CertificateExtensions.Add(names.Build());
        }
        else if (uris is not null || dns is not null)
        {
            // Hand-built GeneralNames so the matrix can carry several URIs or mixed entries.
            var writer = new AsnWriter(AsnEncodingRules.DER);
            using (writer.PushSequence())
            {
                foreach (var uri in uris ?? []) writer.WriteCharacterString(UniversalTagNumber.IA5String, uri, new Asn1Tag(TagClass.ContextSpecific, 6));
                if (dns is not null) writer.WriteCharacterString(UniversalTagNumber.IA5String, dns, new Asn1Tag(TagClass.ContextSpecific, 2));
            }
            request.CertificateExtensions.Add(new X509Extension("2.5.29.17", writer.Encode(), false));
        }
        return request;
    }

    private T Keep<T>(T value) where T : IDisposable
    {
        owned.Add(value);
        return value;
    }

    public void Dispose()
    {
        foreach (var item in owned) item.Dispose();
        caKey.Dispose();
        try { Directory.Delete(recursive: true); } catch (IOException) { }
    }
}

/// <summary>Trusted UTC clock for offline listener tests.</summary>
internal sealed class InternalAdmissionUtcClock : IAuthorityClock
{
    public DateTimeOffset GetTrustedUtcNow() => DateTimeOffset.UtcNow;
}
