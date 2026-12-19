/*
    Full rollback script: returns a SQL Server database that was migrated by
    newer application versions back to the schema expected by commit 4b1f097
    (which only contains InitialCreate).

    Reverts all migrations applied after InitialCreate:
      20260826092907_MakeCustomerPhoneUniqueRequired
      20260831093040_AddUserPermissions
      20260831100716_AddPrintTemplateSettings
      20260901091049_AddCustomLabelSize
      20260903105430_MultiBranchStockReturnsAndBusinessDay
      20261215123953_AddPurchaseItemSellingPrice
      20261215142204_AddPerformanceIndexes
      20261216115259_AddProductLabels
      20261216124737_ProductMultipleCategories
      20261216125759_AddBarcodeSettings
      20261216130433_AddBarcodeOrientation
      20261217090145_UpdateBarcodeLabelSize38x25
      20261217093152_AddBarcodeLabelLayoutOptions

    IMPORTANT:
      - Take a backup/export of the data stored in the dropped columns/tables
        before running this script. This script drops newer-version data.
      - Products.CategoryId is reconstructed from ProductCategories before that
        table is dropped (the two versions use different category models).
      - Safe to run more than once (guarded by existence checks).
*/

SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRANSACTION;

/* -------------------------------------------------------------------------
   0. Drop default constraints on all columns that are dropped or redefined
   ------------------------------------------------------------------------- */
DECLARE @columnsWithDefaults TABLE (TableName sysname NOT NULL, ColumnName sysname NOT NULL);

INSERT INTO @columnsWithDefaults (TableName, ColumnName) VALUES
    (N'AspNetUsers', N'StoreId'),
    (N'AspNetUsers', N'Permissions'),
    (N'Customers', N'Phone'),
    (N'Products', N'LabelId'),
    (N'PurchaseInvoices', N'StoreId'),
    (N'PurchaseInvoices', N'VoidReason'),
    (N'PurchaseInvoices', N'VoidedAt'),
    (N'PurchaseInvoices', N'VoidedByUserId'),
    (N'PurchaseItems', N'SellingPrice'),
    (N'ReceiptSettings', N'ShowCashier'),
    (N'ReceiptSettings', N'ShowCustomer'),
    (N'ReceiptSettings', N'ShowFooterMessage'),
    (N'ReceiptSettings', N'ShowLogo'),
    (N'ReceiptSettings', N'ShowPaymentBreakdown'),
    (N'ReceiptSettings', N'ShowStoreAddress'),
    (N'ReceiptSettings', N'ShowStorePhone'),
    (N'ReceiptSettings', N'ShowTaxInfo'),
    (N'Returns', N'RestockItems'),
    (N'Returns', N'ReturnNumber'),
    (N'Returns', N'StoreId'),
    (N'SaleItems', N'QuantityReturned'),
    (N'Sales', N'RefundedAmount'),
    (N'Sales', N'StoreId'),
    (N'StockMovements', N'StoreId');

DECLARE @dropDefaultsSql NVARCHAR(MAX) = N'';

SELECT @dropDefaultsSql +=
    N'ALTER TABLE [dbo].' + QUOTENAME(t.name) + N' DROP CONSTRAINT ' + QUOTENAME(dc.name) + N';' + CHAR(10)
FROM sys.default_constraints dc
INNER JOIN sys.tables t ON t.object_id = dc.parent_object_id
INNER JOIN sys.columns c ON c.object_id = dc.parent_object_id AND c.column_id = dc.parent_column_id
INNER JOIN @columnsWithDefaults d ON d.TableName = t.name AND d.ColumnName = c.name;

IF @dropDefaultsSql <> N''
    EXEC sp_executesql @dropDefaultsSql;

/* -------------------------------------------------------------------------
   1. Drop foreign keys that reference dropped columns/tables
   ------------------------------------------------------------------------- */
IF OBJECT_ID(N'dbo.FK_AspNetUsers_Stores_StoreId', N'F') IS NOT NULL
    ALTER TABLE [dbo].[AspNetUsers] DROP CONSTRAINT [FK_AspNetUsers_Stores_StoreId];

IF OBJECT_ID(N'dbo.FK_Products_ProductLabels_LabelId', N'F') IS NOT NULL
    ALTER TABLE [dbo].[Products] DROP CONSTRAINT [FK_Products_ProductLabels_LabelId];

