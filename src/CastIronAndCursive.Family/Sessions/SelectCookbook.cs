using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace CastIronAndCursive.Family;

public sealed record CookbookMembership(Guid MemberId, Guid FamilyId, string Name,
    [property: AllowedValues("owner", "organizer", "contributor")] string Role);

internal static class SelectCookbook
{
    private sealed record SelectCookbookRequest(Guid MemberId);

    public static void Map(RouteGroupBuilder api) =>
        api.MapPost("/me/cookbook", SelectAsync)
            .WithName("SelectCookbook")
            .WithSummary("Switch to another active membership linked to this signed-in Descope identity.")
            .Produces(204).Produces(400).Produces(401).Produces(403).Produces(404).Produces(415);

    public static Task<CookbookMembership[]> ListAsync(DbContext db, string issuer, string subject, CancellationToken token) =>
        (from m in DescopeMemberships.Active(db, issuer, subject)
         join f in db.Set<FamilyRow>() on m.FamilyId equals f.Id
         orderby m.Role == "contributor", f.Name, m.Id
         select new CookbookMembership(m.Id, m.FamilyId, f.Name, m.Role)).ToArrayAsync(token);

    private static async Task<IResult> SelectAsync(SelectCookbookRequest request, HttpContext context, DbContext db,
        CurrentMember current, DescopeSettings settings, CancellationToken token)
    {
        if (settings.Issuer is not { } issuer)
            return Results.NotFound();
        var session = await current.ReadSessionAsync(context, token);
        if (session is null)
            return Results.Unauthorized();
        if (session.DescopeSubject is not { } subject)
            return Results.StatusCode(StatusCodes.Status403Forbidden);

        var membership = await DescopeMemberships.Active(db, issuer, subject)
            .Where(m => m.Id == request.MemberId)
            .Select(m => new { m.Id, m.FamilyId, m.SessionVersion }).SingleOrDefaultAsync(token);
        if (membership is null)
            return Results.NotFound();
        await CurrentMember.SignInAsync(context, membership.Id, membership.FamilyId, membership.SessionVersion,
            null, subject, issuer);
        return Results.NoContent();
    }
}
