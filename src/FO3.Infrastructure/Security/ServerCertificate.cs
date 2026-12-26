using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace FO3.Infrastructure.Security;

/// <summary>
/// The TLS certificate of https://APSEODESK172, one PEM file with the certificate and its key.
/// Self-signed: the game accepts it without it being in a trust store.
/// </summary>
public static class ServerCertificate
{
    public const string HostName = "APSEODESK172"; // built into fifazf.exe

    /// <summary>The certificate in <paramref name="path"/>; a new one is made there when the file is missing.</summary>
    public static X509Certificate2 LoadOrCreate(string path, DateTimeOffset now)
    {
        if (!File.Exists(path))
            Create(path, now);
        // Re-imported through PKCS#12: SChannel on Windows cannot use the ephemeral key a PEM load gives.
        using var ephemeral = X509Certificate2.CreateFromPemFile(path, path);
        return X509CertificateLoader.LoadPkcs12(ephemeral.Export(X509ContentType.Pkcs12), null);
    }

    private static void Create(string path, DateTimeOffset now)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest($"CN={HostName}", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName(HostName);
        request.CertificateExtensions.Add(names.Build());
        using var certificate = request.CreateSelfSigned(now.AddDays(-1), now.AddYears(10));

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows())
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite; // it holds the private key
        using var file = new StreamWriter(path, options);
        file.WriteLine(certificate.ExportCertificatePem());
        file.WriteLine(key.ExportPkcs8PrivateKeyPem());
    }
}
