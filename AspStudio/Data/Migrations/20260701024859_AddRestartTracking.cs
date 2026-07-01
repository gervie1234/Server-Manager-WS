using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AspStudio.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddRestartTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "LastObservedBootUtc",
                table: "MonitoringSettings",
                type: "datetime(6)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LastObservedBootUtc",
                table: "MonitoringSettings");
        }
    }
}
