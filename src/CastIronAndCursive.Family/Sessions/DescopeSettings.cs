namespace CastIronAndCursive.Family;

internal sealed record DescopeSettings(bool Preview, string? Issuer = null, Uri? PublicOrigin = null)
{
    public bool Enabled => Issuer is not null;
    public string? SessionIssuer => Issuer ?? (Preview ? FamilyModule.SampleIssuer : null);

    public static DescopeSettings Read(IConfiguration config, bool preview, bool development)
    {
        var section = config.GetSection("Authentication:Descope");
        if (!section.GetValue<bool>("Enabled"))
        {
            if (preview)
                return new(true);
            throw new InvalidOperationException("Enable Authentication:Descope for family access.");
        }

        if (config["Family:OwnerName"]?.Trim() is { } name && (name.Length > 100 || name.Any(char.IsControl)))
            throw new InvalidOperationException("Family:OwnerName must be a display name of up to 100 characters.");

        var issuer = section["Issuer"]?.TrimEnd('/');
        if (!Uri.TryCreate(issuer, UriKind.Absolute, out var uri) ||
            uri.UserInfo.Length > 0 || uri.Query.Length > 0 || uri.Fragment.Length > 0 ||
            !(uri.Scheme == "https" && uri.Host.EndsWith(".descope.com", StringComparison.OrdinalIgnoreCase)
                && uri.IsDefaultPort && uri.Segments.Length == 2 && uri.AbsolutePath.Length > 1
                || development && uri.Scheme == "http" && uri.IsLoopback) ||
            string.IsNullOrWhiteSpace(section["ClientId"]) || string.IsNullOrWhiteSpace(section["ClientSecret"]))
            throw new InvalidOperationException("Descope requires a project Issuer, ClientId and ClientSecret.");

        var value = section["PublicOrigin"];
        if (development && string.IsNullOrWhiteSpace(value))
            return new(preview, issuer);
        if (!Uri.TryCreate(value, UriKind.Absolute, out var origin) || origin.Scheme != Uri.UriSchemeHttps ||
            origin.IsLoopback || origin.UserInfo.Length > 0 ||
            !string.Equals(value.TrimEnd('/'), origin.GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Authentication:Descope:PublicOrigin requires a public HTTPS origin.");
        return new(preview, issuer, origin);
    }
}
