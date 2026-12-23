using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CastIronAndCursive.Database.Migrations;

/// <inheritdoc />
public partial class _20261223184036_ContributorAccess : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "invitation_cancelled",
            table: "members",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<Guid>(
            name: "removal_id",
            table: "members",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "members_removed_check",
            table: "members",
            sql: "removal_id IS NULL OR (role = 'contributor' AND invite_hash IS NULL)");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "members_removed_check",
            table: "members");

        migrationBuilder.DropColumn(
            name: "invitation_cancelled",
            table: "members");

        migrationBuilder.DropColumn(
            name: "removal_id",
            table: "members");
    }
}
