using System.ComponentModel.DataAnnotations;
using POS.Web.Models.Entities;

namespace POS.Web.ViewModels;

public class TagFormViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "اسم الوسم مطلوب.")]
    [StringLength(200, ErrorMessage = "اسم الوسم أطول من الحد المسموح (200 حرف).")]
    [Display(Name = "اسم الوسم")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "يجب اختيار الفئة.")]
    [Range(1, int.MaxValue, ErrorMessage = "يجب اختيار الفئة.")]
    [Display(Name = "الفئة")]
    public int? CategoryId { get; set; }

    [Range(0, int.MaxValue, ErrorMessage = "يجب أن يكون الحد الأدنى للمخزون صفر أو أكثر.")]
    [Display(Name = "الحد الأدنى للمخزون")]
    public int MinimumStockLevel { get; set; }

    public List<Category> Categories { get; set; } = new();
}
