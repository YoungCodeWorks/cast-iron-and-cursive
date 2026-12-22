namespace CastIronAndCursive.Family;

internal static class Organizer
{
    public static async ValueTask<object?> RequireAsync(EndpointFilterInvocationContext invocation, EndpointFilterDelegate next)
    {
        var context = invocation.HttpContext;
        var current = context.RequestServices.GetRequiredService<ICurrentMember>();
        var member = await current.GetAsync(context, context.RequestAborted);
        if (member is null)
            return Results.Unauthorized();
        if (!member.CanReview)
            return Results.StatusCode(StatusCodes.Status403Forbidden);

        context.Items[typeof(Member)] = member;
        return await next(invocation);
    }

    public static Guid FamilyId(HttpContext context) => ((Member)context.Items[typeof(Member)]!).FamilyId;
}
