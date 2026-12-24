using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using CastIronAndCursive.Database;
using CastIronAndCursive.Family;
using Microsoft.AspNetCore.Builder;
using Xunit;

public class SessionKeyTests
{
    internal static string CreateCertificate()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=Cookbook test", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var now = DateTimeOffset.UtcNow;
        using var certificate = request.CreateSelfSigned(now.AddDays(-1), now.AddDays(1));
        return Convert.ToBase64String(certificate.Export(X509ContentType.Pfx));
    }

    [Theory]
    [InlineData("")]
    [InlineData("bm90LWEtcGZ4")]
    [InlineData("invalid-pfx")]
    public void HostedApiRequiresPrivateKeyMaterial(string value)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.Configuration["SessionKeys:Certificate"] = value;
        var error = Assert.Throws<InvalidOperationException>(() => builder.AddFamilySessionKeys<CookbookDbContext>(false));
        Assert.Contains("SessionKeys:Certificate", error.Message);
        Assert.DoesNotContain("invalid-pfx", error.Message);
    }
}
