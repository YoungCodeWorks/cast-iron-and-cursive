using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace CastIronAndCursive.Family;

public static class FamilySessionKeys
{
    public static void AddFamilySessionKeys<TContext>(this IHostApplicationBuilder builder, bool preview)
        where TContext : DbContext, IDataProtectionKeyContext
    {
        var environment = builder.Environment;
        var protection = builder.Services.AddDataProtection()
            .SetApplicationName(preview ? "CastIronAndCursive.Preview" : $"CastIronAndCursive.Family.{environment.EnvironmentName}");
        var settings = builder.Configuration.GetSection("SessionKeys");
        if (preview || (environment.IsDevelopment() && string.IsNullOrWhiteSpace(settings["Certificate"])))
            return;

        builder.Logging.AddFilter("Microsoft.AspNetCore.DataProtection", LogLevel.Warning);
        var current = LoadCertificate(settings, "Certificate");
        protection.PersistKeysToDbContext<TContext>().ProtectKeysWithCertificate(current);
        if (!string.IsNullOrWhiteSpace(settings["PreviousCertificate"]))
            protection.UnprotectKeysWithAnyCertificate(current, LoadCertificate(settings, "PreviousCertificate"));
    }

    private static X509Certificate2 LoadCertificate(IConfigurationSection settings, string name)
    {
        try
        {
            var bytes = Convert.FromBase64String(settings[name] ?? "");
            try
            {
                // macOS requires a keychain for private keys. The default creates a temporary one.
                var flags = OperatingSystem.IsMacOS()
                    ? X509KeyStorageFlags.DefaultKeySet
                    : X509KeyStorageFlags.EphemeralKeySet;
                var certificate = X509CertificateLoader.LoadPkcs12(bytes, null, flags);
                using var key = certificate.GetRSAPrivateKey();
                if (key is not null)
                    return certificate;

                certificate.Dispose();
            }
            finally
            {
                CryptographicOperations.ZeroMemory(bytes);
            }
        }
        catch (Exception error) when (error is FormatException or CryptographicException)
        {
            // Configuration errors must never include the supplied secret.
        }
        throw new InvalidOperationException($"SessionKeys:{name} requires a base64 PFX with an RSA private key.");
    }
}
