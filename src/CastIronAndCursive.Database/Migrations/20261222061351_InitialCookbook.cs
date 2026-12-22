using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CastIronAndCursive.Database.Migrations;

/// <inheritdoc />
public partial class _20261222061351_InitialCookbook : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "families",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                name = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_families", x => x.id);
                table.CheckConstraint("families_name_check", "btrim(name) <> ''");
            });

        migrationBuilder.CreateTable(
            name: "members",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                family_id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "text", nullable: false),
                role = table.Column<string>(type: "text", nullable: false),
                google_subject = table.Column<string>(type: "text", nullable: true),
                session_version = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                invite_hash = table.Column<byte[]>(type: "bytea", nullable: true),
                invite_expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_members", x => x.id);
                table.UniqueConstraint("AK_members_family_id_id", x => new { x.family_id, x.id });
                table.CheckConstraint("members_google_subject_check", "btrim(google_subject) <> ''");
                table.CheckConstraint("members_invite_expiration_check", "(invite_hash IS NULL) = (invite_expires_at IS NULL)");
                table.CheckConstraint("members_linked_invite_check", "google_subject IS NULL OR invite_hash IS NULL");
                table.CheckConstraint("members_name_check", "btrim(name) <> ''");
                table.CheckConstraint("members_organizer_identity_check", "role = 'contributor' OR google_subject IS NOT NULL");
                table.CheckConstraint("members_role_check", "role IN ('owner', 'organizer', 'contributor')");
                table.ForeignKey(
                    name: "FK_members_families_family_id",
                    column: x => x.family_id,
                    principalTable: "families",
                    principalColumn: "id");
            });

        migrationBuilder.CreateTable(
            name: "recipe_revisions",
            columns: table => new
            {
                family_id = table.Column<Guid>(type: "uuid", nullable: false),
                recipe_id = table.Column<Guid>(type: "uuid", nullable: false),
                version = table.Column<int>(type: "integer", nullable: false),
                submitter_id = table.Column<Guid>(type: "uuid", nullable: false),
                changed_by = table.Column<Guid>(type: "uuid", nullable: false),
                changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                status = table.Column<string>(type: "text", nullable: false),
                reason = table.Column<string>(type: "text", nullable: true),
                title = table.Column<string>(type: "text", nullable: false),
                author = table.Column<string>(type: "text", nullable: false),
                section = table.Column<string>(type: "text", nullable: false),
                ingredients = table.Column<string>(type: "text", nullable: false),
                directions = table.Column<string>(type: "text", nullable: false),
                recipe_yield = table.Column<string>(type: "text", nullable: false),
                temperature = table.Column<string>(type: "text", nullable: false),
                timing = table.Column<string>(type: "text", nullable: false),
                story = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_recipe_revisions", x => new { x.family_id, x.recipe_id, x.version });
                table.CheckConstraint("recipe_revisions_return_reason_check", "status <> 'returned' OR (reason IS NOT NULL AND btrim(reason) <> '')");
                table.CheckConstraint("recipe_revisions_status_check", "status IN ('draft', 'pending', 'approved', 'returned', 'archived')");
                table.CheckConstraint("recipe_revisions_version_check", "version > 0");
                table.ForeignKey(
                    name: "FK_recipe_revisions_members_family_id_changed_by",
                    columns: x => new { x.family_id, x.changed_by },
                    principalTable: "members",
                    principalColumns: new[] { "family_id", "id" });
                table.ForeignKey(
                    name: "FK_recipe_revisions_members_family_id_submitter_id",
                    columns: x => new { x.family_id, x.submitter_id },
                    principalTable: "members",
                    principalColumns: new[] { "family_id", "id" });
            });

        migrationBuilder.CreateIndex(
            name: "IX_members_google_subject",
            table: "members",
            column: "google_subject",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_members_invite_hash",
            table: "members",
            column: "invite_hash",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_recipe_revisions_family_id_changed_by",
            table: "recipe_revisions",
            columns: new[] { "family_id", "changed_by" });

        migrationBuilder.CreateIndex(
            name: "IX_recipe_revisions_family_id_submitter_id",
            table: "recipe_revisions",
            columns: new[] { "family_id", "submitter_id" });

        migrationBuilder.CreateIndex(
            name: "latest_approved_recipes",
            table: "recipe_revisions",
            columns: new[] { "family_id", "recipe_id", "version" },
            descending: new[] { false, false, true },
            filter: "status = 'approved'");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "recipe_revisions");

        migrationBuilder.DropTable(
            name: "members");

        migrationBuilder.DropTable(
            name: "families");
    }
}
