using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

namespace CastIronAndCursive.Family;

internal sealed record Session(Member Member, string FamilyName, Guid Version);

internal sealed class CurrentMember(DbContext db, DescopeSettings descope) : ICurrentMember
{
    private const string Cookies = CookieAuthenticationDefaults.AuthenticationScheme;

    public async Task<Member?> GetAsync(HttpContext context, CancellationToken token) =>
        (await ReadSessionAsync(context, token))?.Member;

    public async Task<Session?> ReadSessionAsync(HttpContext context, CancellationToken token)
    {
        var user = (await context.AuthenticateAsync(Cookies)).Principal;
        if (!Guid.TryParse(user?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ||
            !Guid.TryParse(user.FindFirstValue("family"), out var familyId) ||
            !Guid.TryParse(user.FindFirstValue("version"), out var version))
            return null;

        var subject = user.FindFirstValue("google");
        var descopeId = user.FindFirstValue("descope");
        if (descopeId is not null && !descope.Enabled)
            return null;
        var issuer = descopeId is null ? null : descope.Issuer;
        return await (from m in db.Set<MemberRow>()
                      join f in db.Set<FamilyRow>() on m.FamilyId equals f.Id
                      where m.Id == id && m.FamilyId == familyId && m.SessionVersion == version && m.RemovalId == null
                          && m.GoogleSubject == subject && (m.GoogleSubject != null || m.Role == "contributor")
                          && m.DescopeSubject == descopeId && m.DescopeIssuer == issuer
                      select new Session(new Member(m.Id, m.FamilyId, m.Name, m.Role, m.GoogleSubject != null || m.DescopeSubject != null),
                          f.Name, m.SessionVersion))
            .SingleOrDefaultAsync(token);
    }

    public static Task SignInAsync(HttpContext context, Guid id, Guid familyId, Guid version, string? subject,
        string? descopeSubject = null)
    {
        var identity = new ClaimsIdentity(Cookies);
        identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, id.ToString()));
        identity.AddClaim(new Claim("family", familyId.ToString()));
        identity.AddClaim(new Claim("version", version.ToString()));
        if (subject is not null)
            identity.AddClaim(new Claim("google", subject));
        if (descopeSubject is not null)
            identity.AddClaim(new Claim("descope", descopeSubject));

        return context.SignInAsync(Cookies, new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = true });
    }
}
