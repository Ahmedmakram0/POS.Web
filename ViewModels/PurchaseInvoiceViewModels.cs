using System.ComponentModel.DataAnnotations;
using POS.Web.Models.Entities;
using POS.Web.Models.Enums;

namespace POS.Web.ViewModels;

public class PurchaseInvoiceItemFormViewModel
{
    public int ProductId { get; set; }
    public int Quantity { get; set; }
    public decimal UnitCostPrice { get; set; }

    [Range(0, double.MaxValue, ErrorMessage = "يجب أن يكون سعر البيع صفر أو أكثر")]
    [Display(Name = "سعر البيع")]
    public decimal SellingPrice { get; set; }
}

public class PurchaseInvoiceFormViewModel
{
    [Display(Name = "المورد")]
    public int SupplierId { get; set; }

    [Display(Name = "رقم فاتورة المورد")]
    public string? SupplierInvoiceReference { get; set; }

    public List<PurchaseInvoiceItemFormViewModel> Items { get; set; } = new();

    [Display(Name = "المبلغ المدفوع الآن")]
    public decimal AmountPaidNow { get; set; }

    [Display(Name = "طريقة الدفع")]
    public PaymentMethod? PaymentMethod { get; set; }

    public List<Supplier> Suppliers { get; set; } = new();
    public List<Category> Categories { get; set; } = new();
    public List<Tag> Tags { get; set; } = new();
    public List<Store> Stores { get; set; } = new();
}

public class SupplierPaymentFormViewModel
{
    public int InvoiceId { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public decimal Outstanding { get; set; }

    [Range(0.01, double.MaxValue, ErrorMessage = "يجب أن يكون المبلغ أكبر من صفر")]
    [Display(Name = "المبلغ")]
    public decimal Amount { get; set; }

    [Display(Name = "طريقة الدفع")]
    public PaymentMethod Method { get; set; } = PaymentMethod.Cash;
}

public class PurchaseLabelItemViewModel
{
    public int PurchaseItemId { get; set; }
    public Product Product { get; set; } = null!;
    public int Copies { get; set; }
    public int StockQuantity { get; set; }
    public string? BarcodeError { get; set; }
}

public class PurchaseLabelPrintViewModel
{
    public PurchaseInvoice Invoice { get; set; } = null!;
    public List<PurchaseLabelItemViewModel> Items { get; set; } = new();
    public PaperLayout Layout { get; set; } = null!;
    public List<PaperLayout> Layouts { get; set; } = new();
    public List<string> OrderedParts { get; set; } = new();
    public string SelectedItemIds { get; set; } = string.Empty;
}
