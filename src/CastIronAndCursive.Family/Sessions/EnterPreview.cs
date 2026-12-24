using Microsoft.EntityFrameworkCore;

namespace CastIronAndCursive.Family;

internal static class EnterPreview
{
    public static void Map(RouteGroupBuilder api) =>
        api.MapPost("/preview/{role}", EnterPreviewAsync)
            .WithName("EnterPreview")
            .Produces(204).Produces(403).Produces(404);

    private static async Task<IResult> EnterPreviewAsync(
        string role, HttpContext context, DbContext db, CancellationToken token)
    {
        if (role is not ("organizer" or "contributor"))
            return Results.NotFound();

        var member = await db.Set<MemberRow>()
            .Where(m => m.Role == role && m.DescopeIssuer == FamilyModule.SampleIssuer && m.DescopeSubject == role && m.RemovalId == null)
            .Select(m => new { m.Id, m.FamilyId, m.SessionVersion })
            .SingleOrDefaultAsync(token);
        if (member is null)
            return Results.NotFound();

        await CurrentMember.SignInAsync(context, member.Id, member.FamilyId, member.SessionVersion, role, FamilyModule.SampleIssuer);
        return Results.NoContent();
    }
}
