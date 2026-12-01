using Heimevernet_Prosjekt.DataAccess;
using Heimevernet_Prosjekt.Models;
using Heimevernet_Prosjekt.Models.Entities;
using Heimevernet_Prosjekt.Models.ViewModels.ResourceNeed;
using Heimevernet_Prosjekt.Security.Authorization;
using Heimevernet_Prosjekt.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace Heimevernet_Prosjekt.Controllers
{
    // The need itself (help with AI): "Meld behov", "Rediger", "Avslutt" and delete.
    // The requests are in NeedRequestController, "Info til innbyggere" in NeedUpdateController
    // Needs are the operators' work: only admin and operator - Docs: Role-based authorization
    // https://learn.microsoft.com/aspnet/core/security/authorization/roles
    // [ValidateAntiForgeryToken] on all POST methods - Docs: Prevent Cross-Site Request Forgery (XSRF/CSRF) attacks
    // https://learn.microsoft.com/aspnet/core/security/anti-request-forgery
    [Authorize(Roles = RoleNames.Admin + "," + RoleNames.Operator)]
    public class ResourceNeedHandlerController : NeedControllerBase
    {
        private readonly IResourceTypeRepository _typeRepository;
        private readonly IResourceRequestRepository _requestRepository;

        // Times in the form are Norwegian time; they are saved as UTC like CreatedAt - Docs: Converting times between time zones
        // https://learn.microsoft.com/dotnet/standard/datetime/converting-between-time-zones
        private static readonly TimeZoneInfo Oslo = TimeZoneInfo.FindSystemTimeZoneById("Europe/Oslo");

        /// <summary>
        /// Initializes a new instance of the ResourceNeedHandlerController class.
        /// </summary>
        /// <param name="resourceNeedRepository">The repository for managing resource needs.</param>
        /// <param name="typeRepository">The repository for managing resource types.</param>
        /// <param name="authorizationService">The service for performing authorization checks.</param>
        /// <param name="requestRepository">The repository for managing resource requests.</param>
        /// <param name="resourceRepository">The repository for managing resources.</param>
        /// <param name="userManager">The manager for managing application users.</param>
        /// <param name="emailSender">The service for sending email messages.</param>
        public ResourceNeedHandlerController(
            IResourceNeedRepository resourceNeedRepository,
            IResourceTypeRepository typeRepository,
            IAuthorizationService authorizationService,
            IResourceRequestRepository requestRepository)
            : base(resourceNeedRepository, authorizationService)
        {
            _typeRepository = typeRepository;
            _requestRepository = requestRepository;
        }

        // The list is on the Behov page
        [HttpGet]
        public IActionResult Index()
        {
            return RedirectToAction("List", "ResourceNeed");
        }

        /// <summary>
        /// Displays the form for creating a report need.
        /// "Meld behov". From the map, place and radius come in the address (?lat=..&lng=..&radius=..).
        /// It always starts as a new need; the yellow box only suggests an active need nearby.
        /// ?add=5 («+ Legg til mer» on the need page): adds to that need from the start (help with AI)
        /// Docs: https://learn.microsoft.com/aspnet/core/mvc/models/model-binding
        /// </summary>
        /// <param name="lat">The optional latitude for the report need location.</param>
        /// <param name="lng">The optional longitude for the report need location.</param>
        /// <param name="radius">The optional search radius in kilometers. Defaults to 2 when null or not positive.</param>
        /// <param name="add">The optional identifier of an existing need to associate with the report.</param>
        /// <returns>A view containing the initialized report need model.</returns>
        [HttpGet]
        public IActionResult Create(double? lat, double? lng, double? radius, int? add)
        {
            LoadTypes();
            var model = new ReportNeedViewModel
            {
                Latitude = lat,
                Longitude = lng,
                RadiusKm = radius is > 0 ? radius.Value : 2,
                ExistingNeedId = add
            };
            return View(model);
        }

        /// <summary>
        /// Creates a new resource need with its items or adds items to an existing active need.
        /// </summary>
        /// <param name="model">The resource need and item details to validate and create or add.</param>
        /// <returns>A view containing the model when validation fails, a forbidden result when the user is not authorized to
        /// update the existing need, or a completion or redirect result after the operation succeeds.</returns>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(ReportNeedViewModel model)
        {
            ValidateNeed(model);
            CleanMeeting(model);

            // "Legg til i ...": the need must exist, be active and the user must be allowed to change it
            ResourceNeed? existing = null;
            if (model.ExistingNeedId != null)
            {
                existing = _resourceNeedRepository.GetById(model.ExistingNeedId.Value);
                if (existing == null || existing.ClosedAt != null)
                {
                    ModelState.AddModelError(string.Empty, "Behovet finnes ikke lenger eller er avsluttet. Velg «Nytt behov».");
                }
                else
                {
                    var canUpdate = await _authorizationService.AuthorizeAsync(User, existing, ResourceNeedOperations.Update);
                    if (!canUpdate.Succeeded)
                    {
                        return Forbid();
                    }
                }
            }

            if (!ModelState.IsValid)
            {
                LoadTypes();
                return View(model);
            }

            if (existing != null)
            {
                _resourceNeedRepository.AddItems(existing.Id, model.Lines);
                TempData["Message"] = $"{CountText(model.Lines)} lagt til i «{existing.Name}»: {Summary(model.Lines)}.";
                Log(existing.Id, $"La til {Summary(model.Lines)}");
                return DoneOrRedirect(existing.Id);
            }

            // New need: times to UTC, Akutt has no "from" (it is now)
            if (model.Urgency == NeedUrgency.Akutt)
            {
                model.NeededFrom = null;
            }
            model.NeededFrom = ToUtc(model.NeededFrom);
            model.NeededTo = ToUtc(model.NeededTo);

            var ownerId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
            var need = _resourceNeedRepository.CreateWithItems(model, ownerId);

            TempData["Message"] = $"«{need.Name}» er meldt med {CountText(model.Lines)}: {Summary(model.Lines)}.";
            Log(need.Id, $"Meldte behovet ({need.Urgency}): {Summary(model.Lines)}");
            if (!string.IsNullOrEmpty(need.MeetingPointName))
            {
                Log(need.Id, $"Satte kontaktpunkt: {need.MeetingPointName}");
            }
            // «+ Info til innbyggere» in the form: published as the first update, so the need is on the front page at once (help with AI)
            var publicText = model.PublicText?.Trim();
            if (!string.IsNullOrEmpty(publicText))
            {
                if (publicText.Length > 300) publicText = publicText[..300];
                _resourceNeedRepository.SetUpdate(need.Id, ownerId, User.Identity?.Name ?? "Ukjent", publicText);
                Log(need.Id, $"Publiserte info til innbyggere: «{publicText}»");
            }
            return DoneOrRedirect(need.Id);
        }

        /// <summary>
        /// Retrieves active resource needs near the specified coordinates.
        /// Asked by the form when a place is chosen: active needs whose circle contains the point (for the orange box)
        /// Docs: Return JSON from a controller action - https://learn.microsoft.com/aspnet/core/web-api/action-return-types
        /// </summary>
        /// <param name="lat">The latitude in degrees.</param>
        /// <param name="lng">The longitude in degrees.</param>
        /// <returns>A JSON response containing active resource needs and their distances from the specified coordinates.</returns>
        [HttpGet]
        public IActionResult ActiveAt(double lat, double lng)
        {
            var needs = _resourceNeedRepository.GetActiveAt(lat, lng)
                .Select(need => new
                {
                    id = need.Id,
                    name = need.Name,
                    urgency = need.Urgency.ToString(),
                    distanceKm = Math.Round(GeoDistance.DistanceInKm(new Coordinate(lat, lng), new Coordinate(need.Latitude!.Value, need.Longitude!.Value)), 1),
                    items = need.Items.Select(item => new { type = item.Type, quantity = item.Quantity })
                });
            return Json(needs);
        }

        // "Rediger": the same form as "Meld behov", filled in. Lines with requests are locked (help with AI)
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var need = _resourceNeedRepository.GetWithItems(id);
            if (need == null)
            {
                return NotFound();
            }
            // Docs: Resource-based authorization
            var canUpdate = await _authorizationService.AuthorizeAsync(User, need, ResourceNeedOperations.Update);
            if (!canUpdate.Succeeded)
            {
                return Forbid();
            }
            if (need.ClosedAt != null)
            {
                TempData["Error"] = "Et avsluttet behov kan ikke endres.";
                return RedirectToAction("Index", "ResourceNeed", new { id });
            }

            var requests = _requestRepository.GetForNeed(id);
            var model = new ReportNeedViewModel
            {
                EditNeedId = need.Id,
                Name = need.Name,
                Description = need.Description,
                Urgency = need.Urgency,
                RadiusKm = need.RadiusKm,
                Address = need.Address,
                ZipCode = need.ZipCode,
                City = need.City,
                Municipality = need.Municipality,
                Latitude = need.Latitude,
                Longitude = need.Longitude,
                NeededFrom = ToOslo(need.NeededFrom),
                NeededTo = ToOslo(need.NeededTo),
                MeetingPointName = need.MeetingPointName,
                MeetingLatitude = need.MeetingLatitude,
                MeetingLongitude = need.MeetingLongitude,
                Lines = need.Items.Select(item => new NeedLineInput
                {
                    ItemId = item.Id,
                    Type = item.Type,
                    Quantity = item.Quantity,
                    Accepted = requests.Count(r => r.ResourceNeedItemId == item.Id && r.Status == RequestStatus.Godtatt),
                    HasRequests = requests.Any(r => r.ResourceNeedItemId == item.Id)
                }).ToList()
            };

            LoadTypes();
            return View("Create", model);
        }

        /// <summary>
        /// "Rediger": the same form as "Meld behov", filled in. Lines with requests are locked (help with AI)
        /// </summary>
        /// <param name="model">The data used to update the resource need.</param>
        /// <returns>An action result that indicates whether the request was invalid, the resource was not found, the user is
        /// unauthorized, the need is closed, validation failed, or the update succeeded.</returns>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(ReportNeedViewModel model)
        {
            if (model.EditNeedId == null)
            {
                return BadRequest();
            }
            var need = _resourceNeedRepository.GetById(model.EditNeedId.Value);
            if (need == null)
            {
                return NotFound();
            }
            var canUpdate = await _authorizationService.AuthorizeAsync(User, need, ResourceNeedOperations.Update);
            if (!canUpdate.Succeeded)
            {
                return Forbid();
            }
            if (need.ClosedAt != null)
            {
                TempData["Error"] = "Et avsluttet behov kan ikke endres.";
                return BackToNeed(need.Id);
            }

            // Same rules as "Meld behov" (name, place, time, types)
            model.ExistingNeedId = null;
            ValidateNeed(model);
            if (!ModelState.IsValid)
            {
                LoadTypes();
                return View("Create", model);
            }

            if (model.Urgency == NeedUrgency.Akutt)
            {
                model.NeededFrom = null;
            }
            model.NeededFrom = ToUtc(model.NeededFrom);
            model.NeededTo = ToUtc(model.NeededTo);

            var oldMeeting = need.MeetingPointName ?? string.Empty;
            _resourceNeedRepository.UpdateWithItems(need.Id, model);
            if (oldMeeting != (model.MeetingPointName ?? string.Empty))
            {
                Log(need.Id, string.IsNullOrEmpty(model.MeetingPointName) ? "Fjernet kontaktpunktet" : $"Endret kontaktpunkt: {model.MeetingPointName}");
            }
            TempData["Message"] = "Endringene er lagret.";
            Log(need.Id, $"Endret behovet: {Summary(model.Lines)}");
            return BackToNeed(need.Id); // in the side panel it stays in the panel, without menu and a second map (help with AI)
        }

        /// <summary>
        /// Deletes the specified resource need.
        /// </summary>
        /// <param name="id">The identifier of the resource need to delete.</param>
        /// <returns>A not-found result if the resource need does not exist, a forbidden result if deletion is unauthorized, or a
        /// redirect to the resource need list after successful deletion.</returns>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Delete(int id)
        {
            var resource = _resourceNeedRepository.GetById(id);
            if (resource == null)
            {
                return NotFound();
            }
            // Docs: Resource-based authorization
            var authorizationResult = await _authorizationService.AuthorizeAsync(User, resource, ResourceNeedOperations.Delete);
            if (!authorizationResult.Succeeded)
            {
                return Forbid();
            }
            var success = _resourceNeedRepository.Delete(id);
            if (!success)
            {
                return NotFound();
            }
            Log(id, "Slettet behovet");

            // Back to the Behov list (it went to the resource list before)
            return RedirectToAction("List", "ResourceNeed");
        }

        // Close the need. The operator must write why, and the reason is saved in the log
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Close(int needId, string? closeNote)
        {
            closeNote = closeNote?.Trim();
            if (string.IsNullOrEmpty(closeNote))
            {
                TempData["Error"] = "Skriv hvorfor behovet avsluttes.";
                return BackToNeed(needId);
            }
            if (closeNote.Length > 400)
            {
                closeNote = closeNote[..400];
            }

            if (_resourceNeedRepository.Close(needId))
            {
                TempData["Message"] = "Behovet er avsluttet. Forespørsler som ventet på svar er trukket tilbake.";
                Log(needId, $"Avsluttet behovet: «{closeNote}»");
            }
            else
            {
                TempData["Error"] = "Behovet finnes ikke, eller er allerede avsluttet.";
            }

            return BackToNeed(needId);
        }

        // Rules that depend on each other, so they can't be attributes on the ViewModel - Docs: Model validation
        // https://learn.microsoft.com/aspnet/core/mvc/models/validation
        private void ValidateNeed(ReportNeedViewModel model)
        {
            if (model.Lines.Count == 0)
            {
                ModelState.AddModelError(string.Empty, "Legg til minst én ting som trengs.");
            }

            for (var i = 0; i < model.Lines.Count; i++)
            {
                if (!string.IsNullOrWhiteSpace(model.Lines[i].Type) && !_typeRepository.Exists(model.Lines[i].Type))
                {
                    // Shown at the top of the form (the line itself has no place for errors), with the name so you know which one (help with AI)
                    // Docs: https://learn.microsoft.com/aspnet/core/mvc/models/validation
                    ModelState.AddModelError(string.Empty, $"«{model.Lines[i].Type}» finnes ikke lenger som ressurstype. Fjern den med ✕ og legg til en annen.");
                }
            }

            // Adding to an existing need: name, place and time come from that need
            if (model.ExistingNeedId != null)
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(model.Name))
            {
                ModelState.AddModelError(nameof(model.Name), "Skriv inn et navn.");
            }
            if (model.Latitude == null || model.Longitude == null)
            {
                ModelState.AddModelError(string.Empty, "Velg et sted: klikk i kartet, søk en adresse eller bruk «Bruk min posisjon».");
            }
            if (model.Urgency == NeedUrgency.Planlagt && model.NeededFrom == null)
            {
                ModelState.AddModelError(nameof(model.NeededFrom), "Velg når det trengs fra.");
            }
            if (model.NeededFrom != null && model.NeededTo != null && model.NeededTo < model.NeededFrom)
            {
                ModelState.AddModelError(nameof(model.NeededTo), "«Til» må være etter «Fra».");
            }
        }

        /// <summary>
        /// Cleans and normalizes meeting point data: Kontaktpunkt: half a position is removed, and a place without a name is called "Kontaktpunkt" (help with AI)
        /// </summary>
        /// <param name="model">The meeting data to clean.</param>
        private static void CleanMeeting(ReportNeedViewModel model)
        {
            model.MeetingPointName = model.MeetingPointName?.Trim();
            if (model.MeetingLatitude == null || model.MeetingLongitude == null)
            {
                model.MeetingLatitude = null;
                model.MeetingLongitude = null;
            }
            if (string.IsNullOrEmpty(model.MeetingPointName) && model.MeetingLatitude != null)
            {
                model.MeetingPointName = "Kontaktpunkt";
            }
        }

        /// <summary>
        /// Loads resource types, categorized types, and the six most popular types into view data.
        /// The types for the dropdowns and chips, same list as resources ("Annet" last)
        /// </summary>
        /// <remarks>Excludes categories without types and uses the category icon when a type does not
        /// have its own icon.</remarks>
        private void LoadTypes()
        {
            ViewData["ResourceTypes"] = _typeRepository.GetAll();
            // The categories with their types and icons, for "Legg til ressurs" (the same as in "Ny ressurs")
            ViewData["TypeCategories"] = _typeRepository.GetCategories()
                .Where(category => category.Types.Count > 0)
                .Select(category => new {
                    name = category.Name,
                    icon = category.Icon,
                    types = category.Types.Select(type => new { name = type.Name, icon = type.Icon ?? category.Icon })
                })
                .ToList();
            // "Ofte brukt": the 6 types used most in needs. need-form.js fills up with a fixed list while there are few needs
            ViewData["PopularTypes"] = _resourceNeedRepository.GetPopularTypes(6);
        }

        /// <summary>
        /// Converts Norwegian local time to UTC.
        /// </summary>
        /// <remarks>The input is interpreted using the Oslo time zone.</remarks>
        /// <param name="norwegianTime">The Norwegian local time to convert, or `null`.</param>
        /// <returns>The UTC equivalent of `norwegianTime`, or `null` if `norwegianTime` is `null`.</returns>
        private static DateTime? ToUtc(DateTime? norwegianTime)
        {
            return norwegianTime == null
                ? null
                : TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(norwegianTime.Value, DateTimeKind.Unspecified), Oslo);
        }

        /// <summary>
        /// The other way: saved UTC to Norwegian time for the form
        /// </summary>
        /// <param name="utc">The UTC date and time to convert.</param>
        /// <returns>The date and time converted to Oslo time, or null if <paramref name="utc"/> is null.</returns>
        private static DateTime? ToOslo(DateTime? utc)
        {
            return utc == null ? null : TimeZoneInfo.ConvertTimeFromUtc(utc.Value, Oslo);
        }

        /// <summary>
        /// Counts the input lines and returns the count formatted as text.
        /// "1 behov" / "3 behov" (same word in singular and plural)
        /// </summary>
        /// <param name="lines">The lines to count.</param>
        /// <returns>A string containing the number of lines followed by "behov".</returns>
        private static string CountText(List<NeedLineInput> lines)
        {
            return $"{lines.Count} behov";
        }

        /// <summary>
        /// Creates a comma-separated summary of the specified need lines.
        /// "1 × Husly og bygg, 2 × Motoriserte kjøretøy" for the green message
        /// </summary>
        /// <param name="lines">The need lines to summarize.</param>
        /// <returns>A comma-separated summary containing each line's quantity and type.</returns>
        private static string Summary(List<NeedLineInput> lines)
        {
            return string.Join(", ", lines.Select(line => $"{line.Quantity} × {line.Type}"));
        }

        // After saving: normally go to the need's page. From the side panel on the map (embed=1),
        // tell the map instead, so it can open the new need in the panel and draw its circle (help with AI)
        // Docs: Window.postMessage (MDN) - https://developer.mozilla.org/docs/Web/API/Window/postMessage
        private IActionResult DoneOrRedirect(int needId)
        {
            if (Request.HasFormContentType && Request.Form["embed"] == "1")
            {
                TempData.Remove("Message");
                var url = Url.Action("Index", "ResourceNeed", new { id = needId });
                var need = _resourceNeedRepository.GetById(needId);
                var lat = need?.Latitude?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "null";
                var lng = need?.Longitude?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "null";
                return Content(
                    $"<script>parent.postMessage({{ type: 'need-created', id: {needId}, url: '{url}', lat: {lat}, lng: {lng} }}, location.origin);</script>",
                    "text/html");
            }
            return BackToNeed(needId);
        }
    }
}
