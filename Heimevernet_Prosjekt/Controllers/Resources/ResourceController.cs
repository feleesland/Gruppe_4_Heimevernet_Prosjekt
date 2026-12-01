using Heimevernet_Prosjekt.DataAccess;
using Heimevernet_Prosjekt.Models.ViewModels;
using Heimevernet_Prosjekt.Models.ViewModels.Resource;
using Heimevernet_Prosjekt.Security.Authorization;
using Heimevernet_Prosjekt.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using Heimevernet_Prosjekt.Models;
using Heimevernet_Prosjekt.Models.Entities;

namespace Heimevernet_Prosjekt.Controllers
{
    /// <summary>
    /// Provides endpoints for viewing and filtering resources.Users must log in before accessing these pages
    /// Who can see what is checked by ResourceAuthorizationHandler - Docs: Introduction to authorization
    /// https://learn.microsoft.com/aspnet/core/security/authorization/introduction
    /// <remarks>Requires authenticated users.</remarks>
    /// </summary>
    [Authorize]
    public class ResourceController : Controller
    {
        private readonly IResourceRepository _resourceRepository;
        private readonly IAuthorizationService _authorizationService;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IResourceTypeRepository _typeRepository;
        private readonly IResourceRequestRepository _requestRepository;
        private readonly IResourceReportRepository _reportRepository;
        private readonly IResourceNeedRepository _needRepository; // only for the area picker on Ressurser (the number of needs per kommune)

        public ResourceController(
            IResourceRepository resourceRepository,
            IAuthorizationService authorizationService,
            UserManager<ApplicationUser> userManager,
            IResourceTypeRepository typeRepository,
            IResourceRequestRepository requestRepository,
            IResourceReportRepository reportRepository,
            IResourceNeedRepository needRepository)
        {
            _resourceRepository = resourceRepository;
            _authorizationService = authorizationService;
            _userManager = userManager;
            _typeRepository = typeRepository;
            _requestRepository = requestRepository;
            _reportRepository = reportRepository;
            _needRepository = needRepository;
        }

        /// <summary>
        /// Displays the details of a resource.
        /// </summary>
        /// <param name="id">The identifier of the resource to display.</param>
        /// <returns>A view containing the resource details, NotFound if the identifier is missing or the resource does not
        /// exist, or Forbid if the user is not authorized to read the resource.</returns>
        [HttpGet]
        public async Task<IActionResult> Index(int? id)
        {
            // A resource ID is needed to open this page.
            if (!id.HasValue)
            {
                return NotFound();
            }

            var resource = _resourceRepository.GetById(id.Value);

            // Return 404 if the resource does not exist.
            if (resource == null)
            {
                return NotFound();
            }

            // Use the shared authorization rules to check access.
            // Docs: Resource-based authorization - https://learn.microsoft.com/aspnet/core/security/authorization/resourcebased
            var authorizationResult = await _authorizationService
                .AuthorizeAsync(User, resource, ResourceOperations.Read);

            if (!authorizationResult.Succeeded)
            {
                return Forbid();
            }

            // Same checks as in ResourceHandlerController, so Rediger/Slett only show on the page when they work
            var canEdit = await _authorizationService
                .AuthorizeAsync(User, resource, ResourceOperations.Update);
            var canDelete = await _authorizationService
                .AuthorizeAsync(User, resource, ResourceOperations.Delete);

            // Include the resource details and map position.
            var viewModel = new ResourceViewModel
            {
                Id = resource.Id,
                Name = resource.Name,
                Description = resource.Description,
                Type = resource.Type,
                // Notes and picture from the owner
                Notes = resource.Notes,
                HasImage = resource.ImageData != null,
                Address = resource.Address,
                ZipCode = resource.ZipCode,
                City = resource.City,
                Latitude = resource.Latitude,
                Longitude = resource.Longitude,
                CreatedAt = resource.CreatedAt,
                OwnerRemoved = resource.OwnerRemoved,
                OwnerId = resource.OwnerId, // the page: only the owner can change the times
                CanEdit = canEdit.Succeeded,
                CanDelete = canDelete.Succeeded,
                Status = resource.Status,
                UnavailableReason = resource.UnavailableReason,
                UnavailableUntil = resource.UnavailableUntil,
                // "Når er den tilgjengelig?", and "Ledig fra 16:00" when a free resource is outside its times now
                AvailabilityKind = resource.AvailabilityKind,
                AvailableFromTime = resource.AvailableFromTime,
                AvailableToTime = resource.AvailableToTime,
                AvailableDayBits = Enumerable.Range(0, 7).Select(i => 1 << i).Where(bit => (resource.AvailableDays & bit) != 0).ToList(),
                AvailableFromDate = resource.AvailableFromDate,
                AvailableToDate = resource.AvailableToDate,
            };

            // What people see now, the need it is lent to, and the type's icon and category (help with AI)
            var shown = ShownStatus(resource, _requestRepository.GetResourceIdsInUse());
            viewModel.ShownStatus = shown.Status;
            viewModel.FreeFrom = shown.FreeFrom;
            viewModel.UsedByNeedId = shown.NeedId;
            viewModel.UsedByNeedName = shown.NeedName;
            var typeInfo = _typeRepository.GetCategories()
                .SelectMany(category => category.Types.Select(t => (t.Name, Icon: t.Icon ?? category.Icon, Category: category.Name)))
                .FirstOrDefault(t => t.Name == resource.Type);
            viewModel.Icon = typeInfo.Icon;
            viewModel.Category = typeInfo.Category;

            // Owner's name, email and phone come from the account, so they are always up to date - Docs: Introduction to Identity on ASP.NET Core
            // https://learn.microsoft.com/aspnet/core/security/authentication/identity
            if (!string.IsNullOrEmpty(resource.OwnerId))
            {
                var owner = await _userManager.FindByIdAsync(resource.OwnerId);
                if (owner != null)
                {
                    viewModel.OwnerName = $"{owner.FirstName} {owner.LastName}".Trim();
                    viewModel.OwnerEmail = owner.Email;
                    viewModel.OwnerPhone = owner.PhoneNumber;
                }
            }

            return View(viewModel);
        }

