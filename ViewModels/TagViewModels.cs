using System.ComponentModel.DataAnnotations;
using POS.Web.Models.Entities;

namespace POS.Web.ViewModels;

public class TagFormViewModel : IValidatableObject
{
    public int Id { get; set; }

    [Required(ErrorMessage = "اسم الوسم مطلوب.")]
    [StringLength(200, ErrorMessage = "اسم الوسم أطول من الحد المسموح (200 حرف).")]
    [Display(Name = "اسم الوسم")]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "الفئات")]
    public List<int> CategoryIds { get; set; } = new();

    [Range(0, int.MaxValue, ErrorMessage = "يجب أن يكون الحد الأدنى للمخزون صفر أو أكثر.")]
    [Display(Name = "الحد الأدنى للمخزون")]
    public int MinimumStockLevel { get; set; }

    public List<Category> Categories { get; set; } = new();

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (CategoryIds is null || CategoryIds.Count == 0)
        {
            yield return new ValidationResult("يجب اختيار فئة واحدة على الأقل.", new[] { nameof(CategoryIds) });
        }
    }
}
