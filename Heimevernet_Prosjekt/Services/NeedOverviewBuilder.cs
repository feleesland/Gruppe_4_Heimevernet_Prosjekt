using Heimevernet_Prosjekt.DataAccess;
using Heimevernet_Prosjekt.Models;
using Heimevernet_Prosjekt.Models.Entities;
using Heimevernet_Prosjekt.Models.ViewModels.ResourceNeed;
using Microsoft.AspNetCore.Identity;

namespace Heimevernet_Prosjekt.Services;

// Builds "Oversikt", the operator's main page for one area (help with AI): every active need with what is missing,
// and the resources that are out. Moved out of ResourceNeedController, so the controller only handles the request
// Docs: Dependency injection in ASP.NET Core - https://learn.microsoft.com/aspnet/core/fundamentals/dependency-injection
public class NeedOverviewBuilder(
    IResourceNeedRepository resourceNeedRepository,
    IResourceRequestRepository requestRepository,
    IResourceRepository resourceRepository,
    UserManager<ApplicationUser> userManager)
{
    // region: the area already chosen by the controller (RegionList.Chosen)
    public async Task<OverviewViewModel> BuildAsync(string? region)
    {
        var now = DateTime.UtcNow;
        var model = new OverviewViewModel { Region = region };
        var resources = resourceRepository.GetAll();
        var resourcesById = resources.ToDictionary(resource => resource.Id);
        var inUse = requestRepository.GetResourceIdsInUse();
        var allNeeds = resourceNeedRepository.GetAll();

        // The kommune of a need or a resource, and the area picker: the same on Ressurser and Behov (Services/RegionList.cs)
        static string PlaceOf(string? municipality, string? city) => RegionList.PlaceOf(municipality, city);
        bool InRegion(string place) => RegionList.InRegion(place, model.Region);
        model.Regions = RegionList.Build(allNeeds, resources);
        model.RegionResources = resources.Count(r => InRegion(PlaceOf(r.Municipality, r.City)));

        var owners = new OwnerLookup(userManager);

        // One row for "Utlånt nå" / "Må følges opp". A deleted resource is "Slettet ressurs" with no owner
        async Task<OverviewLoanRow> LoanAsync(ResourceNeed need, ResourceRequest r, DateTime? since)
        {
            resourcesById.TryGetValue(r.ResourceId, out var resource);
            var owner = await owners.FindAsync(resource?.OwnerId);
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

        foreach (var need in allNeeds.Where(n => InRegion(PlaceOf(n.Municipality, n.City))))
        {
            var requests = requestRepository.GetForNeed(need.Id);

            // Said yes and not back yet - also on closed needs, so nothing is forgotten
            foreach (var r in requests.Where(r => r.Status == RequestStatus.Godtatt && r.ReturnedAt == null))
            {
                if (need.ClosedAt != null)
                {
                    model.GiveBack.Add(await LoanAsync(need, r, need.ClosedAt));
                }
                else if (r.DeliveredAt == null)
                {
                    // A planned need: count from when it starts, not from the yes
                    var since = need.Urgency == NeedUrgency.Planlagt && need.NeededFrom > r.AnsweredAt ? need.NeededFrom : r.AnsweredAt;
                    var row = await LoanAsync(need, r, since);
                    row.Late = since != null && since <= now.AddHours(-2);
                    model.NotDelivered.Add(row);
                }
                else
                {
                    model.InUse.Add(await LoanAsync(need, r, r.DeliveredAt));
                }
            }

            if (need.ClosedAt != null)
            {
                continue;
            }

            var waiting = requests.Where(r => r.Status == RequestStatus.Sendt && !r.IsUnanswered(now)).ToList();
            var overdue = requests.Where(r => r.IsUnanswered(now)).ToList();

            // Per line: covered (never more than the line asks for), asked, and free resources of the type -
            // inside the need's circle and anywhere. No radius set: 2 km, like the map
            var radiusKm = need.RadiusKm > 0 ? (double)need.RadiusKm : 2;
            var hasPlace = need.Latitude != null && need.Longitude != null;
            var asked = requests
                .Where(r => r.Status == RequestStatus.Godtatt || r.Status == RequestStatus.Sendt)
                .Select(r => r.ResourceId)
                .ToHashSet();
            int covered = 0, quantity = 0;
            var noneNearby = false;
            var checkedNearby = false;
            var nearbyIds = new HashSet<int>();
            var lines = new List<OverviewLineRow>();
            foreach (var item in need.Items)
            {
                var itemRequests = requests.Where(r => r.ResourceNeedItemId == item.Id).ToList();
                var accepted = itemRequests.Count(r => r.Status == RequestStatus.Godtatt);
                covered += Math.Min(item.Quantity, accepted);
                quantity += item.Quantity;
                var line = new OverviewLineRow
                {
                    Type = item.Type,
                    Quantity = item.Quantity,
                    Covered = Math.Min(item.Quantity, accepted),
                    Delivered = itemRequests.Count(r => r.Status == RequestStatus.Godtatt && r.DeliveredAt != null),
                    Waiting = itemRequests.Count(r => r.Status == RequestStatus.Sendt)
                };
                lines.Add(line);

                // Enough said yes or are being asked, or the need has no place: nothing to look for
                var open = itemRequests.Count(r => r.Status == RequestStatus.Godtatt || r.Status == RequestStatus.Sendt);
                if (open >= item.Quantity || !hasPlace) continue;

                checkedNearby = true;
                var free = resources
                    .Where(res => res.Type == item.Type
                        && (string.IsNullOrEmpty(res.Status) || res.Status == "Ledig")
                        && !inUse.Contains(res.Id)
                        && !asked.Contains(res.Id)
                        && res.Latitude != null && res.Longitude != null)
                    .Select(res => (Id: res.Id, Km: GeoDistance.DistanceInKm(new Coordinate(need.Latitude!.Value, need.Longitude!.Value), new Coordinate(res.Latitude!.Value, res.Longitude!.Value))))
                    .ToList();
                var inside = free.Where(x => x.Km <= radiusKm).Select(x => x.Id).ToList();
                line.FreeInside = inside.Count;
                line.FreeAnywhere = free.Count;
                if (inside.Count == 0) noneNearby = true;
                nearbyIds.UnionWith(inside);
            }

            var missing = quantity - covered;
            var startsSoon = need.Urgency == NeedUrgency.Planlagt && need.NeededFrom != null
                             && need.NeededFrom <= now.AddHours(24) && missing > 0;
            var urgent = need.Urgency == NeedUrgency.Akutt || startsSoon;
            var nobodyAsked = missing > 0 && waiting.Count == 0 && overdue.Count == 0;

            if (need.Urgency == NeedUrgency.Akutt) model.ActiveAkutt++;
            else model.ActivePlanned++;
            model.Waiting += waiting.Count;

            model.Needs.Add(new OverviewNeedRow
            {
                Id = need.Id,
                Name = need.Name,
                Place = PlaceOf(need.Municipality, need.City),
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

        // Red first, then orange, then Akutt before Planlagt, oldest first
        model.Needs = model.Needs
            .OrderByDescending(n => n.Level)
            .ThenBy(n => n.Urgency)
            .ThenBy(n => n.CreatedAt)
            .ToList();
        // Longest out first
        model.InUse = model.InUse.OrderBy(l => l.Since).ToList();
        model.NotDelivered = model.NotDelivered.OrderBy(l => l.Since).ToList();
        model.GiveBack = model.GiveBack.OrderBy(l => l.Since).ToList();
        return model;
    }
}