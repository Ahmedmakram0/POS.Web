using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace POS.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class DocumentSequencesAndAccountRowVersion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "FinancialAccounts",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.CreateTable(
                name: "DocumentSequences",
                columns: table => new
                {
                    Key = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    NextValue = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentSequences", x => x.Key);
                });

            // Seed the per-day counters from existing invoice numbers so numbering continues
            // after the last issued number instead of restarting at 1. NextValue holds the
            // highest already-issued sequence; the next call increments and returns it + 1.
            migrationBuilder.Sql(@"
INSERT INTO [DocumentSequences] ([Key], [NextValue])
SELECT LEFT([InvoiceNumber], 10), MAX(CAST(RIGHT([InvoiceNumber], 4) AS INT))
FROM (
    SELECT [InvoiceNumber] FROM [Sales]
    WHERE [InvoiceNumber] LIKE 'S-[0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9]-[0-9][0-9][0-9][0-9]'
    UNION ALL
    SELECT [InvoiceNumber] FROM [PurchaseInvoices]
    WHERE [InvoiceNumber] LIKE 'P-[0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9]-[0-9][0-9][0-9][0-9]'
) AS [Invoices]
GROUP BY LEFT([InvoiceNumber], 10);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DocumentSequences");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "FinancialAccounts");
        }
    }
}
