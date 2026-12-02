using Heimevernet_Prosjekt.DataAccess;
using Heimevernet_Prosjekt.Models;
using Heimevernet_Prosjekt.Models.Entities;
using Heimevernet_Prosjekt.Models.ViewModels.ResourceNeed;
using Microsoft.AspNetCore.Identity;

namespace Heimevernet_Prosjekt.Services;

/// <summary>
/// The lines on a need page (help with AI): each line with its requests, and free resources of the same type, nearest first.
/// Moved out of ResourceNeedController, so the controller only handles the request
/// </summary>
/// <seealso href="https://learn.microsoft.com/aspnet/core/fundamentals/dependency-injection">Dependency injection in ASP.NET Core</seealso>
public class NeedLinesBuilder(
    IResourceRequestRepository requestRepository,
    IResourceRepository resourceRepository,
    UserManager<ApplicationUser> userManager)
{
    public async Task<List<NeedLineViewModel>> BuildAsync(ResourceNeed need, List<ResourceNeedItem> items)
    {
        var now = DateTime.UtcNow;
        var requests = requestRepository.GetForNeed(need.Id);
        var inUse = requestRepository.GetResourceIdsInUse();
        var resources = resourceRepository.GetAll();
        var resourcesById = resources.ToDictionary(resource => resource.Id);

        var owners = new OwnerLookup(userManager);

        var lines = new List<NeedLineViewModel>();
        foreach (var item in items)
        {
            var itemRequests = requests.Where(request => request.ResourceNeedItemId == item.Id).ToList();
            var line = new NeedLineViewModel
            {
                ItemId = item.Id,
                Type = item.Type,
                Quantity = item.Quantity,
                Accepted = itemRequests.Count(request => request.Status == RequestStatus.Godtatt)
            };

            foreach (var request in itemRequests)
            {
                resourcesById.TryGetValue(request.ResourceId, out var resource);
                var owner = await owners.FindAsync(resource?.OwnerId);
                line.Requests.Add(new RequestRowViewModel
                {
                    Id = request.Id,
                    ResourceName = resource?.Name ?? "Slettet ressurs",
                    OwnerName = OwnerLookup.NameOf(owner),
                    OwnerPhone = owner?.PhoneNumber ?? resource?.OwnerTelephoneNumber,
                    Status = request.Status,
                    Unanswered = request.IsUnanswered(now),
                    Delivery = request.Delivery,
                    SentAt = request.SentAt,
                    AnswerBy = request.AnswerBy,
                    ConfirmedByPhone = request.ConfirmedByPhone,
                    Comment = request.Comment,
                    DeliveredAt = request.DeliveredAt,
                    ReturnedAt = request.ReturnedAt
                });
            }

            if (line.IsCovered || need.ClosedAt != null)
            {
                lines.Add(line);
                continue;
            }

            // Already asked in this need (on any line): waiting, not answered or accepted.
            // Not answered: give more time or withdraw it first, instead of asking again
            var asked = requests
                .Where(request => request.Status == RequestStatus.Godtatt || request.Status == RequestStatus.Sendt)
                .Select(request => request.ResourceId)
                .ToHashSet();

            var candidates = resources
                .Where(resource => resource.Type == item.Type
                                   && (string.IsNullOrEmpty(resource.Status) || resource.Status == "Ledig")
                                   && !inUse.Contains(resource.Id)
                                   && !asked.Contains(resource.Id))
                .Select(resource => new
                {
                    Resource = resource,
                    Distance = need.Latitude != null && need.Longitude != null && resource.Latitude != null && resource.Longitude != null
                        ? GeoDistance.DistanceInKm(new Coordinate(need.Latitude.Value, need.Longitude.Value), new Coordinate(resource.Latitude.Value, resource.Longitude.Value))
                        : (double?)null
                })
                .OrderBy(x => x.Distance ?? double.MaxValue)
                .Take(10);

            foreach (var candidate in candidates)
            {
                var owner = await owners.FindAsync(candidate.Resource.OwnerId);
                line.Suggestions.Add(new SuggestionViewModel
                {
                    ResourceId = candidate.Resource.Id,
                    Name = candidate.Resource.Name,
                    OwnerName = OwnerLookup.NameOf(owner),
                    OwnerPhone = owner?.PhoneNumber ?? candidate.Resource.OwnerTelephoneNumber,
                    DistanceKm = candidate.Distance,
                    InsideCircle = candidate.Distance != null && candidate.Distance <= need.RadiusKm,
                    Latitude = candidate.Resource.Latitude,
                    Longitude = candidate.Resource.Longitude
                });
            }

            lines.Add(line);
        }
        return lines;
    }
}