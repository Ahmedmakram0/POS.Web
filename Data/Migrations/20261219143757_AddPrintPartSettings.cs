using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace POS.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPrintPartSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PrintPartSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    DocumentType = table.Column<int>(type: "int", nullable: false),
                    PartsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PrintPartSettings", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PrintPartSettings_DocumentType",
                table: "PrintPartSettings",
                column: "DocumentType",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PrintPartSettings");
        }
    }
}
