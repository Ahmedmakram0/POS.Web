using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using POS.Web.Authorization;
using POS.Web.Models.Entities;
using POS.Web.Models.Enums;
using POS.Web.Services.Audit;
using POS.Web.Services.Common;
using POS.Web.Services.Financial;
using POS.Web.ViewModels;
using System.Text.Json;

namespace POS.Web.Controllers;

[Authorize]
public class SafeController(IFinancialAccountService financialAccountService, IAppTime clock, IAuditService audit) : Controller
{

    public async Task<IActionResult> Index(FinancialAccountType? accountType, DateTime? from, DateTime? to, int page = 1)
    {
        ViewData["Accounts"] = await financialAccountService.GetAllAccountsAsync();
        ViewData["AccountType"] = accountType;
        ViewData["From"] = from?.ToString("yyyy-MM-dd");
        ViewData["To"] = to?.ToString("yyyy-MM-dd");

        var fromUtc = from.HasValue ? clock.GetUtcRange(from.Value.Date).StartUtc : (DateTime?)null;
        var toUtc = to.HasValue ? clock.GetUtcRange(to.Value.Date).EndUtc.AddTicks(-1) : (DateTime?)null;
        return View(await financialAccountService.GetTransactionsPagedAsync(accountType, fromUtc, toUtc, page));
    }

    [HttpGet]
    [Authorize(Roles = "SuperAdmin,Admin")]
    public IActionResult Deposit() => View(new SafeTransactionFormViewModel());

    [HttpPost]
    [Authorize(Roles = "SuperAdmin,Admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Deposit(SafeTransactionFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        try
        {
            var transaction = await financialAccountService.PostAsync(
                model.AccountType, FinancialTransactionType.ManualDeposit, TransactionDirection.In,
                model.Amount, this.GetCurrentUserId(), description: model.Description);
            await audit.LogAsync(
                this.GetCurrentUserId(), "SafeDeposit", nameof(FinancialTransaction), transaction.Id.ToString(),
                newValue: JsonSerializer.Serialize(new { AccountType = model.AccountType.ToString(), model.Amount, model.Description }));
            TempData["Success"] = "تم تسجيل الإيداع بنجاح.";
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex) when (ex is InvalidOperationException or KeyNotFoundException or ArgumentException)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(model);
        }
    }

    [HttpGet]
    [Authorize(Roles = "SuperAdmin,Admin")]
    public IActionResult Withdraw() => View(new SafeTransactionFormViewModel());

    [HttpPost]
    [Authorize(Roles = "SuperAdmin,Admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Withdraw(SafeTransactionFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        try
        {
            var transaction = await financialAccountService.WithdrawAsync(
                model.AccountType, FinancialTransactionType.ManagerWithdrawal,
                model.Amount, this.GetCurrentUserId(), description: model.Description);
            await audit.LogAsync(
                this.GetCurrentUserId(), "SafeWithdraw", nameof(FinancialTransaction), transaction.Id.ToString(),
                newValue: JsonSerializer.Serialize(new { AccountType = model.AccountType.ToString(), model.Amount, model.Description }));
            TempData["Success"] = "تم تسجيل السحب بنجاح.";
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex) when (ex is InvalidOperationException or KeyNotFoundException or ArgumentException)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(model);
        }
    }
}
