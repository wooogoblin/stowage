using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Stowage.Service.Storage.Migrations
{
    /// <inheritdoc />
    public partial class TrackPlacementCleanupAndTorrentPresence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PlannedCleanup",
                table: "Placements",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PlannedCollisionPolicy",
                table: "Placements",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "TorrentPresent",
                table: "Placements",
                type: "INTEGER",
                nullable: false,
                defaultValue: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PlannedCleanup",
                table: "Placements");

            migrationBuilder.DropColumn(
                name: "PlannedCollisionPolicy",
                table: "Placements");

            migrationBuilder.DropColumn(
                name: "TorrentPresent",
                table: "Placements");
        }
    }
}
