using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace CastIronAndCursive.Family;

public sealed record EmailConfirmation(Guid Id, string Email);
public sealed record SessionResponse(Member? Member, string? FamilyName, bool GoogleEnabled, bool Preview,
    bool DescopeEnabled = false, EmailConfirmation? PendingEmail = null);

internal static class SessionEndpoints
{
    public static void Map(RouteGroupBuilder api, bool googleEnabled, bool preview)
    {
        api.MapGet("/me", async (HttpContext context, CurrentMember current, DescopeSettings descope, CancellationToken token) =>
        {
            var session = await current.ReadSessionAsync(context, token);
            var pending = await DescopeSignIn.PendingAsync(context, session, descope);
            return TypedResults.Ok(new SessionResponse(session?.Member, session?.FamilyName, googleEnabled, preview,
                descope.Enabled, pending?.Confirmation));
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