        /// <summary>
        /// Returns the resource's picture from the database, same access as the detail page.
        /// </summary>
        /// <param name="id">The identifier of the resource whose image to retrieve.</param>
        /// <returns>A file result containing the resource's image, NotFound if the identifier is missing or the resource does not
        /// exist, or Forbid if the user is not authorized to read the resource.</returns>
        /// <remarks>Docs: Upload files in ASP.NET Core</remarks>
        /// https://learn.microsoft.com/aspnet/core/mvc/models/file-uploads
        [HttpGet]
        public async Task<IActionResult> Image(int id)
        {
            var resource = _resourceRepository.GetById(id);
            if (resource == null || resource.ImageData == null || resource.ImageContentType == null)
            {
                return NotFound();
            }

            var authorizationResult = await _authorizationService
                .AuthorizeAsync(User, resource, ResourceOperations.Read);

            if (!authorizationResult.Succeeded)
            {
                return Forbid();
            }

            return File(resource.ImageData, resource.ImageContentType);
        }
        
        /// <summary>
        /// Displays a list of resources based on the specified filters.
        /// </summary>
        /// <param name="search">The search term to filter resources by.</param>
        /// <param name="type">The type of resources to display.</param>
        /// <param name="lat">The latitude of the location to filter resources by.</param>
        /// <param name="lng">The longitude of the location to filter resources by.</param>
        /// <param name="radius">The radius around the location to filter resources by.</param>
        /// <param name="mine">Indicates whether to display only the user's own resources.</param>
        /// <param name="region">The region to filter resources by.</param>
        /// <returns>A view containing the list of resources, or a redirect if the user is not authenticated.</returns>
        [HttpGet]
        public async Task<IActionResult> List(string? search = null, string? type = null, double? lat = null, double? lng = null, double? radius = null, bool mine = false, string? region = null)
        {
            var model = new List<ResourceViewModel>();
            var ownerId = mine ? User.FindFirstValue(ClaimTypes.NameIdentifier) : null;
            var inUse = _requestRepository.GetResourceIdsInUse();
            // For the table (help with AI): the type's icon and category, and (admin/operator) the owner's name and phone for print/export
            var typeInfo = _typeRepository.GetCategories()
                .SelectMany(category => category.Types.Select(t => (t.Name, Icon: t.Icon ?? category.Icon, Category: category.Name)))
                .GroupBy(t => t.Name)
                .ToDictionary(g => g.Key, g => g.First());
            var seeOwners = User.IsInRole(RoleNames.Admin) || User.IsInRole(RoleNames.Operator);
            // The area is only for admin and operator; others only see their own resources anyway
            region = seeOwners ? RegionList.Chosen(Request, region) : null; // the saved area first, the same as on Oversikt
            var owners = seeOwners
                ? _userManager.Users.ToDictionary(u => u.Id, u => (Name: $"{u.FirstName} {u.LastName}".Trim(), Phone: u.PhoneNumber))
                : new Dictionary<string, (string Name, string? Phone)>();

            // Include only resources the user is allowed to view.
            foreach (var resource in _resourceRepository.GetAll())
            {
                var authorizationResult = await _authorizationService
                    .AuthorizeAsync(User, resource, ResourceOperations.Read);

                // Distance is filtered in resource-filter.js, so the filter can count hits for each distance (help with AI)
                if (authorizationResult.Succeeded && PassesFilter(resource, search, type, null, null, null, ownerId)
                    && RegionList.InRegion(RegionList.PlaceOf(resource.Municipality, resource.City), region))
                {
                    // Same checks as in ResourceHandlerController, so Rediger/Slett only show when they work
                    var canEdit = await _authorizationService
                        .AuthorizeAsync(User, resource, ResourceOperations.Update);
                    var canDelete = await _authorizationService
                        .AuthorizeAsync(User, resource, ResourceOperations.Delete);

                    var shown = ShownStatus(resource, inUse);
                    typeInfo.TryGetValue(resource.Type ?? "", out var info);
                    owners.TryGetValue(resource.OwnerId ?? "", out var owner);

                    model.Add(new ResourceViewModel
                    {
                        Id = resource.Id,
                        Name = resource.Name,
                        Description = resource.Description,
                        Type = resource.Type ?? string.Empty,
                        Status = shown.Status, // "I bruk" / "Lever tilbake" (see ShownStatus)
                        FreeFrom = shown.FreeFrom,
                        UsedByNeedName = shown.NeedName,
                        Icon = info.Icon,
                        Category = info.Category,
                        OwnerName = owner.Name,
                        OwnerPhone = owner.Phone,
                        Municipality = resource.Municipality,
                        Latitude = resource.Latitude,
                        Longitude = resource.Longitude,
                        CanEdit = canEdit.Succeeded,
                        CanDelete = canDelete.Succeeded
                    });
                }
            }

            // Admin and operator: the area line at the top (Views/Shared/_RegionPicker.cshtml)
            if (seeOwners)
            {
                ViewData["RegionPicker"] = new RegionPickerViewModel
                {
                    Region = region,
                    Regions = RegionList.Build(_needRepository.GetAll(), _resourceRepository.GetAll()),
                    Url = Url.Action(nameof(List))!,
                    Compact = true
                };
            }
            return View(model);
        }

