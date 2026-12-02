using Heimevernet_Prosjekt.Models.Entities;

namespace Heimevernet_Prosjekt.Models.ViewModels.ResourceNeed;

/// <summary>
/// "Oversikt": the operator's main page for one area (kommune) or all of Norway.
/// Active needs first (the ones that need something on top), then "Utlånt nå" and "Må følges opp" (help with AI)
/// </summary>
public class OverviewViewModel
{
    public const string RegionAll = "alle";

    // The chosen area: a kommune, "alle" (Hele Norge), or null = not chosen yet (the page asks)
    public string? Region { get; init; }
    public bool AllNorway => Region == RegionAll;
    public string RegionName => Region == null || AllNorway ? "Hele Norge" : Region;

    // The kommuner with active needs or resources, the most active first (for the area picker)
    public List<OverviewRegion> Regions { get; set; } = new();
    public int RegionResources { get; set; }

    // The number strip
    public int ActiveAkutt { get; set; }
    public int ActivePlanned { get; set; }
    public int Waiting { get; set; }

    // Active needs, sorted: red, then orange, then the rest
    public List<OverviewNeedRow> Needs { get; set; } = new();

    // "Utlånt nå": delivered and in use. "Må følges opp": said yes but not delivered, or the need is closed (must go back)
    public List<OverviewLoanRow> InUse { get; set; } = new();
    public List<OverviewLoanRow> NotDelivered { get; set; } = new();
    public List<OverviewLoanRow> GiveBack { get; set; } = new();
}

/// <summary>
/// One kommune in the area picker
/// </summary>
public record OverviewRegion(string Name, int Needs, int Resources);

/// <summary>
/// One active need in the list
/// </summary>
public class OverviewNeedRow
{
    public int Id { get; init; }
    public string Name { get; set; } = string.Empty;
    public string Place { get; init; } = string.Empty;
    public NeedUrgency Urgency { get; set; }
    public DateTime CreatedAt { get; init; }
    public DateTime? NeededFrom { get; set; }
    public double RadiusKm { get; set; }
    public bool HasPlace { get; init; }

    public int Covered { get; init; }
    public int Quantity { get; set; }
    public int Delivered { get; init; }
    public int Waiting { get; set; }
    public DateTime? NextAnswerBy { get; init; }
    public int Overdue { get; init; }
    // How many owners have not answered in time (one resource asked on two lines is one owner to call)
    public int OverdueOwners { get; init; }
    public DateTime? OverdueSince { get; init; }

    // Each line of the need, for «Mangler»
    public List<OverviewLineRow> Lines { get; set; } = new();

    public bool NobodyAsked { get; init; }
    public bool NoneNearby { get; init; }
    // Free resources of the missing types inside the radius. Null = nothing to look for (or no place)
    public int? FreeNearby { get; init; }
    public bool StartsSoon { get; init; }

    // 2 = red (must do something now), 1 = orange (starts soon), 0 = fine
    public int Level { get; init; }
    public int Missing => Math.Max(0, Quantity - Covered);
}

/// <summary>
/// One line of the need: what it asks for, how much is covered or asked, and how many are free
/// </summary>
public class OverviewLineRow
{
    public string Type { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public int Covered { get; init; }
    public int Delivered { get; init; }
    public int Waiting { get; set; }
    // Free of this type inside the circle / anywhere. Null = not counted (covered, asked enough, or no place)
    public int? FreeInside { get; set; }
    public int? FreeAnywhere { get; set; }
    public int Missing => Math.Max(0, Quantity - Covered);
}

/// <summary>
/// One resource in "Utlånt nå" or "Må følges opp"
/// </summary>
public class OverviewLoanRow
{
    public int RequestId { get; init; }
    public int NeedId { get; init; }
    public string NeedName { get; init; } = string.Empty;
    public int ResourceId { get; init; }
    public bool ResourceDeleted { get; init; }
    public string ResourceName { get; init; } = string.Empty;
    public string OwnerName { get; set; } = string.Empty;
    public string? OwnerPhone { get; set; }
    public string? OwnerEmail { get; set; }
    // Since when: the yes (or the start of a planned need), the need was closed, or delivered
    public DateTime? Since { get; init; }
    // Said yes over 2 hours ago and still not delivered: call the owner
    public bool Late { get; set; }
}