IF OBJECT_ID(N'dbo.FK_PurchaseInvoices_Stores_StoreId', N'F') IS NOT NULL
    ALTER TABLE [dbo].[PurchaseInvoices] DROP CONSTRAINT [FK_PurchaseInvoices_Stores_StoreId];

IF OBJECT_ID(N'dbo.FK_Returns_Stores_StoreId', N'F') IS NOT NULL
    ALTER TABLE [dbo].[Returns] DROP CONSTRAINT [FK_Returns_Stores_StoreId];

IF OBJECT_ID(N'dbo.FK_Sales_Stores_StoreId', N'F') IS NOT NULL
    ALTER TABLE [dbo].[Sales] DROP CONSTRAINT [FK_Sales_Stores_StoreId];

IF OBJECT_ID(N'dbo.FK_StockMovements_Stores_StoreId', N'F') IS NOT NULL
    ALTER TABLE [dbo].[StockMovements] DROP CONSTRAINT [FK_StockMovements_Stores_StoreId];

/* -------------------------------------------------------------------------
   2. Drop indexes added by AddPerformanceIndexes and newer migrations
   ------------------------------------------------------------------------- */

-- AspNetUsers
IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AspNetUsers_StoreId' AND object_id = OBJECT_ID(N'dbo.AspNetUsers'))
    DROP INDEX [IX_AspNetUsers_StoreId] ON [dbo].[AspNetUsers];

-- AuditLogs
IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AuditLogs_CreatedAt' AND object_id = OBJECT_ID(N'dbo.AuditLogs'))
    DROP INDEX [IX_AuditLogs_CreatedAt] ON [dbo].[AuditLogs];

-- CustomerCreditTransactions
IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_CustomerCreditTransactions_CustomerId_CreatedAt' AND object_id = OBJECT_ID(N'dbo.CustomerCreditTransactions'))
    DROP INDEX [IX_CustomerCreditTransactions_CustomerId_CreatedAt] ON [dbo].[CustomerCreditTransactions];

-- Customers (unique phone -> plain index is recreated below)
IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Customers_Phone' AND object_id = OBJECT_ID(N'dbo.Customers'))
    DROP INDEX [IX_Customers_Phone] ON [dbo].[Customers];

-- FinancialTransactions
IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_FinancialTransactions_CreatedAt' AND object_id = OBJECT_ID(N'dbo.FinancialTransactions'))
    DROP INDEX [IX_FinancialTransactions_CreatedAt] ON [dbo].[FinancialTransactions];

IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_FinancialTransactions_FinancialAccountId_CreatedAt' AND object_id = OBJECT_ID(N'dbo.FinancialTransactions'))
    DROP INDEX [IX_FinancialTransactions_FinancialAccountId_CreatedAt] ON [dbo].[FinancialTransactions];

-- ProductPriceHistories
IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ProductPriceHistories_ProductId_EffectiveFrom' AND object_id = OBJECT_ID(N'dbo.ProductPriceHistories'))
    DROP INDEX [IX_ProductPriceHistories_ProductId_EffectiveFrom] ON [dbo].[ProductPriceHistories];

-- Products
IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Products_LabelId' AND object_id = OBJECT_ID(N'dbo.Products'))
    DROP INDEX [IX_Products_LabelId] ON [dbo].[Products];

IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Products_Status' AND object_id = OBJECT_ID(N'dbo.Products'))
    DROP INDEX [IX_Products_Status] ON [dbo].[Products];

-- PurchaseInvoices
IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_PurchaseInvoices_CreatedAt' AND object_id = OBJECT_ID(N'dbo.PurchaseInvoices'))
    DROP INDEX [IX_PurchaseInvoices_CreatedAt] ON [dbo].[PurchaseInvoices];

IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_PurchaseInvoices_Status' AND object_id = OBJECT_ID(N'dbo.PurchaseInvoices'))
    DROP INDEX [IX_PurchaseInvoices_Status] ON [dbo].[PurchaseInvoices];

IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_PurchaseInvoices_StoreId' AND object_id = OBJECT_ID(N'dbo.PurchaseInvoices'))
    DROP INDEX [IX_PurchaseInvoices_StoreId] ON [dbo].[PurchaseInvoices];

-- Returns
IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Returns_ReturnNumber' AND object_id = OBJECT_ID(N'dbo.Returns'))
    DROP INDEX [IX_Returns_ReturnNumber] ON [dbo].[Returns];

IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Returns_StoreId' AND object_id = OBJECT_ID(N'dbo.Returns'))
    DROP INDEX [IX_Returns_StoreId] ON [dbo].[Returns];

