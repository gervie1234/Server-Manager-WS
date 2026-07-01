using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AspStudio.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddAlertReadState : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsRead",
                table: "AlertRecords",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_AlertRecords_IsRead",
                table: "AlertRecords",
                column: "IsRead");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AlertRecords_IsRead",
                table: "AlertRecords");

            migrationBuilder.DropColumn(
                name: "IsRead",
                table: "AlertRecords");
        }
    }
}