        /// <summary>
        /// Gets resources with locations that match the specified filters for display on a map.Same search and filter as the list, so the map and the list show the same resources
        /// </summary>
        /// <param name="search">The search text used to filter resources.</param>
        /// <param name="type">The resource type used to filter resources.</param>
        /// <param name="lat">The latitude used for map filtering.</param>
        /// <param name="lng">The longitude used for map filtering.</param>
        /// <param name="radius">The maximum distance used for map filtering.</param>
        /// <param name="mine">true to return only resources owned by the current user; otherwise, false.</param>
        /// <returns>A JSON result containing the authorized resources that have coordinates and match the specified filters.</returns>
        [HttpGet]
        public async Task<IActionResult> MapResources(string? search = null, string? type = null, double? lat = null, double? lng = null, double? radius = null, bool mine = false)
        {
            var resources = new List<object>();
            var ownerId = mine ? User.FindFirstValue(ClaimTypes.NameIdentifier) : null;
            // The type's icon on the map (the same as in "Ny ressurs"), or the category's icon if the type has none
            var icons = _typeRepository.GetCategories()
                .SelectMany(category => category.Types.Select(t => (t.Name, Icon: t.Icon ?? category.Icon)))
                .GroupBy(t => t.Name)
                .ToDictionary(g => g.Key, g => g.First().Icon);
            var inUse = _requestRepository.GetResourceIdsInUse();
            // Admin and operator: open "feil info" messages per resource, for the ⚑ filter on the map (others get 0) (help with AI)
            var openReports = User.IsInRole(RoleNames.Admin) || User.IsInRole(RoleNames.Operator)
                ? _reportRepository.CountOpenByResource()
                : new Dictionary<int, int>();

            foreach (var resource in _resourceRepository.GetAll())
            {
                var authorizationResult = await _authorizationService
                    .AuthorizeAsync(User, resource, ResourceOperations.Read);

                // Map markers need permission and both coordinates.
                if (authorizationResult.Succeeded &&
                    resource.Latitude != null &&
                    resource.Longitude != null &&
                    // Distance is filtered in resource-filter.js, so the filter can count hits for each distance (help with AI)
                    PassesFilter(resource, search, type, null, null, null, ownerId))
                {
                    var shown = ShownStatus(resource, inUse);
                    resources.Add(new
                    {
                        id = resource.Id,
                        name = resource.Name,
                        description = resource.Description,
                        type = resource.Type,
                        status = shown.Status, // "I bruk" / "Lever tilbake" (see ShownStatus)
                        usedByNeedId = shown.NeedId,
                        usedByNeedName = shown.NeedName,
                        freeFrom = shown.FreeFrom,
                        icon = icons.GetValueOrDefault(resource.Type ?? ""),
                        latitude = resource.Latitude,
                        longitude = resource.Longitude,
                        municipality = resource.Municipality,
                        reports = openReports.GetValueOrDefault(resource.Id)
                    });
                }
            }

            return Json(resources);
        }

