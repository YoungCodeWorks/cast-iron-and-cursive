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
        builder.Configuration["SessionKeys:ActiveCertificate"] = "A";
        builder.Configuration["SessionKeys:CertificateA"] = value;
        var error = Assert.Throws<InvalidOperationException>(() => builder.AddFamilySessionKeys<CookbookDbContext>(false));
        Assert.Contains("SessionKeys:Certificate", error.Message);
        Assert.DoesNotContain("invalid-pfx", error.Message);
    }

    [Theory]
    [InlineData("ActiveCertificate", "a")]
    [InlineData("ActiveCertificate", "B")]
    [InlineData("ActiveCertificate", "")]
    [InlineData("Certificate", "legacy")]
    [InlineData("PreviousCertificate", "")]
    [InlineData("CertificateB", "invalid-pfx")]
    [InlineData("CertificateB", "")]
    public void RejectsAmbiguousOrIncompleteSlotsEvenInDevelopment(string setting, string value)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        builder.Configuration["SessionKeys:ActiveCertificate"] = "A";
        builder.Configuration["SessionKeys:CertificateA"] = CreateCertificate();
        builder.Configuration[$"SessionKeys:{setting}"] = value;
        var error = Assert.Throws<InvalidOperationException>(() => builder.AddFamilySessionKeys<CookbookDbContext>(false));
        Assert.DoesNotContain("invalid-pfx", error.ToString());
    }

    [Fact]
    public void RailwayMarkerMustMatchTheSelectedSlot()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.Configuration["SessionKeys:ActiveCertificate"] = "A";
        builder.Configuration["SessionKeys:CertificateA"] = CreateCertificate();
        builder.Configuration["SESSION_ACTIVE_B"] = "true";
        Assert.Throws<InvalidOperationException>(() => builder.AddFamilySessionKeys<CookbookDbContext>(false));
        builder.Configuration["SESSION_ACTIVE_A"] = "true";
        Assert.Throws<InvalidOperationException>(() => builder.AddFamilySessionKeys<CookbookDbContext>(false));
        builder.Configuration["SESSION_ACTIVE_B"] = null;
        builder.AddFamilySessionKeys<CookbookDbContext>(false);
    }

    [Fact]
    public void RejectsDuplicateCertificates()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration["SessionKeys:ActiveCertificate"] = "B";
        builder.Configuration["SessionKeys:CertificateA"] = builder.Configuration["SessionKeys:CertificateB"] = CreateCertificate();
        Assert.Throws<InvalidOperationException>(() => builder.AddFamilySessionKeys<CookbookDbContext>(false));
    }
}
