using POS.Web.Models.Enums;

namespace POS.Web.Models.Entities;

public class Category : INamedEntity
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public EntityStatus Status { get; set; } = EntityStatus.Active;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Product> Products { get; set; } = new List<Product>();
    public ICollection<Tag> Tags { get; set; } = new List<Tag>();
}