-- SaleItems
IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_SaleItems_ProductId' AND object_id = OBJECT_ID(N'dbo.SaleItems'))
    DROP INDEX [IX_SaleItems_ProductId] ON [dbo].[SaleItems];

-- Sales
IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Sales_CreatedAt' AND object_id = OBJECT_ID(N'dbo.Sales'))
    DROP INDEX [IX_Sales_CreatedAt] ON [dbo].[Sales];

IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Sales_Status_CreatedAt' AND object_id = OBJECT_ID(N'dbo.Sales'))
    DROP INDEX [IX_Sales_Status_CreatedAt] ON [dbo].[Sales];

IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Sales_StoreId' AND object_id = OBJECT_ID(N'dbo.Sales'))
    DROP INDEX [IX_Sales_StoreId] ON [dbo].[Sales];

-- StockMovements
IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_StockMovements_ProductId_CreatedAt' AND object_id = OBJECT_ID(N'dbo.StockMovements'))
    DROP INDEX [IX_StockMovements_ProductId_CreatedAt] ON [dbo].[StockMovements];

IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_StockMovements_ProductId_StoreId' AND object_id = OBJECT_ID(N'dbo.StockMovements'))
    DROP INDEX [IX_StockMovements_ProductId_StoreId] ON [dbo].[StockMovements];

IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_StockMovements_StoreId' AND object_id = OBJECT_ID(N'dbo.StockMovements'))
    DROP INDEX [IX_StockMovements_StoreId] ON [dbo].[StockMovements];

/* -------------------------------------------------------------------------
   3. Restore Products.CategoryId from ProductCategories before dropping it
   ------------------------------------------------------------------------- */
IF COL_LENGTH(N'dbo.Products', N'CategoryId') IS NULL
BEGIN
    ALTER TABLE [dbo].[Products] ADD [CategoryId] int NULL;

    EXEC sp_executesql N'
        UPDATE p
        SET p.CategoryId = pc.CategoryId
        FROM [dbo].[Products] p
        INNER JOIN (
            SELECT ProductId, MIN(CategoryId) AS CategoryId
            FROM [dbo].[ProductCategories]
            GROUP BY ProductId
        ) pc ON pc.ProductId = p.Id;

        IF EXISTS (SELECT 1 FROM [dbo].[Products] WHERE [CategoryId] IS NULL)
            THROW 51000, N''Rollback aborted: at least one product has no ProductCategories row, cannot restore Products.CategoryId.'', 1;

        ALTER TABLE [dbo].[Products] ALTER COLUMN [CategoryId] int NOT NULL;';
END

/* -------------------------------------------------------------------------
   4. Restore Customers.Phone to nullable (non-unique index recreated below)
   ------------------------------------------------------------------------- */
IF EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID(N'dbo.Customers') AND name = N'Phone' AND is_nullable = 0
)
    ALTER TABLE [dbo].[Customers] ALTER COLUMN [Phone] nvarchar(450) NULL;

/* -------------------------------------------------------------------------
   5. Drop columns added by newer migrations
   ------------------------------------------------------------------------- */
-- AspNetUsers
IF COL_LENGTH(N'dbo.AspNetUsers', N'StoreId') IS NOT NULL
    ALTER TABLE [dbo].[AspNetUsers] DROP COLUMN [StoreId];
IF COL_LENGTH(N'dbo.AspNetUsers', N'Permissions') IS NOT NULL
    ALTER TABLE [dbo].[AspNetUsers] DROP COLUMN [Permissions];

-- Products
IF COL_LENGTH(N'dbo.Products', N'LabelId') IS NOT NULL
    ALTER TABLE [dbo].[Products] DROP COLUMN [LabelId];

-- PurchaseInvoices
IF COL_LENGTH(N'dbo.PurchaseInvoices', N'StoreId') IS NOT NULL
    ALTER TABLE [dbo].[PurchaseInvoices] DROP COLUMN [StoreId];
IF COL_LENGTH(N'dbo.PurchaseInvoices', N'VoidReason') IS NOT NULL
    ALTER TABLE [dbo].[PurchaseInvoices] DROP COLUMN [VoidReason];
IF COL_LENGTH(N'dbo.PurchaseInvoices', N'VoidedAt') IS NOT NULL
    ALTER TABLE [dbo].[PurchaseInvoices] DROP COLUMN [VoidedAt];
IF COL_LENGTH(N'dbo.PurchaseInvoices', N'VoidedByUserId') IS NOT NULL
    ALTER TABLE [dbo].[PurchaseInvoices] DROP COLUMN [VoidedByUserId];

