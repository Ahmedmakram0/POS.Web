using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace POS.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPrintingLayoutsAndAudit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AutoPrintReceipt",
                table: "ReceiptSettings",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.CreateTable(
                name: "PaperLayouts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    DocumentType = table.Column<int>(type: "int", nullable: false),
                    WidthMm = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                    HeightMm = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: true),
                    MarginTopMm = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                    MarginBottomMm = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                    MarginLeftMm = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                    MarginRightMm = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                    IsDefault = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaperLayouts", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SalePrintLogs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SaleId = table.Column<int>(type: "int", nullable: false),
                    PrintedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    PrintedByName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    IsReprint = table.Column<bool>(type: "bit", nullable: false),
                    PrintedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalePrintLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SalePrintLogs_Sales_SaleId",
                        column: x => x.SaleId,
                        principalTable: "Sales",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PaperLayouts_DocumentType_IsDefault",
                table: "PaperLayouts",
                columns: new[] { "DocumentType", "IsDefault" });

            migrationBuilder.CreateIndex(
                name: "IX_SalePrintLogs_SaleId_PrintedAtUtc",
                table: "SalePrintLogs",
                columns: new[] { "SaleId", "PrintedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PaperLayouts");

            migrationBuilder.DropTable(
                name: "SalePrintLogs");

            migrationBuilder.DropColumn(
                name: "AutoPrintReceipt",
                table: "ReceiptSettings");
        }
    }
}
