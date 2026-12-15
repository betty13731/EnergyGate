namespace EnergyGate.Clients.Common.Models.Steampower;

public enum TemplateNodeIconKind
{
    Folder,
    OpenFolder,
    Add,
    Delete,
    Information
}

public static class TemplateNodeIconResolver
{
    public static TemplateNodeIconKind ResolveNodeIcon(string sign, bool isExpanded) => sign switch
    {
        "+" => TemplateNodeIconKind.Add,
        "-" => TemplateNodeIconKind.Delete,
        "__" => TemplateNodeIconKind.Information,
        "" when isExpanded => TemplateNodeIconKind.OpenFolder,
        _ => TemplateNodeIconKind.Folder
    };

    public static TemplateNodeIconKind? ResolveSignIcon(string sign) => sign switch
    {
        "+" => TemplateNodeIconKind.Add,
        "-" => TemplateNodeIconKind.Delete,
        "__" => TemplateNodeIconKind.Information,
        _ => null
    };
}
