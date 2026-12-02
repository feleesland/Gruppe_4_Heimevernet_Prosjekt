using Heimevernet_Prosjekt.DataAccess;
using Heimevernet_Prosjekt.Models.ViewModels;
using Heimevernet_Prosjekt.Models.ViewModels.ResourceNeed;
using Heimevernet_Prosjekt.Security.Authorization;
using Heimevernet_Prosjekt.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Heimevernet_Prosjekt.Models.Entities;

namespace Heimevernet_Prosjekt.Controllers
{
    /// <summary>
    /// Provides authorized operations for viewing and managing resource needs.
    /// Needs are the operators' work: only admin and operator - Docs: Role-based authorization
    /// https://learn.microsoft.com/aspnet/core/security/authorization/roles
    /// </summary>
    /// <remarks>Access is restricted to administrators and operators. Resource-based authorization controls
    /// access to individual needs.</remarks>
    [Authorize(Roles = RoleNames.Admin + "," + RoleNames.Operator)]
    public class ResourceNeedController : Controller
    {
        private readonly IResourceNeedRepository _resourceNeedRepository;
        private readonly IResourceRequestRepository _requestRepository;
        private readonly IResourceRepository _resourceRepository;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IAuthorizationService _authorizationService;
        private readonly NeedOverviewBuilder _overviewBuilder;
        private readonly NeedLinesBuilder _linesBuilder;

        /// <summary>
        /// Initializes a new instance of the ResourceNeedController.
        /// </summary>
        /// <param name="resourceNeedRepository">The repository for managing resource needs.</param>
        /// <param name="requestRepository">The repository for managing resource requests.</param>
        /// <param name="resourceRepository">The repository for managing resources.</param>
        /// <param name="userManager">The manager for application users.</param>
        /// <param name="authorizationService">The service for evaluating authorization requirements.</param>
        /// <param name="overviewBuilder">Builds the "Oversikt" page (Services/NeedOverviewBuilder.cs).</param>
        /// <param name="linesBuilder">Builds the lines on a need page (Services/NeedLinesBuilder.cs).</param>
        public ResourceNeedController(
            IResourceNeedRepository resourceNeedRepository,
            IResourceRequestRepository requestRepository,
            IResourceRepository resourceRepository,
            UserManager<ApplicationUser> userManager,
            IAuthorizationService authorizationService,
            NeedOverviewBuilder overviewBuilder,
            NeedLinesBuilder linesBuilder)
        {
            _resourceNeedRepository = resourceNeedRepository;
            _requestRepository = requestRepository;
            _resourceRepository = resourceRepository;
            _userManager = userManager;
            _authorizationService = authorizationService;
            _overviewBuilder = overviewBuilder;
            _linesBuilder = linesBuilder;
        }

        /// <summary>
        /// Displays an overview of resource needs and loan activity for the selected region.
        /// "Oversikt": the operator's main page for one area (help with AI).
        /// ?region=Kristiansand shows one kommune, ?region=alle all of Norway, no region = the page asks (overview.js goes to the area saved in the browser first)
        /// </summary>
        /// <param name="region">The region used to filter the overview.</param>
        /// <returns>A view containing the resource need and loan activity overview.</returns>
        [HttpGet]
        public async Task<IActionResult> Overview(string? region)
        {
            var model = await _overviewBuilder.BuildAsync(RegionList.Chosen(Request, region)); // the saved area first
            return View(model);
        }

        /// <summary>
        /// The need's page, with its lines, requests and suggestions.
        /// </summary>
        /// <param name="id">The ID of the need to display.</param>
        /// <returns>A view containing the need's details.</returns>
        public async Task<IActionResult> Index(int? id)
        {

            if (!id.HasValue)
            {
                return RedirectToAction(nameof(List));
            }

            var need = _resourceNeedRepository.GetWithItems(id.Value);
            if (need == null)
            {
                return NotFound();
            }

            // Docs: Resource-based authorization
            var authorizationResult = await _authorizationService.AuthorizeAsync(User, need, ResourceNeedOperations.Read);
            if (!authorizationResult.Succeeded)
            {
                return Forbid();
            }

            var viewModel = new ResourceNeedViewModel
            {
                Id = need.Id,
                Name = need.Name,
                Description = need.Description,
                Type = need.Type,

                // Address, position and date
                Address = need.Address,
                ZipCode = need.ZipCode,
                City = need.City,
                Latitude = need.Latitude,
                Longitude = need.Longitude,
                CreatedAt = need.CreatedAt,
                OwnerRemoved = need.OwnerRemoved,

                // Akutt/Planlagt, time, radius and the lines
                Urgency = need.Urgency,
                RadiusKm = need.RadiusKm,
                NeededFrom = need.NeededFrom,
                NeededTo = need.NeededTo,
                MeetingPointName = need.MeetingPointName,
                MeetingLatitude = need.MeetingLatitude,
                MeetingLongitude = need.MeetingLongitude,
                ClosedAt = need.ClosedAt,
                Status = NeedStatusRules.For(need, _requestRepository.GetForNeed(need.Id)),
                Items = need.Items.OrderBy(item => item.CreatedAt).ToList()
            };
            // Who reported the need, so the operators can call them (help with AI). Name and phone from the account
            var reporter = string.IsNullOrEmpty(need.OwnerId) ? null : await _userManager.FindByIdAsync(need.OwnerId);
            if (reporter != null)
            {
                var reporterName = $"{reporter.FirstName} {reporter.LastName}".Trim();
                viewModel.ReportedByName = reporterName.Length > 0 ? reporterName : reporter.Email;
                viewModel.ReportedByPhone = reporter.PhoneNumber;
            }
            ViewData["Log"] = _resourceNeedRepository.GetLog(id.Value);
            ViewData["Updates"] = _resourceNeedRepository.GetUpdates(id.Value); // "Info til innbyggere"
            viewModel.Lines = await _linesBuilder.BuildAsync(need, viewModel.Items);
            return View(viewModel);
        }

