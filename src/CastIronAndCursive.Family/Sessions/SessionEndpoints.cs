using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

namespace CastIronAndCursive.Family;

public sealed record EmailConfirmation(Guid Id, string Email);
public sealed record SessionResponse(Member? Member, string? FamilyName, bool Preview,
    bool DescopeEnabled = false, EmailConfirmation? PendingEmail = null, CookbookMembership[]? Cookbooks = null)
{
    // Older independently deployed clients require this field.
    public bool GoogleEnabled => false;
}

internal static class SessionEndpoints
{
    public static void Map(RouteGroupBuilder api, bool preview)
    {
        api.MapGet("/me", async (HttpContext context, CurrentMember current, DbContext db, DescopeSettings descope, CancellationToken token) =>
        {
            var session = await current.ReadSessionAsync(context, token);
            var pending = await DescopeSignIn.PendingAsync(context, session, descope);
            var cookbooks = session?.DescopeSubject is { } subject && descope.Issuer is { } issuer
                ? await SelectCookbook.ListAsync(db, issuer, subject, token) : null;
            return TypedResults.Ok(new SessionResponse(session?.Member, session?.FamilyName, preview,
                descope.Enabled, pending?.Confirmation, cookbooks));
        }).WithName("GetSession");

        api.MapPost("/logout", async (HttpContext context, DescopeSettings descope) =>
        {
            if (descope.Enabled)
                await DescopeSignIn.ClearAsync(context);
            await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return TypedResults.NoContent();
        }).WithName("SignOut").Produces(403);
    }
}
