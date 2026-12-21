using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace POS.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddTagCategories : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TagCategories",
                columns: table => new
                {
                    TagId = table.Column<int>(type: "int", nullable: false),
                    CategoryId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TagCategories", x => new { x.TagId, x.CategoryId });
                    table.ForeignKey(
                        name: "FK_TagCategories_Categories_CategoryId",
                        column: x => x.CategoryId,
                        principalTable: "Categories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TagCategories_Tags_TagId",
                        column: x => x.TagId,
                        principalTable: "Tags",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            // Preserve the existing single category per tag before dropping Tags.CategoryId.
            migrationBuilder.Sql("""
                INSERT INTO "TagCategories" ("TagId", "CategoryId")
                SELECT "Id", "CategoryId" FROM "Tags" WHERE "CategoryId" > 0;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_TagCategories_CategoryId",
                table: "TagCategories",
                column: "CategoryId");

            migrationBuilder.DropForeignKey(
                name: "FK_Tags_Categories_CategoryId",
                table: "Tags");

            migrationBuilder.DropIndex(
                name: "IX_Tags_CategoryId",
                table: "Tags");

            migrationBuilder.DropColumn(
                name: "CategoryId",
                table: "Tags");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CategoryId",
                table: "Tags",
                type: "int",
                nullable: false,
                defaultValue: 0);

            // Restore one category per tag (the lowest category id) from the join table.
            migrationBuilder.Sql("""
                UPDATE "Tags"
                SET "CategoryId" = (
                    SELECT MIN(tc."CategoryId") FROM "TagCategories" AS tc WHERE tc."TagId" = "Tags"."Id")
                WHERE EXISTS (
                    SELECT 1 FROM "TagCategories" AS tc WHERE tc."TagId" = "Tags"."Id");
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Tags_CategoryId",
                table: "Tags",
                column: "CategoryId");

            migrationBuilder.AddForeignKey(
                name: "FK_Tags_Categories_CategoryId",
                table: "Tags",
                column: "CategoryId",
                principalTable: "Categories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.DropTable(
                name: "TagCategories");
        }
    }
}
