using CastIronAndCursive.Family;
using Microsoft.EntityFrameworkCore;

namespace CastIronAndCursive.Recipes;

public static class RecipeSchema
{
    public static void Configure(ModelBuilder model)
    {
        var revision = model.Entity<RecipeRevision>();
        revision.ToTable("recipe_revisions", table =>
        {
            table.HasCheckConstraint("recipe_revisions_version_check", "version > 0");
            table.HasCheckConstraint("recipe_revisions_status_check",
                "status IN ('draft', 'pending', 'approved', 'returned', 'archived')");
            table.HasCheckConstraint("recipe_revisions_return_reason_check",
                "status <> 'returned' OR (reason IS NOT NULL AND btrim(reason) <> '')");
        });

        revision.Property(r => r.FamilyId).HasColumnName("family_id");
        revision.Property(r => r.RecipeId).HasColumnName("recipe_id");
        revision.Property(r => r.Version).HasColumnName("version");
        revision.Property(r => r.SubmitterId).HasColumnName("submitter_id");
        revision.Property(r => r.ChangedBy).HasColumnName("changed_by");
        revision.Property(r => r.ChangedAt).HasColumnName("changed_at").HasDefaultValueSql("now()");
        revision.Property(r => r.Status).HasColumnName("status");
        revision.Property(r => r.Reason).HasColumnName("reason");
        revision.Property(r => r.Title).HasColumnName("title");
        revision.Property(r => r.Author).HasColumnName("author");
        revision.Property(r => r.Section).HasColumnName("section");
        revision.Property(r => r.Ingredients).HasColumnName("ingredients");
        revision.Property(r => r.Directions).HasColumnName("directions");
        revision.Property(r => r.Yield).HasColumnName("recipe_yield");
        revision.Property(r => r.Temperature).HasColumnName("temperature");
        revision.Property(r => r.Timing).HasColumnName("timing");
        revision.Property(r => r.Story).HasColumnName("story");
        revision.Property(r => r.UploadId).HasColumnName("upload_id");
        revision.Property(r => r.SkippedUploadId).HasColumnName("skipped_upload_id");

        revision.HasKey(r => new { r.FamilyId, r.RecipeId, r.Version });
        FamilySchema.ConfigureMemberReference(revision, r => new { r.FamilyId, r.SubmitterId });
        FamilySchema.ConfigureMemberReference(revision, r => new { r.FamilyId, r.ChangedBy });

        revision.HasIndex(r => new { r.FamilyId, r.RecipeId, r.Version })
            .HasDatabaseName("latest_approved_recipes")
            .IsDescending(false, false, true)
            .HasFilter("status = 'approved'");

        var photo = model.Entity<RevisionPhoto>();
        photo.ToTable("revision_photos", table =>
        {
            table.HasCheckConstraint("photo_kind", "kind IN ('card', 'dish', 'family')");
            table.HasCheckConstraint("photo_position", "position BETWEEN 0 AND 11");
        });
        photo.Property(p => p.FamilyId).HasColumnName("family_id");
        photo.Property(p => p.RecipeId).HasColumnName("recipe_id");
        photo.Property(p => p.Version).HasColumnName("version");
        photo.Property(p => p.PhotoId).HasColumnName("photo_id");
        photo.Property(p => p.Position).HasColumnName("position");
        photo.Property(p => p.Kind).HasColumnName("kind");
        photo.Property(p => p.Caption).HasColumnName("caption").HasMaxLength(300);
        photo.HasKey(p => new { p.FamilyId, p.RecipeId, p.Version, p.PhotoId });
        photo.HasIndex(p => new { p.FamilyId, p.RecipeId, p.Version, p.Position }).IsUnique();
        revision.HasMany(r => r.Photos).WithOne().HasForeignKey(p => new { p.FamilyId, p.RecipeId, p.Version });
    }
}

internal sealed class RecipeRevision
{
    public Guid FamilyId { get; set; }
    public Guid RecipeId { get; set; }
    public int Version { get; set; }
    public Guid SubmitterId { get; set; }
    public Guid ChangedBy { get; set; }
    public DateTimeOffset ChangedAt { get; set; }
    public required string Status { get; set; }
    public string? Reason { get; set; }
    public required string Title { get; set; }
    public required string Author { get; set; }
    public required string Section { get; set; }
    public required string Ingredients { get; set; }
    public required string Directions { get; set; }
    public required string Yield { get; set; }
    public required string Temperature { get; set; }
    public required string Timing { get; set; }
    public required string Story { get; set; }
    public Guid? UploadId { get; set; }
    public Guid? SkippedUploadId { get; set; }
    public List<RevisionPhoto> Photos { get; set; } = [];
}

internal sealed class RevisionPhoto
{
    public Guid FamilyId { get; set; }
    public Guid RecipeId { get; set; }
    public int Version { get; set; }
    public Guid PhotoId { get; set; }
    public int Position { get; set; }
    public required string Kind { get; set; }
    public required string Caption { get; set; }
}
