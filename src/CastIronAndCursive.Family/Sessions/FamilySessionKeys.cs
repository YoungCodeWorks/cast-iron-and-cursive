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
        if (preview || (environment.IsDevelopment() && !settings.Exists()))
            return;

        if (settings.GetChildren().Any(child => child.Key is not ("CertificateA" or "CertificateB" or "ActiveCertificate")))
            throw new InvalidOperationException("Remove legacy or unexpected SessionKeys settings after checking the key ring.");

        var active = settings["ActiveCertificate"] switch
        {
            "A" => "CertificateA",
            "B" => "CertificateB",
            _ => throw new InvalidOperationException("SessionKeys:ActiveCertificate must be A or B.")
        };
        var inactive = active == "CertificateA" ? "CertificateB" : "CertificateA";
        // The maintenance job sees variable names only. Never serve with a conflicting selection.
        var selected = builder.Configuration[$"SESSION_ACTIVE_{settings["ActiveCertificate"]}"];
        var otherMarker = builder.Configuration[active == "CertificateA" ? "SESSION_ACTIVE_B" : "SESSION_ACTIVE_A"];
        if (otherMarker is not null || selected is not (null or "true"))
            throw new InvalidOperationException("Railway session marker and active certificate disagree.");

        builder.Logging.AddFilter("Microsoft.AspNetCore.DataProtection", LogLevel.Warning);
        var current = LoadCertificate(settings, active);
        protection.PersistKeysToDbContext<TContext>().ProtectKeysWithCertificate(current);
        if (settings.GetSection(inactive).Exists())
        {
            var other = LoadCertificate(settings, inactive);
            if (current.Equals(other))
                throw new InvalidOperationException("SessionKeys slots must contain distinct certificates.");
            protection.UnprotectKeysWithAnyCertificate(current, other);
        }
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