-- PurchaseItems
IF COL_LENGTH(N'dbo.PurchaseItems', N'SellingPrice') IS NOT NULL
    ALTER TABLE [dbo].[PurchaseItems] DROP COLUMN [SellingPrice];

-- ReceiptSettings
IF COL_LENGTH(N'dbo.ReceiptSettings', N'ShowCashier') IS NOT NULL
    ALTER TABLE [dbo].[ReceiptSettings] DROP COLUMN [ShowCashier];
IF COL_LENGTH(N'dbo.ReceiptSettings', N'ShowCustomer') IS NOT NULL
    ALTER TABLE [dbo].[ReceiptSettings] DROP COLUMN [ShowCustomer];
IF COL_LENGTH(N'dbo.ReceiptSettings', N'ShowFooterMessage') IS NOT NULL
    ALTER TABLE [dbo].[ReceiptSettings] DROP COLUMN [ShowFooterMessage];
IF COL_LENGTH(N'dbo.ReceiptSettings', N'ShowLogo') IS NOT NULL
    ALTER TABLE [dbo].[ReceiptSettings] DROP COLUMN [ShowLogo];
IF COL_LENGTH(N'dbo.ReceiptSettings', N'ShowPaymentBreakdown') IS NOT NULL
    ALTER TABLE [dbo].[ReceiptSettings] DROP COLUMN [ShowPaymentBreakdown];
IF COL_LENGTH(N'dbo.ReceiptSettings', N'ShowStoreAddress') IS NOT NULL
    ALTER TABLE [dbo].[ReceiptSettings] DROP COLUMN [ShowStoreAddress];
IF COL_LENGTH(N'dbo.ReceiptSettings', N'ShowStorePhone') IS NOT NULL
    ALTER TABLE [dbo].[ReceiptSettings] DROP COLUMN [ShowStorePhone];
IF COL_LENGTH(N'dbo.ReceiptSettings', N'ShowTaxInfo') IS NOT NULL
    ALTER TABLE [dbo].[ReceiptSettings] DROP COLUMN [ShowTaxInfo];

-- Returns
IF COL_LENGTH(N'dbo.Returns', N'RestockItems') IS NOT NULL
    ALTER TABLE [dbo].[Returns] DROP COLUMN [RestockItems];
IF COL_LENGTH(N'dbo.Returns', N'ReturnNumber') IS NOT NULL
    ALTER TABLE [dbo].[Returns] DROP COLUMN [ReturnNumber];
IF COL_LENGTH(N'dbo.Returns', N'StoreId') IS NOT NULL
    ALTER TABLE [dbo].[Returns] DROP COLUMN [StoreId];

-- SaleItems
IF COL_LENGTH(N'dbo.SaleItems', N'QuantityReturned') IS NOT NULL
    ALTER TABLE [dbo].[SaleItems] DROP COLUMN [QuantityReturned];

-- Sales
IF COL_LENGTH(N'dbo.Sales', N'RefundedAmount') IS NOT NULL
    ALTER TABLE [dbo].[Sales] DROP COLUMN [RefundedAmount];
IF COL_LENGTH(N'dbo.Sales', N'StoreId') IS NOT NULL
    ALTER TABLE [dbo].[Sales] DROP COLUMN [StoreId];

-- StockMovements
IF COL_LENGTH(N'dbo.StockMovements', N'StoreId') IS NOT NULL
    ALTER TABLE [dbo].[StockMovements] DROP COLUMN [StoreId];

/* -------------------------------------------------------------------------
   6. Drop tables added by newer migrations
   ------------------------------------------------------------------------- */
IF OBJECT_ID(N'dbo.ProductCategories', N'U') IS NOT NULL
    DROP TABLE [dbo].[ProductCategories];
IF OBJECT_ID(N'dbo.ProductStocks', N'U') IS NOT NULL
    DROP TABLE [dbo].[ProductStocks];
IF OBJECT_ID(N'dbo.ProductLabels', N'U') IS NOT NULL
    DROP TABLE [dbo].[ProductLabels];
IF OBJECT_ID(N'dbo.BarcodeSettings', N'U') IS NOT NULL
    DROP TABLE [dbo].[BarcodeSettings];
IF OBJECT_ID(N'dbo.LabelTemplateSettings', N'U') IS NOT NULL
    DROP TABLE [dbo].[LabelTemplateSettings];
