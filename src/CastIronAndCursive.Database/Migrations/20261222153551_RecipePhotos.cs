using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CastIronAndCursive.Database.Migrations;

/// <inheritdoc />
public partial class _20261222153551_RecipePhotos : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "skipped_upload_id",
            table: "recipe_revisions",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "upload_id",
            table: "recipe_revisions",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "revision_photos",
            columns: table => new
            {
                family_id = table.Column<Guid>(type: "uuid", nullable: false),
                recipe_id = table.Column<Guid>(type: "uuid", nullable: false),
                version = table.Column<int>(type: "integer", nullable: false),
                photo_id = table.Column<Guid>(type: "uuid", nullable: false),
                position = table.Column<int>(type: "integer", nullable: false),
                kind = table.Column<string>(type: "text", nullable: false),
                caption = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_revision_photos", x => new { x.family_id, x.recipe_id, x.version, x.photo_id });
                table.CheckConstraint("photo_kind", "kind IN ('card', 'dish', 'family')");
                table.CheckConstraint("photo_position", "position BETWEEN 0 AND 11");
                table.ForeignKey(
                    name: "FK_revision_photos_recipe_revisions_family_id_recipe_id_version",
                    columns: x => new { x.family_id, x.recipe_id, x.version },
                    principalTable: "recipe_revisions",
                    principalColumns: new[] { "family_id", "recipe_id", "version" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_revision_photos_family_id_recipe_id_version_position",
            table: "revision_photos",
            columns: new[] { "family_id", "recipe_id", "version", "position" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "revision_photos");

        migrationBuilder.DropColumn(
            name: "skipped_upload_id",
            table: "recipe_revisions");

        migrationBuilder.DropColumn(
            name: "upload_id",
            table: "recipe_revisions");
    }
}
