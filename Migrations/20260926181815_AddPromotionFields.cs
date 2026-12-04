using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ClothingStore.Migrations
{
    /// <inheritdoc />
    public partial class AddPromotionFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PromotionButtonText",
                table: "DashboardSettings",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PromotionImageUrl",
                table: "DashboardSettings",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PromotionLinkUrl",
                table: "DashboardSettings",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PromotionText",
                table: "DashboardSettings",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PromotionTitle",
                table: "DashboardSettings",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PromotionButtonText",
                table: "DashboardSettings");

            migrationBuilder.DropColumn(
                name: "PromotionImageUrl",
                table: "DashboardSettings");

            migrationBuilder.DropColumn(
                name: "PromotionLinkUrl",
                table: "DashboardSettings");

            migrationBuilder.DropColumn(
                name: "PromotionText",
                table: "DashboardSettings");

            migrationBuilder.DropColumn(
                name: "PromotionTitle",
                table: "DashboardSettings");
        }
    }
}
