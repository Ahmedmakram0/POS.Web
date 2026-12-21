using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using POS.Web.Models.Entities;
using POS.Web.Models.Identity;

namespace POS.Web.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
    {
    }

    public DbSet<Category> Categories => Set<Category>();
    public DbSet<ProductCategory> ProductCategories => Set<ProductCategory>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<Store> Stores => Set<Store>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Tag> Tags => Set<Tag>();
    public DbSet<TagCategory> TagCategories => Set<TagCategory>();
    public DbSet<ProductPriceHistory> ProductPriceHistories => Set<ProductPriceHistory>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();

    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<CustomerCreditTransaction> CustomerCreditTransactions => Set<CustomerCreditTransaction>();

    public DbSet<Sale> Sales => Set<Sale>();
    public DbSet<SaleItem> SaleItems => Set<SaleItem>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<DiscountApproval> DiscountApprovals => Set<DiscountApproval>();
    public DbSet<Return> Returns => Set<Return>();
    public DbSet<ReturnItem> ReturnItems => Set<ReturnItem>();

    public DbSet<PurchaseInvoice> PurchaseInvoices => Set<PurchaseInvoice>();
    public DbSet<PurchaseItem> PurchaseItems => Set<PurchaseItem>();
    public DbSet<SupplierPayment> SupplierPayments => Set<SupplierPayment>();

    public DbSet<FinancialAccount> FinancialAccounts => Set<FinancialAccount>();
    public DbSet<FinancialTransaction> FinancialTransactions => Set<FinancialTransaction>();
    public DbSet<BusinessDay> BusinessDays => Set<BusinessDay>();

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<DocumentSequence> DocumentSequences => Set<DocumentSequence>();
    public DbSet<SystemSettings> SystemSettings => Set<SystemSettings>();
    public DbSet<ReceiptSettings> ReceiptSettings => Set<ReceiptSettings>();
    public DbSet<DiscountSettings> DiscountSettings => Set<DiscountSettings>();
    public DbSet<PaperLayout> PaperLayouts => Set<PaperLayout>();
    public DbSet<PrintPartSetting> PrintPartSettings => Set<PrintPartSetting>();
    public DbSet<SalePrintLog> SalePrintLogs => Set<SalePrintLog>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Tag>(e =>
        {
            e.HasIndex(t => t.Name).IsUnique();
            e.Property(t => t.Name).HasMaxLength(200).IsRequired();
        });

        builder.Entity<TagCategory>(e =>
        {
            e.HasKey(tc => new { tc.TagId, tc.CategoryId });
            e.HasIndex(tc => tc.CategoryId);
        });

        builder.Entity<Tag>()
            .HasMany(t => t.Categories)
            .WithMany(c => c.Tags)
            .UsingEntity<TagCategory>(
                r => r.HasOne(tc => tc.Category).WithMany().HasForeignKey(tc => tc.CategoryId).OnDelete(DeleteBehavior.Restrict),
                l => l.HasOne(tc => tc.Tag).WithMany().HasForeignKey(tc => tc.TagId).OnDelete(DeleteBehavior.Cascade));

        builder.Entity<Product>(e =>
        {
            e.HasIndex(p => p.Barcode).IsUnique();
            e.HasIndex(p => p.SKU);
            e.HasIndex(p => p.Name);
            e.HasIndex(p => p.Status);
            e.HasIndex(p => p.TagId);
            e.Property(p => p.CostPrice).HasPrecision(18, 2);
            e.Property(p => p.SellingPrice).HasPrecision(18, 2);
            e.Property(p => p.MinimumSellingPrice).HasPrecision(18, 2);
            e.HasOne(p => p.Tag).WithMany(t => t.Products).HasForeignKey(p => p.TagId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(p => p.Supplier).WithMany(s => s.Products).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(p => p.Store).WithMany(s => s.Products).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<ProductCategory>(e =>
        {
            e.HasKey(pc => new { pc.ProductId, pc.CategoryId });
            e.HasIndex(pc => pc.CategoryId);
        });

        builder.Entity<Product>()
            .HasMany(p => p.Categories)
            .WithMany(c => c.Products)
            .UsingEntity<ProductCategory>(
                r => r.HasOne(pc => pc.Category).WithMany().HasForeignKey(pc => pc.CategoryId).OnDelete(DeleteBehavior.Restrict),
                l => l.HasOne(pc => pc.Product).WithMany().HasForeignKey(pc => pc.ProductId).OnDelete(DeleteBehavior.Cascade));

        builder.Entity<ProductPriceHistory>(e =>
        {
            e.Property(p => p.CostPrice).HasPrecision(18, 2);
            e.Property(p => p.SellingPrice).HasPrecision(18, 2);
            e.Property(p => p.MinimumSellingPrice).HasPrecision(18, 2);
            e.HasOne(p => p.Product).WithMany(p => p.PriceHistory).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(p => new { p.ProductId, p.EffectiveFrom });
        });

        builder.Entity<StockMovement>(e =>
        {
            e.HasIndex(s => new { s.ProductId, s.CreatedAt });
            e.HasOne(s => s.Product).WithMany(p => p.StockMovements).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Sale>(e =>
        {
            e.HasIndex(s => s.InvoiceNumber).IsUnique();
            e.HasIndex(s => s.CreatedAt);
            e.HasIndex(s => new { s.Status, s.CreatedAt });
            e.Property(s => s.SubtotalBeforeDiscount).HasPrecision(18, 2);
            e.Property(s => s.TotalDiscount).HasPrecision(18, 2);
            e.Property(s => s.Total).HasPrecision(18, 2);
            e.Property(s => s.AmountPaid).HasPrecision(18, 2);
            e.Property(s => s.ChangeGiven).HasPrecision(18, 2);
            e.Property(s => s.CreditAmount).HasPrecision(18, 2);
            e.HasOne(s => s.Customer).WithMany(c => c.Sales).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<SaleItem>(e =>
        {
            e.HasIndex(s => s.ProductId);
            e.Property(s => s.OriginalUnitPrice).HasPrecision(18, 2);
            e.Property(s => s.DiscountValue).HasPrecision(18, 2);
            e.Property(s => s.DiscountAmountPerUnit).HasPrecision(18, 2);
            e.Property(s => s.FinalUnitPrice).HasPrecision(18, 2);
            e.Property(s => s.MinimumSellingPriceSnapshot).HasPrecision(18, 2);
            e.Property(s => s.LineTotal).HasPrecision(18, 2);
            e.HasOne(s => s.Sale).WithMany(s => s.Items).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Payment>(e =>
        {
            e.Property(p => p.Amount).HasPrecision(18, 2);
            e.HasOne(p => p.Sale).WithMany(s => s.Payments).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<DiscountApproval>(e =>
        {
            e.Property(d => d.OriginalUnitPrice).HasPrecision(18, 2);
            e.Property(d => d.MinimumSellingPrice).HasPrecision(18, 2);
            e.Property(d => d.RequestedFinalUnitPrice).HasPrecision(18, 2);
            e.Property(d => d.ApprovedFinalUnitPrice).HasPrecision(18, 2);
            e.HasOne(d => d.SaleItem).WithMany().OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Return>(e =>
        {
            e.Property(r => r.TotalRefundAmount).HasPrecision(18, 2);
            e.HasOne(r => r.Sale).WithMany().OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<ReturnItem>(e =>
        {
            e.Property(r => r.RefundUnitPrice).HasPrecision(18, 2);
            e.Property(r => r.RefundAmount).HasPrecision(18, 2);
            e.HasOne(r => r.Return).WithMany(r => r.Items).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(r => r.SaleItem).WithMany().OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Customer>(e =>
        {
            e.HasIndex(c => c.Phone);
        });

        builder.Entity<CustomerCreditTransaction>(e =>
        {
            e.HasIndex(c => new { c.CustomerId, c.CreatedAt });
            e.Property(c => c.Amount).HasPrecision(18, 2);
            e.Property(c => c.BalanceAfter).HasPrecision(18, 2);
            e.HasOne(c => c.Customer).WithMany(c => c.CreditTransactions).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(c => c.Sale).WithMany().OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<PurchaseInvoice>(e =>
        {
            e.HasIndex(p => p.InvoiceNumber).IsUnique();
            e.HasIndex(p => p.CreatedAt);
            e.HasIndex(p => p.Status);
            e.Property(p => p.Total).HasPrecision(18, 2);
            e.Property(p => p.AmountPaid).HasPrecision(18, 2);
            e.Property(p => p.OutstandingAmount).HasPrecision(18, 2);
            e.HasOne(p => p.Supplier).WithMany(s => s.PurchaseInvoices).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<PurchaseItem>(e =>
        {
            e.Property(p => p.UnitCostPrice).HasPrecision(18, 2);
            e.Property(p => p.SellingPrice).HasPrecision(18, 2);
            e.Property(p => p.LineTotal).HasPrecision(18, 2);
            e.HasOne(p => p.PurchaseInvoice).WithMany(p => p.Items).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(p => p.Product).WithMany().OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<SupplierPayment>(e =>
        {
            e.Property(s => s.Amount).HasPrecision(18, 2);
            e.HasOne(s => s.Supplier).WithMany(s => s.Payments).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(s => s.PurchaseInvoice).WithMany(p => p.Payments).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<FinancialAccount>(e =>
        {
            e.Property(f => f.Balance).HasPrecision(18, 2);
            e.Property(f => f.RowVersion).IsRowVersion();
            e.HasIndex(f => f.Type).IsUnique();
        });

        builder.Entity<DocumentSequence>(e =>
        {
            e.HasKey(d => d.Key);
            e.Property(d => d.Key).HasMaxLength(64);
        });

        builder.Entity<FinancialTransaction>(e =>
        {
            e.HasIndex(f => f.CreatedAt);
            e.HasIndex(f => new { f.FinancialAccountId, f.CreatedAt });
            e.Property(f => f.Amount).HasPrecision(18, 2);
            e.HasOne(f => f.FinancialAccount).WithMany(a => a.Transactions).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<AuditLog>(e =>
        {
            e.HasIndex(a => a.CreatedAt);
        });

        builder.Entity<ApplicationUser>(e =>
        {
            e.Property(u => u.MaxDiscountPercent).HasPrecision(5, 2);
        });

        builder.Entity<DiscountSettings>(e =>
        {
            e.Property(d => d.DefaultCashierMaxDiscountPercent).HasPrecision(5, 2);
        });

        builder.Entity<ReceiptSettings>(e =>
        {
            e.Property(r => r.AutoPrintReceipt).HasDefaultValue(true);
        });

        builder.Entity<PaperLayout>(e =>
        {
            e.Property(p => p.Name).HasMaxLength(100).IsRequired();
            e.Property(p => p.Orientation).HasDefaultValue(POS.Web.Models.Enums.PaperOrientation.Portrait);
            e.Property(p => p.WidthMm).HasPrecision(6, 2);
            e.Property(p => p.HeightMm).HasPrecision(6, 2);
            e.Property(p => p.MarginTopMm).HasPrecision(6, 2);
            e.Property(p => p.MarginBottomMm).HasPrecision(6, 2);
            e.Property(p => p.MarginLeftMm).HasPrecision(6, 2);
            e.Property(p => p.MarginRightMm).HasPrecision(6, 2);
            e.HasIndex(p => new { p.DocumentType, p.IsDefault });
        });

        builder.Entity<PrintPartSetting>(e =>
        {
            e.HasIndex(p => p.DocumentType).IsUnique();
            e.Property(p => p.PartsJson).IsRequired();
        });

        builder.Entity<SalePrintLog>(e =>
        {
            e.Property(l => l.PrintedByUserId).HasMaxLength(450).IsRequired();
            e.Property(l => l.PrintedByName).HasMaxLength(200).IsRequired();
            e.HasIndex(l => new { l.SaleId, l.PrintedAtUtc });
            e.HasOne(l => l.Sale).WithMany().HasForeignKey(l => l.SaleId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<BusinessDay>(e =>
        {
            e.HasIndex(b => b.Date).IsUnique();
            e.Property(b => b.OpeningSafeBalance).HasPrecision(18, 2);
            e.Property(b => b.ExpectedSafeBalance).HasPrecision(18, 2);
            e.Property(b => b.ActualSafeBalance).HasPrecision(18, 2);
            e.Property(b => b.Difference).HasPrecision(18, 2);
        });
    }
}