IF OBJECT_ID(N'dbo.DocumentCounters', N'U') IS NOT NULL
    DROP TABLE [dbo].[DocumentCounters];
IF OBJECT_ID(N'dbo.PasswordResetRequests', N'U') IS NOT NULL
    DROP TABLE [dbo].[PasswordResetRequests];

/* -------------------------------------------------------------------------
   7. Restore InitialCreate foreign keys and indexes
   ------------------------------------------------------------------------- */
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Products_Categories_CategoryId')
    EXEC sp_executesql N'ALTER TABLE [dbo].[Products] ADD CONSTRAINT [FK_Products_Categories_CategoryId] FOREIGN KEY ([CategoryId]) REFERENCES [dbo].[Categories] ([Id]) ON DELETE NO ACTION;';

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Products_CategoryId' AND object_id = OBJECT_ID(N'dbo.Products'))
    EXEC sp_executesql N'CREATE INDEX [IX_Products_CategoryId] ON [dbo].[Products] ([CategoryId]);';

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Customers_Phone' AND object_id = OBJECT_ID(N'dbo.Customers'))
    CREATE INDEX [IX_Customers_Phone] ON [dbo].[Customers] ([Phone]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_CustomerCreditTransactions_CustomerId' AND object_id = OBJECT_ID(N'dbo.CustomerCreditTransactions'))
    CREATE INDEX [IX_CustomerCreditTransactions_CustomerId] ON [dbo].[CustomerCreditTransactions] ([CustomerId]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_FinancialTransactions_FinancialAccountId' AND object_id = OBJECT_ID(N'dbo.FinancialTransactions'))
    CREATE INDEX [IX_FinancialTransactions_FinancialAccountId] ON [dbo].[FinancialTransactions] ([FinancialAccountId]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ProductPriceHistories_ProductId' AND object_id = OBJECT_ID(N'dbo.ProductPriceHistories'))
    CREATE INDEX [IX_ProductPriceHistories_ProductId] ON [dbo].[ProductPriceHistories] ([ProductId]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_StockMovements_ProductId' AND object_id = OBJECT_ID(N'dbo.StockMovements'))
    CREATE INDEX [IX_StockMovements_ProductId] ON [dbo].[StockMovements] ([ProductId]);

/* -------------------------------------------------------------------------
   8. Remove reverted migrations from EF Core's history table
   ------------------------------------------------------------------------- */
IF OBJECT_ID(N'dbo.__EFMigrationsHistory', N'U') IS NOT NULL
BEGIN
    DELETE FROM [dbo].[__EFMigrationsHistory]
    WHERE [MigrationId] IN (
        N'20260826092907_MakeCustomerPhoneUniqueRequired',
        N'20260831093040_AddUserPermissions',
        N'20260831100716_AddPrintTemplateSettings',
        N'20260901091049_AddCustomLabelSize',
        N'20260903105430_MultiBranchStockReturnsAndBusinessDay',
        N'20261215123953_AddPurchaseItemSellingPrice',
        N'20261215142204_AddPerformanceIndexes',
        N'20261216115259_AddProductLabels',
        N'20261216124737_ProductMultipleCategories',
        N'20261216125759_AddBarcodeSettings',
        N'20261216130433_AddBarcodeOrientation',
        N'20261217090145_UpdateBarcodeLabelSize38x25',
        N'20261217093152_AddBarcodeLabelLayoutOptions'
    );
END

COMMIT TRANSACTION;

/* -------------------------------------------------------------------------
   9. Verification
   ------------------------------------------------------------------------- */
SELECT
    CASE WHEN COL_LENGTH(N'dbo.PurchaseItems', N'SellingPrice') IS NULL
         THEN N'OK: PurchaseItems.SellingPrice removed'
         ELSE N'ERROR: PurchaseItems.SellingPrice still exists' END AS SellingPriceCheck,
    CASE WHEN COL_LENGTH(N'dbo.Products', N'CategoryId') IS NOT NULL
         THEN N'OK: Products.CategoryId restored'
         ELSE N'ERROR: Products.CategoryId missing' END AS CategoryIdCheck,
    CASE WHEN COL_LENGTH(N'dbo.Products', N'LabelId') IS NULL
         THEN N'OK: Products.LabelId removed'
         ELSE N'ERROR: Products.LabelId still exists' END AS LabelIdCheck;

SELECT [MigrationId] AS AppliedMigrations
FROM [dbo].[__EFMigrationsHistory]
ORDER BY [MigrationId];