        /// <summary>
        /// Retrieves categories that contain types and returns their names, icons, and type names.The types for "Type ressurs" in the filter, grouped by category in the same order as in "Ny ressurs".
        /// Only types with a category, so old or removed types (e.g. Lokaler) never show up
        /// </summary>
        /// <returns>A JSON response containing the categories and their associated types.</returns>
        [HttpGet]
        public IActionResult Types()
        {
            return Json(_typeRepository.GetCategories()
                .Where(category => category.Types.Count > 0)
                .Select(category => new
                {
                    name = category.Name,
                    icon = category.Icon,
                    types = category.Types.Select(type => type.Name)
                }));
        }

        /// <summary>
        /// The status people see on the map and in the list (help with AI): lent out to a need and not returned = "I bruk",
        /// or "Lever tilbake" if that need is closed. "Opptatt" is shown as "I bruk". Outside its fixed times or period a free
        /// resource is "Ledig senere", with FreeFrom = "Ledig fra 16:00". The database still stores "Opptatt" and "Ledig"
        /// </summary>
        /// <param name="resource">The resource to evaluate.</param>
        /// <param name="inUse">The resource IDs currently in use.</param>
        /// <returns>A tuple containing the displayed status, associated need ID, associated need name, and availability
        /// information.</returns>
        private (string Status, int? NeedId, string? NeedName, string? FreeFrom) ShownStatus(Resource resource, IReadOnlySet<int> inUse)
        {
            if (inUse.Contains(resource.Id))
            {
                var loan = _requestRepository.GetLoansForResource(resource.Id).FirstOrDefault(l => l.ReturnedAt == null);
                if (loan != null)
                {
                    return (loan.NeedClosed ? "Lever tilbake" : "I bruk", loan.NeedId, loan.NeedName, null);
                }
            }
            var status = string.IsNullOrEmpty(resource.Status) ? "Ledig" : resource.Status;
            if (status == "Ledig" && !ResourceAvailabilityService.IsAvailableAt(resource, DateTime.UtcNow))
            {
                var next = ResourceAvailabilityService.NextAvailableText(resource, DateTime.UtcNow);
                return ("Ledig senere", null, null, next == null ? "Ikke ledig nå" : "Ledig fra " + next);
            }
            return (status == "Opptatt" ? "I bruk" : status, null, null, null);
        }

        /// <summary>
        /// Search, type, radius and "only mine" shared by the list and the map (help with AI)
        /// </summary>
        /// <param name="r"></param>
        /// <param name="search"></param>
        /// <param name="type"></param>
        /// <param name="lat"></param>
        /// <param name="lng"></param>
        /// <param name="radius"></param>
        /// <param name="ownerId"></param>
        /// <returns></returns>
        private static bool PassesFilter(Resource r, string? search, string? type, double? lat, double? lng, double? radius, string? ownerId)
        {
            if (ownerId != null && r.OwnerId != ownerId)
            {
                return false;
            }
            if (!string.IsNullOrWhiteSpace(type) &&
                !string.Equals(r.Type?.Trim(), type.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
            if (!string.IsNullOrWhiteSpace(search))
            {
                string?[] fields = [r.Name, r.Type, r.Description, r.Address, r.ZipCode, r.City];
                if (!fields.Any(f => f != null && f.Contains(search, StringComparison.OrdinalIgnoreCase)))
                {
                    return false;
                }
            }
            if (lat != null && lng != null && radius != null)
            {
                if (r.Latitude == null || r.Longitude == null)
                {
                    return false;
                }
                if (GeoDistance.DistanceInKm(new Coordinate(lat.Value, lng.Value), new Coordinate(r.Latitude.Value, r.Longitude.Value)) > radius.Value)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// Distance in km between two points on the earth (Haversine formula) (help with AI)
        /// </summary>
        /// <param name="lat1"></param>
        /// <param name="lng1"></param>
        /// <param name="lat2"></param>
        /// <param name="lng2"></param>
        /// <returns></returns>
        private static double DistanceKm(double lat1, double lng1, double lat2, double lng2)
        {
            const double EarthRadiusKm = 6371;
            var dLat = (lat2 - lat1) * Math.PI / 180;
            var dLng = (lng2 - lng1) * Math.PI / 180;
            var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                    Math.Cos(lat1 * Math.PI / 180) * Math.Cos(lat2 * Math.PI / 180) *
                    Math.Sin(dLng / 2) * Math.Sin(dLng / 2);
            return EarthRadiusKm * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        }
    }
}
