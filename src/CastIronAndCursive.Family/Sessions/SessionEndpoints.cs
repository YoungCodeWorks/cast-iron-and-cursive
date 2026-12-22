using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace CastIronAndCursive.Family;

public sealed record SessionResponse(Member? Member, string? FamilyName, bool GoogleEnabled, bool Preview);

internal static class SessionEndpoints
{
    public static void Map(RouteGroupBuilder api, bool googleEnabled, bool preview)
    {
        api.MapGet("/me", async (HttpContext context, CurrentMember current, CancellationToken token) =>
        {
            var session = await current.ReadSessionAsync(context, token);
            return TypedResults.Ok(new SessionResponse(session?.Member, session?.FamilyName, googleEnabled, preview));
        }).WithName("GetSession");

        api.MapPost("/logout", async (HttpContext context) =>
        {
            await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return TypedResults.NoContent();
        }).WithName("SignOut").Produces(403);
    }
}
