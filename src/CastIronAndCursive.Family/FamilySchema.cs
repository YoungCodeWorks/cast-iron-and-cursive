using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CastIronAndCursive.Family;

internal sealed class FamilyRow
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
}

internal sealed class MemberRow
{
    public Guid Id { get; set; }
    public Guid FamilyId { get; set; }
    public required string Name { get; set; }
    public required string Role { get; set; }
    public string? GoogleSubject { get; set; }
    public string? DescopeIssuer { get; set; }
    public string? DescopeSubject { get; set; }
    public Guid SessionVersion { get; set; }
    public Guid? RemovalId { get; set; }
    public bool InvitationCancelled { get; set; }
    public byte[]? InviteHash { get; set; }
    public DateTimeOffset? InviteExpiresAt { get; set; }
}

public static class FamilySchema
{
    public static void Configure(ModelBuilder model)
    {
        var families = model.Entity<FamilyRow>();
        families.ToTable("families", table => table.HasCheckConstraint("families_name_check", "btrim(name) <> ''"));
        families.Property(f => f.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
        families.Property(f => f.Name).HasColumnName("name");

        var members = model.Entity<MemberRow>();
        members.ToTable("members", table =>
        {
            table.HasCheckConstraint("members_name_check", "btrim(name) <> ''");
            table.HasCheckConstraint("members_role_check", "role IN ('owner', 'organizer', 'contributor')");
            table.HasCheckConstraint("members_google_subject_check", "btrim(google_subject) <> ''");
            table.HasCheckConstraint("members_organizer_identity_check",
                "role = 'contributor' OR google_subject IS NOT NULL OR descope_subject IS NOT NULL");
            table.HasCheckConstraint("members_invite_expiration_check", "(invite_hash IS NULL) = (invite_expires_at IS NULL)");
            table.HasCheckConstraint("members_linked_invite_check", "google_subject IS NULL OR invite_hash IS NULL");
            table.HasCheckConstraint("members_removed_check", "removal_id IS NULL OR (role = 'contributor' AND invite_hash IS NULL)");
            table.HasCheckConstraint("members_descope_identity_check",
                "(descope_subject IS NULL) = (descope_issuer IS NULL) AND (descope_subject IS NULL OR " +
                "(google_subject IS NULL AND invite_hash IS NULL AND removal_id IS NULL))");
        });
        members.Property(m => m.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
        members.Property(m => m.FamilyId).HasColumnName("family_id");
        members.Property(m => m.Name).HasColumnName("name");
        members.Property(m => m.Role).HasColumnName("role");
        members.Property(m => m.GoogleSubject).HasColumnName("google_subject");
        members.Property(m => m.DescopeIssuer).HasColumnName("descope_issuer");
        members.Property(m => m.DescopeSubject).HasColumnName("descope_subject");
        members.HasIndex(m => new { m.DescopeIssuer, m.DescopeSubject, m.FamilyId }).IsUnique();
        members.Property(m => m.SessionVersion).HasColumnName("session_version").HasDefaultValueSql("gen_random_uuid()");
        members.Property(m => m.RemovalId).HasColumnName("removal_id");
        members.Property(m => m.InvitationCancelled).HasColumnName("invitation_cancelled").HasDefaultValue(false);
        members.Property(m => m.InviteHash).HasColumnName("invite_hash");
        members.Property(m => m.InviteExpiresAt).HasColumnName("invite_expires_at");
        members.HasAlternateKey(m => new { m.FamilyId, m.Id });
        members.HasIndex(m => m.GoogleSubject).IsUnique();
        members.HasIndex(m => m.InviteHash).IsUnique();
        members.HasOne<FamilyRow>().WithMany().HasForeignKey(m => m.FamilyId)
            .OnDelete(DeleteBehavior.NoAction);
    }

    public static void ConfigureMemberReference<TEntity>(
        EntityTypeBuilder<TEntity> entity, Expression<Func<TEntity, object?>> foreignKey)
        where TEntity : class =>
        entity.HasOne<MemberRow>().WithMany().HasForeignKey(foreignKey)
            .HasPrincipalKey(member => new { member.FamilyId, member.Id })
            .OnDelete(DeleteBehavior.NoAction);
}