        /// <summary>
        /// Lists authorized resource needs for the selected region. 
        /// List of needs: only those the user is allowed to see - Docs: Resource-based authorization.
        /// ?region=Kristiansand: only that kommune, ?region=alle all of Norway (the area picker, the same as on Oversikt)
        /// </summary>
        /// <remarks>Resource needs are ordered with active needs first and newest needs first.
        /// Authorization is evaluated for each resource need before it is included.</remarks>
        /// <param name="region">The region used to filter resource needs, or <c>null</c> to use the saved region.</param>
        /// <returns>A view containing the authorized resource needs and region picker data.</returns>
        public async Task<IActionResult> List(string? region = null)
        {
            var model = new List<ResourceNeedViewModel>();
            region = RegionList.Chosen(Request, region); // the saved area first, the same as on Oversikt
            var allNeeds = _resourceNeedRepository.GetAll();

            // Active first, newest first
            foreach (var r in allNeeds
                         .Where(r => RegionList.InRegion(RegionList.PlaceOf(r.Municipality, r.City), region))
                         .OrderBy(r => r.ClosedAt != null)
                         .ThenByDescending(r => r.CreatedAt))
            {
                var authorizationResult = await _authorizationService.AuthorizeAsync(User, r, ResourceNeedOperations.Read);
                if (authorizationResult.Succeeded)
                {
                    var requests = _requestRepository.GetForNeed(r.Id);
                    var (covered, quantity) = NeedStatusRules.Coverage(r, requests);
                    model.Add(new ResourceNeedViewModel
                    {
                        Id = r.Id,
                        Name = r.Name,
                        Description = r.Description,
                        Type = r.Type,
                        Urgency = r.Urgency,
                        NeededFrom = r.NeededFrom,
                        ClosedAt = r.ClosedAt,
                        Status = NeedStatusRules.For(r, requests),
                        Covered = covered,
                        Quantity = quantity,
                        OutCount = requests.Count(x => x.Status == RequestStatus.Godtatt && x.ReturnedAt == null),
                        CreatedAt = r.CreatedAt,
                        City = r.City,
                        Municipality = r.Municipality,
                        Items = r.Items.ToList()
                    });
                }
            }

            // The area line at the top (Views/Shared/_RegionPicker.cshtml)
            ViewData["RegionPicker"] = new RegionPickerViewModel
            {
                Region = region,
                Regions = RegionList.Build(allNeeds, _resourceRepository.GetAll()),
                Url = Url.Action(nameof(List))!,
                Compact = true
            };
            return View(model);
        }

        /// <summary>
        /// Returns active resource needs with location and item information.
        ///  The main map: active needs as circles with how many things are needed - Docs: Return JSON from a controller action
        /// https://learn.microsoft.com/aspnet/core/web-api/action-return-types
        /// </summary>
        /// <returns>A JSON result containing authorized, active resource needs that have latitude and longitude coordinates.</returns>
        [HttpGet]
        public async Task<IActionResult> MapResourceNeeds()
        {
            var needs = new List<object>();

            foreach (var r in _resourceNeedRepository.GetAll().Where(r => r.ClosedAt == null))
            {
                var authorizationResult = await _authorizationService
                    .AuthorizeAsync(User, r, ResourceNeedOperations.Read);

                if (authorizationResult.Succeeded && r.Latitude != null && r.Longitude != null)
                {
                    needs.Add(new
                    {
                        id = r.Id,
                        name = r.Name,
                        urgency = r.Urgency.ToString(),
                        radiusKm = r.RadiusKm,
                        neededFrom = r.NeededFrom,
                        latitude = r.Latitude,
                        longitude = r.Longitude,
                        count = r.Items.Sum(item => item.Quantity),
                        items = r.Items.Select(item => new { type = item.Type, quantity = item.Quantity })
                    });
                }
            }

            return Json(needs);
        }
    }
}