namespace POS.Web.ViewModels;

public class SettingsViewModel
{
    public Models.Entities.SystemSettings System { get; set; } = new();
    public Models.Entities.ReceiptSettings Receipt { get; set; } = new();
    public Models.Entities.DiscountSettings Discount { get; set; } = new();
    public List<Models.Entities.PaperLayout> PaperLayouts { get; set; } = new();
}

public class PrintPartOptionViewModel
{
    public string Key { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public bool IsVisible { get; set; }
    public bool IsRequired { get; set; }
}

public class PrintPartsViewModel
{
    public Models.Enums.PaperLayoutType DocumentType { get; set; }
    public string DocumentTitle { get; set; } = string.Empty;
    public List<PrintPartOptionViewModel> Parts { get; set; } = new();
    public Models.Entities.PaperLayout PreviewLayout { get; set; } = new();
}
