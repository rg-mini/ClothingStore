using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ClothingStore.Migrations
{
    /// <inheritdoc />
    public partial class AddProductAttributeMasters : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "FabricId",
                table: "Products",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "FitId",
                table: "Products",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PatternId",
                table: "Products",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "StyleId",
                table: "Products",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "FabricMasters",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FabricMasters", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "FitMasters",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FitMasters", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PatternMasters",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PatternMasters", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "StyleMasters",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StyleMasters", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Products_FabricId",
                table: "Products",
                column: "FabricId");

            migrationBuilder.CreateIndex(
                name: "IX_Products_FitId",
                table: "Products",
                column: "FitId");

            migrationBuilder.CreateIndex(
                name: "IX_Products_PatternId",
                table: "Products",
                column: "PatternId");

            migrationBuilder.CreateIndex(
                name: "IX_Products_StyleId",
                table: "Products",
                column: "StyleId");

            migrationBuilder.CreateIndex(
                name: "IX_FabricMasters_Name",
                table: "FabricMasters",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FitMasters_Name",
                table: "FitMasters",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PatternMasters_Name",
                table: "PatternMasters",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StyleMasters_Name",
                table: "StyleMasters",
                column: "Name",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Products_FabricMasters_FabricId",
                table: "Products",
                column: "FabricId",
                principalTable: "FabricMasters",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Products_FitMasters_FitId",
                table: "Products",
                column: "FitId",
                principalTable: "FitMasters",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Products_PatternMasters_PatternId",
                table: "Products",
                column: "PatternId",
                principalTable: "PatternMasters",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Products_StyleMasters_StyleId",
                table: "Products",
                column: "StyleId",
                principalTable: "StyleMasters",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Products_FabricMasters_FabricId",
                table: "Products");

            migrationBuilder.DropForeignKey(
                name: "FK_Products_FitMasters_FitId",
                table: "Products");

            migrationBuilder.DropForeignKey(
                name: "FK_Products_PatternMasters_PatternId",
                table: "Products");

            migrationBuilder.DropForeignKey(
                name: "FK_Products_StyleMasters_StyleId",
                table: "Products");

            migrationBuilder.DropTable(
                name: "FabricMasters");

            migrationBuilder.DropTable(
                name: "FitMasters");

            migrationBuilder.DropTable(
                name: "PatternMasters");

            migrationBuilder.DropTable(
                name: "StyleMasters");

            migrationBuilder.DropIndex(
                name: "IX_Products_FabricId",
                table: "Products");

            migrationBuilder.DropIndex(
                name: "IX_Products_FitId",
                table: "Products");

            migrationBuilder.DropIndex(
                name: "IX_Products_PatternId",
                table: "Products");

            migrationBuilder.DropIndex(
                name: "IX_Products_StyleId",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "FabricId",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "FitId",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "PatternId",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "StyleId",
                table: "Products");
        }
    }
}
