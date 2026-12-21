namespace POS.Web.Models.Entities;

public class TagCategory
{
    public int TagId { get; set; }
    public Tag Tag { get; set; } = null!;

    public int CategoryId { get; set; }
    public Category Category { get; set; } = null!;
}
