using Heimevernet_Prosjekt.Models.ViewModels.ResourceNeed;
using Heimevernet_Prosjekt.Services;

namespace Heimevernet_Prosjekt.Models.ViewModels;

/// <summary>
/// The area picker (Views/Shared/_RegionPicker.cshtml), used on Oversikt, Ressurser and Behov (help with AI)
/// </summary>
public class RegionPickerViewModel
{
    // The chosen kommune: a name, "alle" (Hele Norge), or null when nothing is chosen yet.
    // Regions is the list to choose from (the most active first), Url the page that is opened again with ?region=
    public string? Region { get; init; }
    public bool AllNorway => Region == RegionList.All;
    public string RegionName => Region == null || AllNorway ? "Hele Norge" : Region;
    public List<OverviewRegion> Regions { get; set; } = new();
    public string Url { get; set; } = "";

    // How it is shown. Summary: the text after the name on Oversikt ("3 aktive behov · 12 ressurser").
    // Compact: small, at the start of the list bar (Ressurser and Behov). OpenPicker: open from the start (Oversikt)
    public string Summary { get; init; } = "";
    public bool Compact { get; init; }
    public bool OpenPicker { get; init; }
}