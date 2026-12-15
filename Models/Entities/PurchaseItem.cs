namespace POS.Web.Models.Entities;

public class PurchaseItem
{
    public int Id { get; set; }

    public int PurchaseInvoiceId { get; set; }
    public PurchaseInvoice? PurchaseInvoice { get; set; }

    public int ProductId { get; set; }
    public Product? Product { get; set; }

    public int Quantity { get; set; }
    public decimal UnitCostPrice { get; set; }

    // Selling price registered at purchase time. If it is higher than the product's current
    // selling price, the product's price is raised to this value (see PurchaseInvoiceService).
    public decimal SellingPrice { get; set; }

    public decimal LineTotal { get; set; }
}
