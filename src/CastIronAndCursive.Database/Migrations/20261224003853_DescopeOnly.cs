using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CastIronAndCursive.Database.Migrations;

/// <inheritdoc />
public partial class _20261224003853_DescopeOnly : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_members_google_subject",
            table: "members");

        migrationBuilder.DropCheckConstraint(
            name: "members_descope_identity_check",
            table: "members");

        migrationBuilder.DropCheckConstraint(
            name: "members_google_subject_check",
            table: "members");

        migrationBuilder.DropCheckConstraint(
            name: "members_linked_invite_check",
            table: "members");

        migrationBuilder.DropCheckConstraint(
            name: "members_organizer_identity_check",
            table: "members");

        migrationBuilder.DropColumn(
            name: "google_subject",
            table: "members");

        migrationBuilder.AddCheckConstraint(
            name: "members_descope_identity_check",
            table: "members",
            sql: "(descope_subject IS NULL) = (descope_issuer IS NULL) AND (descope_subject IS NULL OR (btrim(descope_subject) <> '' AND btrim(descope_issuer) <> '' AND invite_hash IS NULL AND removal_id IS NULL))");

        migrationBuilder.AddCheckConstraint(
            name: "members_organizer_identity_check",
            table: "members",
            sql: "role = 'contributor' OR descope_subject IS NOT NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "members_descope_identity_check",
            table: "members");

        migrationBuilder.DropCheckConstraint(
            name: "members_organizer_identity_check",
            table: "members");

        migrationBuilder.AddColumn<string>(
            name: "google_subject",
            table: "members",
            type: "text",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_members_google_subject",
            table: "members",
            column: "google_subject",
            unique: true);

        migrationBuilder.AddCheckConstraint(
            name: "members_descope_identity_check",
            table: "members",
            sql: "(descope_subject IS NULL) = (descope_issuer IS NULL) AND (descope_subject IS NULL OR (google_subject IS NULL AND invite_hash IS NULL AND removal_id IS NULL))");

        migrationBuilder.AddCheckConstraint(
            name: "members_google_subject_check",
            table: "members",
            sql: "btrim(google_subject) <> ''");

        migrationBuilder.AddCheckConstraint(
            name: "members_linked_invite_check",
            table: "members",
            sql: "google_subject IS NULL OR invite_hash IS NULL");

        migrationBuilder.AddCheckConstraint(
            name: "members_organizer_identity_check",
            table: "members",
            sql: "role = 'contributor' OR google_subject IS NOT NULL OR descope_subject IS NOT NULL");
    }
}
