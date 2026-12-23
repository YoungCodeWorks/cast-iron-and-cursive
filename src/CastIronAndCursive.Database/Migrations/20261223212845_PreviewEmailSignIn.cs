using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CastIronAndCursive.Database.Migrations;

/// <inheritdoc />
public partial class _20261223212845_PreviewEmailSignIn : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "descope_issuer",
            table: "members",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "descope_subject",
            table: "members",
            type: "text",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_members_descope_issuer_descope_subject",
            table: "members",
            columns: new[] { "descope_issuer", "descope_subject" },
            unique: true);

        migrationBuilder.AddCheckConstraint(
            name: "members_descope_identity_check",
            table: "members",
            sql: "(descope_subject IS NULL) = (descope_issuer IS NULL) AND (descope_subject IS NULL OR (role = 'contributor' AND google_subject IS NULL AND invite_hash IS NULL AND removal_id IS NULL))");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_members_descope_issuer_descope_subject",
            table: "members");

        migrationBuilder.DropCheckConstraint(
            name: "members_descope_identity_check",
            table: "members");

        migrationBuilder.DropColumn(
            name: "descope_issuer",
            table: "members");

        migrationBuilder.DropColumn(
            name: "descope_subject",
            table: "members");
    }
}
