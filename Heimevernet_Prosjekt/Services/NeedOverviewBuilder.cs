using Heimevernet_Prosjekt.DataAccess;
using Heimevernet_Prosjekt.Models;
using Heimevernet_Prosjekt.Models.Entities;
using Heimevernet_Prosjekt.Models.ViewModels.ResourceNeed;
using Microsoft.AspNetCore.Identity;

namespace Heimevernet_Prosjekt.Services;

/// <summary>
/// Builds "Oversikt", the operator's main page for one area (help with AI): every active need with what is missing,
/// and the resources that are out. Moved out of ResourceNeedController, so the controller only handles the request
/// </summary>
/// <seealso href="https://learn.microsoft.com/aspnet/core/fundamentals/dependency-injection">Dependency injection in ASP.NET Core</seealso>
public class NeedOverviewBuilder(
    IResourceNeedRepository resourceNeedRepository,
    IResourceRequestRepository requestRepository,
    IResourceRepository resourceRepository,
    UserManager<ApplicationUser> userManager)
{
    // What every part of the page needs, fetched once per page
    private record PageData(
        IReadOnlyCollection<Resource> Resources,
        Dictionary<int, Resource> ResourcesById,
        IReadOnlySet<int> InUse,
        OwnerLookup Owners,
        DateTime Now);

    // region: the area already chosen by the controller (RegionList.Chosen)
    public async Task<OverviewViewModel> BuildAsync(string? region)
    {
        var resources = resourceRepository.GetAll();
        var data = new PageData(resources, resources.ToDictionary(r => r.Id), requestRepository.GetResourceIdsInUse(),
            new OwnerLookup(userManager), DateTime.UtcNow);
        var allNeeds = resourceNeedRepository.GetAll();

        // The area picker and the number of resources in the area: the same on Ressurser and Behov (Services/RegionList.cs)
        var model = new OverviewViewModel { Region = region };
        model.Regions = RegionList.Build(allNeeds, resources);
        model.RegionResources = resources.Count(r => RegionList.InRegion(RegionList.PlaceOf(r.Municipality, r.City), region));

        foreach (var need in allNeeds.Where(n => RegionList.InRegion(RegionList.PlaceOf(n.Municipality, n.City), region)))
        {
            var requests = requestRepository.GetForNeed(need.Id);
            await AddLoansAsync(model, need, requests, data);

            if (need.ClosedAt == null)
            {
                AddActiveNeed(model, need, requests, data);
            }
        }

        Sort(model);
        return model;
    }

    // "Utlånt nå" and "Må følges opp": said yes and not back yet - also on closed needs, so nothing is forgotten
    private static async Task AddLoansAsync(OverviewViewModel model, ResourceNeed need, IReadOnlyCollection<ResourceRequest> requests, PageData data)
    {
        foreach (var r in requests.Where(r => r.Status == RequestStatus.Godtatt && r.ReturnedAt == null))
        {
            if (need.ClosedAt != null)
            {
                model.GiveBack.Add(await LoanRowAsync(need, r, need.ClosedAt, data));
            }
            else if (r.DeliveredAt == null)
            {
                // A planned need: count from when it starts, not from the yes
                var since = need.Urgency == NeedUrgency.Planlagt && need.NeededFrom > r.AnsweredAt ? need.NeededFrom : r.AnsweredAt;
                var row = await LoanRowAsync(need, r, since, data);
                row.Late = since != null && since <= data.Now.AddHours(-2);
                model.NotDelivered.Add(row);
            }
            else
            {
                model.InUse.Add(await LoanRowAsync(need, r, r.DeliveredAt, data));
            }
        }
    }

    // One row for "Utlånt nå" / "Må følges opp". A deleted resource is "Slettet ressurs" with no owner
    private static async Task<OverviewLoanRow> LoanRowAsync(ResourceNeed need, ResourceRequest r, DateTime? since, PageData data)
    {
        data.ResourcesById.TryGetValue(r.ResourceId, out var resource);
        var owner = await data.Owners.FindAsync(resource?.OwnerId);
        return new OverviewLoanRow
        {
            RequestId = r.Id,
            NeedId = need.Id,
            NeedName = need.Name,
            ResourceId = r.ResourceId,
            ResourceDeleted = resource == null,
            ResourceName = resource?.Name ?? "Slettet ressurs",
            OwnerName = resource == null ? "" : OwnerLookup.NameOf(owner),
            OwnerPhone = owner?.PhoneNumber ?? resource?.OwnerTelephoneNumber,
            OwnerEmail = owner?.Email,
            Since = since
        };
    }

    // One active need: its lines, what is missing, and how red it is (Level 2 = red, 1 = orange, 0 = ok)
    private static void AddActiveNeed(OverviewViewModel model, ResourceNeed need, IReadOnlyCollection<ResourceRequest> requests, PageData data)
    {
        var waiting = requests.Where(r => r.Status == RequestStatus.Sendt && !r.IsUnanswered(data.Now)).ToList();
        var overdue = requests.Where(r => r.IsUnanswered(data.Now)).ToList();

        // No radius set: 2 km, like the map
        var radiusKm = need.RadiusKm > 0 ? (double)need.RadiusKm : 2;
        var hasPlace = need.Latitude != null && need.Longitude != null;
        var asked = requests
            .Where(r => r.Status == RequestStatus.Godtatt || r.Status == RequestStatus.Sendt)
            .Select(r => r.ResourceId)
            .ToHashSet();

        var lines = new List<OverviewLineRow>();
        var nearbyIds = new HashSet<int>();
        var checkedNearby = false;
        var noneNearby = false;
        foreach (var item in need.Items)
        {
            var (line, nearby) = LineRow(need, item, requests, asked, radiusKm, hasPlace, data);
            lines.Add(line);
            if (nearby == null) continue; // nothing to look for on this line
            checkedNearby = true;
            if (nearby.Count == 0) noneNearby = true;
            nearbyIds.UnionWith(nearby);
        }

        var covered = lines.Sum(l => l.Covered);
        var quantity = lines.Sum(l => l.Quantity);
        var missing = quantity - covered;
        var startsSoon = need.Urgency == NeedUrgency.Planlagt && need.NeededFrom != null
                         && need.NeededFrom <= data.Now.AddHours(24) && missing > 0;
        var urgent = need.Urgency == NeedUrgency.Akutt || startsSoon;
        var nobodyAsked = missing > 0 && waiting.Count == 0 && overdue.Count == 0;

        if (need.Urgency == NeedUrgency.Akutt) model.ActiveAkutt++;
        else model.ActivePlanned++;
        model.Waiting += waiting.Count;

        model.Needs.Add(new OverviewNeedRow
        {
            Id = need.Id,
            Name = need.Name,
            Place = RegionList.PlaceOf(need.Municipality, need.City),
            Urgency = need.Urgency,
            CreatedAt = need.CreatedAt,
            NeededFrom = need.NeededFrom,
            RadiusKm = radiusKm,
            HasPlace = hasPlace,
            Covered = covered,
            Quantity = quantity,
            Delivered = requests.Count(r => r.Status == RequestStatus.Godtatt && r.DeliveredAt != null),
            Waiting = waiting.Count,
            NextAnswerBy = waiting.Count > 0 ? waiting.Min(r => r.AnswerBy) : null,
            Overdue = overdue.Count,
            OverdueOwners = overdue.Select(r => r.ResourceId).Distinct().Count(),
            OverdueSince = overdue.Count > 0 ? overdue.Min(r => r.AnswerBy) : null,
            Lines = lines,
            NobodyAsked = nobodyAsked,
            NoneNearby = noneNearby,
            FreeNearby = checkedNearby ? nearbyIds.Count : null,
            StartsSoon = startsSoon,
            Level = overdue.Count > 0 || (urgent && (nobodyAsked || noneNearby)) ? 2 : startsSoon ? 1 : 0
        });
    }

    // One line: covered (never more than the line asks for), delivered, waiting, and the free resources of the type
    // inside the need's circle and anywhere. Nearby = the free ones inside the circle, or null when there is nothing to look for
    private static (OverviewLineRow Line, List<int>? Nearby) LineRow(ResourceNeed need, ResourceNeedItem item,
        IReadOnlyCollection<ResourceRequest> requests, HashSet<int> asked, double radiusKm, bool hasPlace, PageData data)
    {
        var itemRequests = requests.Where(r => r.ResourceNeedItemId == item.Id).ToList();
        var accepted = itemRequests.Count(r => r.Status == RequestStatus.Godtatt);
        var line = new OverviewLineRow
        {
            Type = item.Type,
            Quantity = item.Quantity,
            Covered = Math.Min(item.Quantity, accepted),
            Delivered = itemRequests.Count(r => r.Status == RequestStatus.Godtatt && r.DeliveredAt != null),
            Waiting = itemRequests.Count(r => r.Status == RequestStatus.Sendt)
        };

        // Enough said yes or are being asked, or the need has no place: nothing to look for
        var open = itemRequests.Count(r => r.Status == RequestStatus.Godtatt || r.Status == RequestStatus.Sendt);
        if (open >= item.Quantity || !hasPlace) return (line, null);

        var needPoint = new Coordinate(need.Latitude!.Value, need.Longitude!.Value);
        var free = data.Resources
            .Where(res => res.Type == item.Type
                && (string.IsNullOrEmpty(res.Status) || res.Status == "Ledig")
                && !data.InUse.Contains(res.Id)
                && !asked.Contains(res.Id)
                && res.Latitude != null && res.Longitude != null)
            .Select(res => (res.Id, Km: GeoDistance.DistanceInKm(needPoint, new Coordinate(res.Latitude!.Value, res.Longitude!.Value))))
            .ToList();
        var inside = free.Where(x => x.Km <= radiusKm).Select(x => x.Id).ToList();
        line.FreeInside = inside.Count;
        line.FreeAnywhere = free.Count;
        return (line, inside);
    }

    // Red first, then orange, then Akutt before Planlagt, oldest first. The loans: longest out first
    private static void Sort(OverviewViewModel model)
    {
        model.Needs = model.Needs
            .OrderByDescending(n => n.Level)
            .ThenBy(n => n.Urgency)
            .ThenBy(n => n.CreatedAt)
            .ToList();
        model.InUse = model.InUse.OrderBy(l => l.Since).ToList();
        model.NotDelivered = model.NotDelivered.OrderBy(l => l.Since).ToList();
        model.GiveBack = model.GiveBack.OrderBy(l => l.Since).ToList();
    }
}