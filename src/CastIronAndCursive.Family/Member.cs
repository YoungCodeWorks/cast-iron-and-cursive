using System.ComponentModel.DataAnnotations;

namespace CastIronAndCursive.Family;

public interface ICurrentMember
{
    Task<Member?> GetAsync(HttpContext context, CancellationToken token);
}

public sealed record Member(Guid Id, Guid FamilyId, string Name,
    [property: AllowedValues("owner", "organizer", "contributor")] string Role, bool Linked)
{
    public bool CanReview => Role is "owner" or "organizer";
}
