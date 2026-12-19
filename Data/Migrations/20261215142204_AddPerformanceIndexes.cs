using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace POS.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPerformanceIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Drop the now-redundant single-column FK indexes only if they exist. Some deployed
            // databases have diverged from the original schema, so these must be idempotent.
            migrationBuilder.Sql(
                "IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_StockMovements_ProductId' AND object_id = OBJECT_ID('StockMovements')) DROP INDEX [IX_StockMovements_ProductId] ON [StockMovements];" +
                "IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_ProductPriceHistories_ProductId' AND object_id = OBJECT_ID('ProductPriceHistories')) DROP INDEX [IX_ProductPriceHistories_ProductId] ON [ProductPriceHistories];" +
                "IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_FinancialTransactions_FinancialAccountId' AND object_id = OBJECT_ID('FinancialTransactions')) DROP INDEX [IX_FinancialTransactions_FinancialAccountId] ON [FinancialTransactions];" +
                "IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_CustomerCreditTransactions_CustomerId' AND object_id = OBJECT_ID('CustomerCreditTransactions')) DROP INDEX [IX_CustomerCreditTransactions_CustomerId] ON [CustomerCreditTransactions];");

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_ProductId_CreatedAt",
                table: "StockMovements",
                columns: new[] { "ProductId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Sales_CreatedAt",
                table: "Sales",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_Sales_Status_CreatedAt",
                table: "Sales",
                columns: new[] { "Status", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_SaleItems_ProductId",
                table: "SaleItems",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseInvoices_CreatedAt",
                table: "PurchaseInvoices",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseInvoices_Status",
                table: "PurchaseInvoices",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_Products_Status",
                table: "Products",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_ProductPriceHistories_ProductId_EffectiveFrom",
                table: "ProductPriceHistories",
                columns: new[] { "ProductId", "EffectiveFrom" });

            migrationBuilder.CreateIndex(
                name: "IX_FinancialTransactions_CreatedAt",
                table: "FinancialTransactions",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_FinancialTransactions_FinancialAccountId_CreatedAt",
                table: "FinancialTransactions",
                columns: new[] { "FinancialAccountId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerCreditTransactions_CustomerId_CreatedAt",
                table: "CustomerCreditTransactions",
                columns: new[] { "CustomerId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_CreatedAt",
                table: "AuditLogs",
                column: "CreatedAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_StockMovements_ProductId_CreatedAt",
                table: "StockMovements");

            migrationBuilder.DropIndex(
                name: "IX_Sales_CreatedAt",
                table: "Sales");

            migrationBuilder.DropIndex(
                name: "IX_Sales_Status_CreatedAt",
                table: "Sales");

            migrationBuilder.DropIndex(
                name: "IX_SaleItems_ProductId",
                table: "SaleItems");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseInvoices_CreatedAt",
                table: "PurchaseInvoices");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseInvoices_Status",
                table: "PurchaseInvoices");

            migrationBuilder.DropIndex(
                name: "IX_Products_Status",
                table: "Products");

            migrationBuilder.DropIndex(
                name: "IX_ProductPriceHistories_ProductId_EffectiveFrom",
                table: "ProductPriceHistories");

            migrationBuilder.DropIndex(
                name: "IX_FinancialTransactions_CreatedAt",
                table: "FinancialTransactions");

            migrationBuilder.DropIndex(
                name: "IX_FinancialTransactions_FinancialAccountId_CreatedAt",
                table: "FinancialTransactions");

            migrationBuilder.DropIndex(
                name: "IX_CustomerCreditTransactions_CustomerId_CreatedAt",
                table: "CustomerCreditTransactions");

            migrationBuilder.DropIndex(
                name: "IX_AuditLogs_CreatedAt",
                table: "AuditLogs");

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_ProductId",
                table: "StockMovements",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductPriceHistories_ProductId",
                table: "ProductPriceHistories",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_FinancialTransactions_FinancialAccountId",
                table: "FinancialTransactions",
                column: "FinancialAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerCreditTransactions_CustomerId",
                table: "CustomerCreditTransactions",
                column: "CustomerId");
        }
    }
}
