using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using POS.Web.Data;
using POS.Web.Models.Entities;
using POS.Web.Models.Enums;
using POS.Web.Models.Identity;
using POS.Web.Services.Audit;
using POS.Web.Services.Catalog;
using POS.Web.Services.Common;
using POS.Web.Services.Financial;
using POS.Web.ViewModels;

namespace POS.Web.Services.Sales;

public class SaleService(
    ApplicationDbContext db,
    IInventoryService inventory,
    IFinancialAccountService financial,
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    IAppTime clock,
    IDocumentNumberService documentNumbers,
    IAuditService audit)
    : ISaleService
{
    public async Task<List<Sale>> GetAllAsync(DateTime? fromUtc = null, DateTime? toUtc = null)
    {
        var query = db.Sales.Include(s => s.Customer).AsQueryable();

        if (fromUtc is DateTime from)
        {
            query = query.Where(s => s.CreatedAt >= from);
        }
        if (toUtc is DateTime to)
        {
            query = query.Where(s => s.CreatedAt <= to);
        }

        return await query.OrderByDescending(s => s.CreatedAt).ToListAsync();
    }

    public async Task<List<SaleListItemDto>> GetAllForListAsync(DateTime? fromUtc = null, DateTime? toUtc = null) =>
        await BuildListQuery(fromUtc, toUtc).ToListAsync();

    public Task<PagedResult<SaleListItemDto>> GetPagedForListAsync(
        DateTime? fromUtc = null, DateTime? toUtc = null, int page = 1, int pageSize = Paging.DefaultPageSize) =>
        BuildListQuery(fromUtc, toUtc).ToPagedAsync(page, pageSize);

    private IQueryable<SaleListItemDto> BuildListQuery(DateTime? fromUtc, DateTime? toUtc)
    {
        var query = db.Sales.AsQueryable();

        if (fromUtc is DateTime from)
        {
            query = query.Where(s => s.CreatedAt >= from);
        }
        if (toUtc is DateTime to)
        {
            query = query.Where(s => s.CreatedAt <= to);
        }

        return query
            .OrderByDescending(s => s.CreatedAt)
            .ThenByDescending(s => s.Id)
            .Select(s => new SaleListItemDto(
                s.Id, s.InvoiceNumber, s.CreatedAt, s.Customer != null ? s.Customer.Name : null,
                s.Total, s.Status, s.Items.Any(i => i.MinimumPriceOverridden)));
    }

    public Task<Sale?> GetByIdAsync(int id) =>
        db.Sales
            .Include(s => s.Customer)
            .Include(s => s.Items)
            .Include(s => s.Payments)
            .FirstOrDefaultAsync(s => s.Id == id);

    public async Task<Sale> CreateAsync(CreateSaleRequest request, string cashierUserId)
    {
        if (request.Items.Count == 0)
        {
            throw new InvalidOperationException("A sale must contain at least one item.");
        }
        if (request.Payments.Count == 0)
        {
            throw new InvalidOperationException("A sale must have at least one payment entry.");
        }

        var creditAmount = request.Payments.Where(p => p.Method == PaymentMethod.Credit).Sum(p => p.Amount);
        var nonCreditPaid = request.Payments.Where(p => p.Method != PaymentMethod.Credit).Sum(p => p.Amount);

        if (creditAmount > 0 && request.CustomerId is null)
        {
            throw new InvalidOperationException("A customer is required for a sale that includes a credit payment.");
        }

        var cashier = await userManager.FindByIdAsync(cashierUserId)
            ?? throw new InvalidOperationException("المستخدم الحالي غير موجود.");
        if (cashier.IsSuspended)
        {
            throw new InvalidOperationException("تم إيقاف هذا الحساب. برجاء التواصل مع الإدارة.");
        }

        var discountSettings = await db.DiscountSettings.FirstOrDefaultAsync() ?? new DiscountSettings();
        var cashierMaxDiscountPercent = cashier.MaxDiscountPercent > 0
            ? cashier.MaxDiscountPercent
            : discountSettings.DefaultCashierMaxDiscountPercent;

        var lineItems = new List<SaleItem>();
        var violatingItems = new List<SaleItem>();
        var violations = new List<DiscountViolation>();
        decimal subtotal = 0;
        decimal totalDiscount = 0;

        foreach (var line in request.Items)
        {
            if (line.Quantity <= 0)
            {
                throw new InvalidOperationException("Item quantity must be positive.");
            }

            var product = await db.Products.FirstOrDefaultAsync(p => p.Id == line.ProductId)
                ?? throw new KeyNotFoundException($"Product {line.ProductId} not found.");

            var originalUnitPrice = product.SellingPrice;
            ValidateDiscountInput(line, originalUnitPrice);
            var finalUnitPrice = line.DiscountType switch
            {
                null => originalUnitPrice,
                DiscountType.FixedAmount => originalUnitPrice - line.DiscountValue,
                DiscountType.Percentage => originalUnitPrice * (1 - line.DiscountValue / 100m),
                DiscountType.FinalUnitPrice => line.DiscountValue,
                _ => throw new ArgumentOutOfRangeException(nameof(line)),
            };
            var discountPerUnit = originalUnitPrice - finalUnitPrice;
            var discountPercent = originalUnitPrice > 0
                ? Math.Round(discountPerUnit / originalUnitPrice * 100m, 4)
                : 0m;
            var belowMinimumPrice = finalUnitPrice < product.MinimumSellingPrice;

            var saleItem = new SaleItem
            {
                ProductId = product.Id,
                ProductNameSnapshot = product.Name,
                ProductBarcodeSnapshot = product.Barcode,
                Quantity = line.Quantity,
                OriginalUnitPrice = originalUnitPrice,
                DiscountType = line.DiscountType,
                DiscountValue = line.DiscountValue,
                DiscountAmountPerUnit = discountPerUnit,
                FinalUnitPrice = finalUnitPrice,
                MinimumSellingPriceSnapshot = product.MinimumSellingPrice,
                MinimumPriceOverridden = belowMinimumPrice,
                LineTotal = finalUnitPrice * line.Quantity,
            };
            lineItems.Add(saleItem);

            if (!IsLineAuthorizedFor(cashier, cashierMaxDiscountPercent, belowMinimumPrice, discountPercent))
            {
                var violation = belowMinimumPrice
                    ? new DiscountViolation(
                        product.Id, product.Name, DiscountViolationKinds.BelowMinimumPrice,
                        $"الصنف \"{product.Name}\": السعر النهائي {finalUnitPrice:0.##} أقل من الحد الأدنى {product.MinimumSellingPrice:0.##} ويتطلب موافقة مدير.")
                    : new DiscountViolation(
                        product.Id, product.Name, DiscountViolationKinds.ExceedsMaxDiscount,
                        $"الصنف \"{product.Name}\": نسبة الخصم {discountPercent:0.##}% تتجاوز الحد المسموح ({cashierMaxDiscountPercent:0.##}%) ويتطلب موافقة مدير.");
                violations.Add(violation);
                violatingItems.Add(saleItem);
            }

            subtotal += originalUnitPrice * line.Quantity;
            totalDiscount += discountPerUnit * line.Quantity;
        }

        ApplicationUser? approvingManager = null;
        if (violations.Count > 0)
        {
            if (!discountSettings.RequireManagerApprovalAboveLimit)
            {
                throw new InvalidOperationException(string.Join(" ", violations.Select(v => v.Message)));
            }
            if (request.ManagerApproval is null)
            {
                throw new DiscountApprovalRequiredException(violations);
            }

            approvingManager = await ValidateManagerApprovalAsync(
                request.ManagerApproval, cashierUserId, discountSettings.DefaultCashierMaxDiscountPercent, violatingItems);
        }

        var total = subtotal - totalDiscount;
        var amountDueAfterCredit = total - creditAmount;

        if (nonCreditPaid < amountDueAfterCredit)
        {
            throw new InvalidOperationException("Payments do not cover the sale total.");
        }

        var changeGiven = nonCreditPaid - amountDueAfterCredit;

        using var dbTransaction = await db.Database.BeginTransactionAsync();

        if (creditAmount > 0)
        {
            // Lock the customer row before reading the ledger balance (same transaction).
            await CustomerLedger.LockCustomerAsync(db, request.CustomerId!.Value);
        }

        var invoiceNumber = await documentNumbers.NextAsync("S", clock.LocalDateStamp);

        var sale = new Sale
        {
            InvoiceNumber = invoiceNumber,
            CashierUserId = cashierUserId,
            CustomerId = request.CustomerId,
            SubtotalBeforeDiscount = subtotal,
            TotalDiscount = totalDiscount,
            Total = total,
            AmountPaid = nonCreditPaid,
            ChangeGiven = changeGiven,
            CreditAmount = creditAmount,
        };
        db.Sales.Add(sale);
        await db.SaveChangesAsync();

        foreach (var item in lineItems)
        {
            item.SaleId = sale.Id;
            db.SaleItems.Add(item);
        }
        foreach (var payment in request.Payments)
        {
            db.Payments.Add(new Payment { SaleId = sale.Id, Method = payment.Method, Amount = payment.Amount });
        }
        await db.SaveChangesAsync();

        if (approvingManager is not null)
        {
            var reason = request.ManagerApproval!.Reason!.Trim();
            foreach (var item in violatingItems)
            {
                db.DiscountApprovals.Add(new DiscountApproval
                {
                    SaleItemId = item.Id,
                    RequestedByUserId = cashierUserId,
                    ApprovedByUserId = approvingManager.Id,
                    OriginalUnitPrice = item.OriginalUnitPrice,
                    MinimumSellingPrice = item.MinimumSellingPriceSnapshot,
                    RequestedFinalUnitPrice = item.FinalUnitPrice,
                    ApprovedFinalUnitPrice = item.FinalUnitPrice,
                    IsMinimumPriceOverride = item.MinimumPriceOverridden,
                    Reason = reason,
                });
            }
            await db.SaveChangesAsync();
        }

        foreach (var item in lineItems)
        {
            await inventory.AdjustStockAsync(
                item.ProductId, -item.Quantity, StockMovementType.Sale, cashierUserId, $"Sale#{sale.Id}");
        }

        var reference = $"Sale#{sale.Id}";
        foreach (var payment in request.Payments.Where(p => p.Method != PaymentMethod.Credit && p.Amount > 0))
        {
            var transactionType = payment.Method == PaymentMethod.Cash
                ? FinancialTransactionType.CashSale
                : FinancialTransactionType.DigitalSale;

            await financial.PostAsync(payment.Method.ToAccountType(), transactionType, TransactionDirection.In, payment.Amount, cashierUserId, reference);
        }

        if (creditAmount > 0)
        {
            var customerId = request.CustomerId!.Value;
            var previousBalance = await CustomerLedger.GetLastBalanceAsync(db, customerId);

            db.CustomerCreditTransactions.Add(new CustomerCreditTransaction
            {
                CustomerId = customerId,
                Type = CustomerCreditTransactionType.CreditSale,
                Amount = creditAmount,
                BalanceAfter = previousBalance + creditAmount,
                SaleId = sale.Id,
                RecordedByUserId = cashierUserId,
            });
            await db.SaveChangesAsync();

            await financial.PostAsync(
                FinancialAccountType.CustomerReceivables, FinancialTransactionType.CreditSale,
                TransactionDirection.In, creditAmount, cashierUserId, reference);
        }

        await dbTransaction.CommitAsync();

        return (await GetByIdAsync(sale.Id))!;
    }

    private static void ValidateDiscountInput(SaleItemRequest line, decimal originalUnitPrice)
    {
        switch (line.DiscountType)
        {
            case null:
                break;
            case DiscountType.Percentage:
                if (line.DiscountValue is < 0 or > 100)
                {
                    throw new InvalidOperationException("نسبة الخصم يجب أن تكون بين 0 و 100.");
                }
                break;
            case DiscountType.FixedAmount:
                if (line.DiscountValue < 0)
                {
                    throw new InvalidOperationException("قيمة الخصم لا يمكن أن تكون سالبة.");
                }
                if (line.DiscountValue > originalUnitPrice)
                {
                    throw new InvalidOperationException("قيمة الخصم الثابت لا يمكن أن تتجاوز سعر البيع.");
                }
                break;
            case DiscountType.FinalUnitPrice:
                if (line.DiscountValue < 0)
                {
                    throw new InvalidOperationException("السعر النهائي لا يمكن أن يكون سالباً.");
                }
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(line));
        }
    }

    // A user may sell a line without manager approval when they can override the minimum price
    // entirely, or when the price is at/above the minimum and either the discount is within their
    // percentage allowance or they are allowed to discount down to the minimum price.
    private static bool IsLineAuthorizedFor(
        ApplicationUser user, decimal maxDiscountPercent, bool belowMinimumPrice, decimal discountPercent)
    {
        if (belowMinimumPrice)
        {
            return user.CanOverrideMinimumPrice;
        }

        return discountPercent <= maxDiscountPercent
            || user.CanOverrideMinimumPrice
            || user.CanDiscountToMinimumPrice;
    }

    private async Task<ApplicationUser> ValidateManagerApprovalAsync(
        ManagerApprovalRequest approval, string cashierUserId, decimal defaultMaxDiscountPercent,
        IReadOnlyList<SaleItem> violatingItems)
    {
        var email = approval.Email?.Trim() ?? string.Empty;
        var reason = approval.Reason?.Trim();
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(approval.Password))
        {
            throw new InvalidOperationException("بريد وكلمة مرور المدير مطلوبان للموافقة على الخصم.");
        }
        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new InvalidOperationException("سبب الخصم مطلوب عند طلب موافقة المدير.");
        }

        var manager = await userManager.FindByEmailAsync(email);
        if (manager is null || manager.IsSuspended)
        {
            throw new InvalidOperationException("بيانات المدير غير صحيحة.");
        }

        // Verifies the password without signing the manager in; honours Identity lockout.
        var passwordResult = await signInManager.CheckPasswordSignInAsync(manager, approval.Password, lockoutOnFailure: true);
        if (!passwordResult.Succeeded)
        {
            throw new InvalidOperationException(passwordResult.IsLockedOut
                ? "تم قفل حساب المدير مؤقتاً بسبب محاولات دخول خاطئة متكررة."
                : "بيانات المدير غير صحيحة.");
        }

        if (manager.Id == cashierUserId)
        {
            throw new InvalidOperationException("لا يمكن للمستخدم اعتماد الخصم لنفسه.");
        }

        if (!await userManager.IsInRoleAsync(manager, "Admin") && !await userManager.IsInRoleAsync(manager, "SuperAdmin"))
        {
            throw new InvalidOperationException("المستخدم المعتمد ليس لديه صلاحية المدير.");
        }

        var managerMaxDiscountPercent = manager.MaxDiscountPercent > 0
            ? manager.MaxDiscountPercent
            : defaultMaxDiscountPercent;

        foreach (var item in violatingItems)
        {
            var discountPerUnit = item.OriginalUnitPrice - item.FinalUnitPrice;
            var discountPercent = item.OriginalUnitPrice > 0
                ? Math.Round(discountPerUnit / item.OriginalUnitPrice * 100m, 4)
                : 0m;
            var belowMinimumPrice = item.FinalUnitPrice < item.MinimumSellingPriceSnapshot;
            if (!IsLineAuthorizedFor(manager, managerMaxDiscountPercent, belowMinimumPrice, discountPercent))
            {
                throw new InvalidOperationException(
                    $"المدير المعتمد غير مصرح له بتجاوز حدود الخصم على الصنف \"{item.ProductNameSnapshot}\".");
            }
        }

        return manager;
    }

    public async Task<Sale> VoidAsync(int saleId, string voidedByUserId, string reason)
    {
        var sale = await db.Sales.Include(s => s.Items).Include(s => s.Payments).FirstOrDefaultAsync(s => s.Id == saleId)
            ?? throw new KeyNotFoundException($"Sale {saleId} not found.");

        if (sale.Status == SaleStatus.Voided)
        {
            throw new InvalidOperationException("Sale is already voided.");
        }

        using var dbTransaction = await db.Database.BeginTransactionAsync();

        var oldStatus = sale.Status;
        sale.Status = SaleStatus.Voided;
        sale.VoidedByUserId = voidedByUserId;
        sale.VoidedAt = DateTime.UtcNow;
        sale.VoidReason = reason;
        await db.SaveChangesAsync();

        var reference = $"VoidSale#{sale.Id}";

        foreach (var item in sale.Items)
        {
            await inventory.AdjustStockAsync(item.ProductId, item.Quantity, StockMovementType.Correction, voidedByUserId, reference, reason);
        }

        foreach (var payment in sale.Payments.Where(p => p.Method != PaymentMethod.Credit && p.Amount > 0))
        {
            var transactionType = payment.Method == PaymentMethod.Cash
                ? FinancialTransactionType.CashSale
                : FinancialTransactionType.DigitalSale;

            await financial.PostAsync(payment.Method.ToAccountType(), transactionType, TransactionDirection.Out, payment.Amount, voidedByUserId, reference, reason);
        }

        if (sale.CreditAmount > 0 && sale.CustomerId is int customerId)
        {
            await CustomerLedger.LockCustomerAsync(db, customerId);
            var previousBalance = await CustomerLedger.GetLastBalanceAsync(db, customerId);

            db.CustomerCreditTransactions.Add(new CustomerCreditTransaction
            {
                CustomerId = customerId,
                Type = CustomerCreditTransactionType.Payment,
                Amount = sale.CreditAmount,
                BalanceAfter = previousBalance - sale.CreditAmount,
                SaleId = sale.Id,
                RecordedByUserId = voidedByUserId,
            });
            await db.SaveChangesAsync();

            await financial.PostAsync(
                FinancialAccountType.CustomerReceivables, FinancialTransactionType.CreditSale,
                TransactionDirection.Out, sale.CreditAmount, voidedByUserId, reference, reason);
        }

        await audit.LogAsync(
            voidedByUserId, "SaleVoided", nameof(Sale), sale.Id.ToString(),
            oldValue: System.Text.Json.JsonSerializer.Serialize(new { Status = oldStatus.ToString(), sale.InvoiceNumber, sale.Total, sale.CreditAmount }),
            newValue: System.Text.Json.JsonSerializer.Serialize(new { Status = SaleStatus.Voided.ToString(), Reason = reason }));

        await dbTransaction.CommitAsync();

        return (await GetByIdAsync(sale.Id))!;
    }
}
