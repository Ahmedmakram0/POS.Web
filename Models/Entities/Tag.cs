using POS.Web.Models.Enums;

namespace POS.Web.Models.Entities;

// A tag is the parent brand/trademark grouping above products: a product has exactly one tag,
// a tag can have many products, and the tag's stock is the live sum of its products' stock.
public class Tag : INamedEntity
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;

    public int CategoryId { get; set; }
    public Category? Category { get; set; }

    public int MinimumStockLevel { get; set; }
    public EntityStatus Status { get; set; } = EntityStatus.Active;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Product> Products { get; set; } = new List<Product>();
}
