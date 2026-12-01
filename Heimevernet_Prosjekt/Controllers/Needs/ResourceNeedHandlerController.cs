using Heimevernet_Prosjekt.DataAccess;
using Heimevernet_Prosjekt.Models.ViewModels.ResourceNeed;
using Heimevernet_Prosjekt.Security.Authorization;
using Heimevernet_Prosjekt.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Heimevernet_Prosjekt.Models;
using Heimevernet_Prosjekt.Models.Entities;



namespace Heimevernet_Prosjekt.Controllers
{
    /// <summary>
    /// Provides actions for creating, managing, and fulfilling resource needs.
    /// </summary>
    /// <remarks>Access is restricted to administrators and operators.</remarks>
    // Needs are the operators' work: only admin and operator - Docs: Role-based authorization
    // https://learn.microsoft.com/aspnet/core/security/authorization/roles
    // [ValidateAntiForgeryToken] on all POST methods - Docs: Prevent Cross-Site Request Forgery (XSRF/CSRF) attacks
    // https://learn.microsoft.com/aspnet/core/security/anti-request-forgery
    [Authorize(Roles = RoleNames.Admin + "," + RoleNames.Operator)]
    public class ResourceNeedHandlerController : Controller
    {
        private readonly IResourceNeedRepository _resourceNeedRepository;
        private readonly IResourceTypeRepository _typeRepository;
        private readonly IAuthorizationService _authorizationService;
        private readonly IResourceRequestRepository _requestRepository;
        private readonly IResourceRepository _resourceRepository;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IEmailSender _emailSender;


        /// <summary>
        /// Provides time zone information for Oslo, Norway.
        /// </summary>
        /// <remarks>Form times use Norwegian time and are stored as UTC.</remarks>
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
            IResourceRequestRepository requestRepository,
            IResourceRepository resourceRepository,
            UserManager<ApplicationUser> userManager,
            IEmailSender emailSender)
        {
            _resourceNeedRepository = resourceNeedRepository;
            _typeRepository = typeRepository;
            _authorizationService = authorizationService;
            _requestRepository = requestRepository;
            _resourceRepository = resourceRepository;
            _userManager = userManager;
            _emailSender = emailSender;
        }

        /// <summary>
        /// Redirects to the resource need list.The list is on the Behov page
        /// </summary>
        /// <returns>A redirect result to the resource need list.</returns>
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

        /// <summary>
        /// The deadlines the form can choose (minutes): 30 min, 1 h, 3 h, 1 day, 2 days
        /// </summary>
        private static readonly int[] AnswerMinutes = { 30, 60, 180, 1440, 2880 };

        /// <summary>
        /// Sends resource requests for the selected items.
        /// "Send forespørsler" on the need page: all ticked resources on all lines, sent in one go (help with AI)
        /// Each tick is "lineId:resourceId", so one list can hold choices for several lines
        /// </summary>
        /// <param name="needId">The identifier of the resource need.</param>
        /// <param name="picks">The selected resource item and quantity pairs.</param>
        /// <param name="answerMinutes">The requested response deadline in minutes.</param>
        /// <returns>An action result that redirects to the resource need, or returns a not-found or forbidden result.</returns>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SendRequests(int needId, List<string> picks, int answerMinutes)
        {
            var need = _resourceNeedRepository.GetWithItems(needId);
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

            // Only lines that belong to this need
            var lineIds = need.Items.Select(item => item.Id).ToHashSet();
            var byLine = picks
                .Select(pick => pick.Split(':'))
                .Where(parts => parts.Length == 2
                                && int.TryParse(parts[0], out var lineId) && lineIds.Contains(lineId)
                                && int.TryParse(parts[1], out _))
                .GroupBy(parts => int.Parse(parts[0]), parts => int.Parse(parts[1]))
                .ToList();

            if (need.ClosedAt != null)
            {
                TempData["Error"] = "Behovet er avsluttet.";
            }
            else if (byLine.Count == 0)
            {
                TempData["Error"] = "Velg minst én ressurs.";
            }
            else
            {
                // A changed form can't choose its own deadline
                if (!AnswerMinutes.Contains(answerMinutes))
                {
                    answerMinutes = need.Urgency == NeedUrgency.Akutt ? 30 : 1440;
                }

                var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
                var answerBy = DateTime.UtcNow.AddMinutes(answerMinutes);
                var sentIds = byLine.SelectMany(line => _requestRepository.Create(line.Key, line, userId, answerBy)).ToList();
                await NotifyOwnersAsync(need, sentIds);

                TempData["Message"] = sentIds.Count == 1 ? "1 forespørsel sendt." : $"{sentIds.Count} forespørsler sendt.";
                if (sentIds.Count > 0)
                {
                    var names = sentIds.Select(id => _resourceRepository.GetById(id)?.Name ?? $"#{id}");
                    Log(needId, $"Sendte forespørsel til {string.Join(", ", names)} (svarfrist {answerMinutes} min)");
                }
            }

            return BackToNeed(needId);
        }

        // One e-mail per request, with a link to "Mine forespørsler" - Docs: Account confirmation and password recovery (IEmailSender)
        // https://learn.microsoft.com/aspnet/core/security/authentication/accconfirm
        private async Task NotifyOwnersAsync(ResourceNeed need, IEnumerable<int> resourceIds)
        {
            var link = Url.Action("Mine", "ResourceRequest", null, Request.Scheme);
            var when = need.Urgency == NeedUrgency.Akutt ? "Det trengs nå." : "Det er et planlagt behov.";
            var html = HtmlEncoder.Default;
            // Where to deliver or meet: the kontaktpunkt, or the need's address (help with AI)
            var where = !string.IsNullOrEmpty(need.MeetingPointName)
                ? $"Kontaktpunkt: {need.MeetingPointName}"
                : string.Join(", ", new[] { need.Address, need.City }.Where(s => !string.IsNullOrWhiteSpace(s)));

            foreach (var resourceId in resourceIds)
            {
                var resource = _resourceRepository.GetById(resourceId);
                if (resource == null || string.IsNullOrEmpty(resource.OwnerId)) continue;

                var owner = await _userManager.FindByIdAsync(resource.OwnerId);
                if (owner == null || string.IsNullOrEmpty(owner.Email)) continue;

                try
                {
                    await _emailSender.SendEmailAsync(
                        owner.Email,
                        $"Forespørsel: {resource.Name} trengs – {need.Name}",
                        $"<p>Hei!</p>" +
                        $"<p>Heimevernet spør om <strong>{html.Encode(resource.Name)}</strong> kan hjelpe til «{html.Encode(need.Name)}». {when}</p>" +
                                                (string.IsNullOrEmpty(where) ? "" : $"<p>📍 {html.Encode(where)}</p>") +
                        $"<p><a href=\"{link}\">Svar her</a>: ja, jeg leverer / ja, må hentes / nei.</p>");
                }
                catch
                {
                    // The request is saved anyway, and the owner also sees it under 🔔 in the app
                }
            }
        }

        // The buttons on each request sit in the big form on the need page and use formaction,
        // so their value is "requestId:choice" (help with AI) - Docs: formaction (MDN)
        // https://developer.mozilla.org/docs/Web/HTML/Element/button#formaction
        private static readonly int[] ExtendMinutes = { 30, 60 };

        /// <summary>
        /// Records a phone response for a request.
        ///  "Eieren svarte på telefon": "ja" ("leverer" / "hentes") or "nei"
        /// </summary>
        /// <param name="needId">The identifier of the need associated with the request.</param>
        /// <param name="phoneAnswer">The phone response, including the request identifier and delivery choice.</param>
        /// <returns>An action result that returns a bad request for invalid input or redirects to the need after recording the
        /// response.</returns>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ConfirmByPhone(int needId, string phoneAnswer)
        {
            if (!TryParsePair(phoneAnswer, out var requestId, out var choice)
                || choice is not ("leverer" or "hentes" or "nei"))
            {
                return BadRequest();
            }

            var denied = await CheckRequestAsync(needId, requestId);
            if (denied != null)
            {
                return denied;
            }

            var yes = choice != "nei";
            DeliveryMethod? delivery = choice == "hentes" ? DeliveryMethod.Hentes
                : choice == "leverer" ? DeliveryMethod.Leverer
                : null;

            var result = _requestRepository.ConfirmByPhone(requestId, yes, delivery);
            if (result == AnswerResult.Accepted)
            {
                TempData["Message"] = "Registrert: eieren sa ja på telefon.";
                Log(needId, $"Registrerte telefonsvar JA ({choice}) for {RequestName(needId, requestId)}");
            }
            else if (result == AnswerResult.Declined)
            {
                TempData["Message"] = "Registrert: eieren sa nei på telefon.";
                Log(needId, $"Registrerte telefonsvar NEI for {RequestName(needId, requestId)}");
            }
            else if (result == AnswerResult.AlreadyCovered)
            {
                TempData["Error"] = "Behovet var allerede dekket. Forespørselen er satt til «Ikke lenger nødvendig».";
            }
            else
            {
                TempData["Error"] = "Forespørselen er ikke åpen lenger.";
            }

            return BackToNeed(needId);
        }

        /// <summary>
        /// Reverts a telephone answer for a request.
        /// "↩︎ Angre": undo an answer the operator registered by phone (back to "Venter")
        /// </summary>
        /// <param name="needId">The identifier of the request.</param>
        /// <param name="undo">The identifier of the answer to revert.</param>
        /// <returns>An action result that redirects to the request.</returns>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UndoAnswer(int needId, int undo)
        {
            var denied = await CheckRequestAsync(needId, undo);
            if (denied != null)
            {
                return denied;
            }

            if (_requestRepository.Undo(undo))
            {
                TempData["Message"] = "Angret. Forespørselen venter på svar igjen.";
                Log(needId, $"Angret telefonsvar for {RequestName(needId, undo)}");
            }
            else
            {
                TempData["Error"] = "Kan bare angre svar som ble registrert på telefon.";
            }

            return BackToNeed(needId);
        }

        /// <summary>
        /// Cancels a request and returns to the associated need.
        /// "Trekk tilbake forespørselen" (waiting) / "Avbryt bekreftelsen" (accepted)
        /// </summary>
        /// <param name="needId">The identifier of the need associated with the request.</param>
        /// <param name="cancel">The identifier of the request to cancel.</param>
        /// <returns>An action result that redirects to the associated need.</returns>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CancelRequest(int needId, int cancel)
        {
            var denied = await CheckRequestAsync(needId, cancel);
            if (denied != null)
            {
                return denied;
            }

            if (_requestRepository.Cancel(cancel))
            {
                TempData["Message"] = "Forespørselen er avbrutt.";
                Log(needId, $"Avbrøt {RequestName(needId, cancel)}");
            }
            else
            {
                TempData["Error"] = "Forespørselen kan ikke avbrytes lenger.";
            }

            return BackToNeed(needId);
        }

        /// <summary>
        /// Marks an accepted request as delivered and redirects to the appropriate page.
        /// "📦 Levert": the resource has arrived. From Oversikt (back=overview) it goes back to Oversikt (help with AI)
        /// </summary>
        /// <param name="needId">The identifier of the resource need.</param>
        /// <param name="delivered">The identifier of the request to mark as delivered.</param>
        /// <returns>An action result that redirects to the overview or resource need page.</returns>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkDelivered(int needId, int delivered)
        {
            var denied = await CheckRequestAsync(needId, delivered);
            if (denied != null)
            {
                return denied;
            }

            var name = RequestName(needId, delivered);
            if (_requestRepository.MarkDelivered(delivered))
            {
                TempData["Message"] = $"{name} er markert som levert.";
                Log(needId, $"Markerte {name} som levert");
            }
            else
            {
                TempData["Error"] = "Kan bare markere godtatte forespørsler som levert.";
            }

            if (Request.HasFormContentType && Request.Form["back"] == "overview")
            {
                return RedirectToAction("Overview", "ResourceNeed");
            }
            return BackToNeed(needId);
        }

        /// <summary>
        /// "Marker som levert tilbake": the resource is back with the owner and becomes free again
        /// </summary>
        /// <param name="needId">The identifier of the request.</param>
        /// <param name="returned">The identifier of the resource marked as returned.</param>
        /// <returns>An action result that redirects back to the request.</returns>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkReturned(int needId, int returned)
        {
            var denied = await CheckRequestAsync(needId, returned);
            if (denied != null)
            {
                return denied;
            }

            if (_requestRepository.MarkReturned(returned))
            {
                TempData["Message"] = "Markert som levert tilbake. Ressursen er ledig igjen.";
                Log(needId, $"Markerte {RequestName(needId, returned)} som levert tilbake");
            }
            else
            {
                TempData["Error"] = "Ressursen er allerede levert tilbake.";
            }

            return BackToNeed(needId);
        }

        /// <summary>
        /// "Marker alle" in «↩︎ Lever tilbake» on a closed need: every accepted resource that is still out (help with AI)
        /// </summary>
        /// <param name="needId">The identifier of the resource need.</param>
        /// <returns>An action result that indicates whether the request was denied, the need was not found, or the user was
        /// redirected back to the need.</returns>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkAllReturned(int needId)
        {
            var need = _resourceNeedRepository.GetById(needId);
            if (need == null)
            {
                return NotFound();
            }
            var canUpdate = await _authorizationService.AuthorizeAsync(User, need, ResourceNeedOperations.Update);
            if (!canUpdate.Succeeded)
            {
                return Forbid();
            }

            var names = new List<string>();
            foreach (var r in _requestRepository.GetForNeed(needId).Where(r => r.Status == RequestStatus.Godtatt && r.ReturnedAt == null))
            {
                if (_requestRepository.MarkReturned(r.Id))
                {
                    names.Add(_resourceRepository.GetById(r.ResourceId)?.Name ?? $"#{r.ResourceId}");
                }
            }

            if (names.Count == 0)
            {
                TempData["Error"] = "Alt er allerede levert tilbake.";
            }
            else
            {
                TempData["Message"] = names.Count == 1 ? "1 ressurs er markert som levert tilbake." : $"{names.Count} ressurser er markert som levert tilbake.";
                Log(needId, $"Markerte alle som levert tilbake: {string.Join(", ", names)}");
            }
            return BackToNeed(needId);
        }

        /// <summary>
        /// Close the need. The operator must write why, and the reason is saved in the log
        /// </summary>
        /// <remarks>The closing note is trimmed and limited to 400 characters. A resource need that
        /// cannot be found or has already been closed is not modified.</remarks>
        /// <param name="needId">The identifier of the resource need to close.</param>
        /// <param name="closeNote">The note explaining why the resource need is being closed.</param>
        /// <returns>An action result that redirects to the resource need.</returns>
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

        /// <summary>
        /// Extends the response deadline for a request.
        /// "+30 min / +1 t": more time to answer
        /// </summary>
        /// <param name="needId">The identifier of the need associated with the request.</param>
        /// <param name="extend">The encoded request identifier and extension duration.</param>
        /// <returns>An action result that redirects to the need or returns an error response.</returns>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ExtendDeadline(int needId, string extend)
        {
            if (!TryParsePair(extend, out var requestId, out var choice)
                || !int.TryParse(choice, out var minutes) || !ExtendMinutes.Contains(minutes))
            {
                return BadRequest();
            }

            var denied = await CheckRequestAsync(needId, requestId);
            if (denied != null)
            {
                return denied;
            }

            if (_requestRepository.Extend(requestId, minutes))
            {
                TempData["Message"] = minutes == 60 ? "Fristen er forlenget med 1 time." : "Fristen er forlenget med 30 min.";
                Log(needId, $"Ga +{minutes} min svarfrist til {RequestName(needId, requestId)}");
            }
            else
            {
                TempData["Error"] = "Forespørselen venter ikke på svar lenger.";
            }

            return BackToNeed(needId);
        }

        /// <summary>
        /// Publishes an update for the specified need.
        /// "Publiser" in "Info til innbyggere": a short public message, shown on the front page and the map (help with AI).
        /// One message per need: a new one replaces the old. «Angre» in the green message puts the old one back
        /// </summary>
        /// <param name="needId">The identifier of the need to update.</param>
        /// <param name="updateText">The update text to publish. The text is trimmed, limited to 300 characters, and must not be empty.</param>
        /// <returns>An action result that redirects to the need or returns an access-denied response.</returns>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> PublishUpdate(int needId, string? updateText)
        {
            var denied = await CheckNeedAsync(needId);
            if (denied != null)
            {
                return denied;
            }

            updateText = updateText?.Trim();
            if (string.IsNullOrEmpty(updateText))
            {
                TempData["Error"] = "Skriv en kort melding først.";
                return BackToNeed(needId);
            }
            if (updateText.Length > 300) updateText = updateText[..300];

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
            var previous = _resourceNeedRepository.SetUpdate(needId, userId, User.Identity?.Name ?? "Ukjent", updateText);
            TempData["Message"] = previous == null ? "Publisert på forsiden." : "Meldingen på forsiden er byttet.";
            TempData["UndoText"] = previous ?? string.Empty; // empty = «Angre» removes it again
            Log(needId, previous == null ? $"Publiserte info til innbyggere: «{updateText}»" : $"Byttet info til innbyggere: «{updateText}»");
            return BackToNeed(needId);
        }

        /// <summary>
        /// «Fjern» in "Info til innbyggere": the need is no longer on the front page (help with AI)
        /// </summary>
        /// <param name="needId">The identifier of the need.</param>
        /// <returns>An action result that redirects back to the need.</returns>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RemoveUpdate(int needId)
        {
            var denied = await CheckNeedAsync(needId);
            if (denied != null)
            {
                return denied;
            }

            var removed = _resourceNeedRepository.RemoveUpdates(needId);
            if (removed == null)
            {
                TempData["Error"] = "Ingenting er publisert.";
            }
            else
            {
                TempData["Message"] = "Fjernet fra forsiden.";
                TempData["UndoText"] = removed;
                Log(needId, $"Fjernet info til innbyggere: «{removed}»");
            }
            return BackToNeed(needId);
        }

        /// <summary>
        /// Restores or removes the previous public update for a need.
        /// «Angre» after Publiser or Fjern: puts back the text that was there before (empty = nothing was there)
        /// </summary>
        /// <param name="needId">The identifier of the need to update.</param>
        /// <param name="restoreText">The previous public update text to restore, or null or empty to remove the update.</param>
        /// <returns>An action result that returns to the need or indicates that access was denied.</returns>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UndoUpdate(int needId, string? restoreText)
        {
            var denied = await CheckNeedAsync(needId);
            if (denied != null)
            {
                return denied;
            }

            restoreText = restoreText?.Trim();
            if (string.IsNullOrEmpty(restoreText))
            {
                _resourceNeedRepository.RemoveUpdates(needId);
                TempData["Message"] = "Angret. Behovet er ikke på forsiden lenger.";
                Log(needId, "Angret: fjernet info til innbyggere");
            }
            else
            {
                if (restoreText.Length > 300) restoreText = restoreText[..300];
                var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
                _resourceNeedRepository.SetUpdate(needId, userId, User.Identity?.Name ?? "Ukjent", restoreText);
                TempData["Message"] = "Angret. Den forrige meldingen er tilbake på forsiden.";
                Log(needId, $"Angret: info til innbyggere er «{restoreText}» igjen");
            }
            return BackToNeed(needId);
        }

        /// <summary>
        /// Checks whether the specified resource need can be updated.
        /// The need must exist, be active, and the user must be allowed to change it
        /// </summary>
        /// <param name="needId">The identifier of the resource need to check.</param>
        /// <returns>A not-found, forbidden, or redirect result when the resource need cannot be updated; otherwise, `null`.</returns>
        private async Task<IActionResult?> CheckNeedAsync(int needId)
        {
            var need = _resourceNeedRepository.GetById(needId);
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
                TempData["Error"] = "Behovet er avsluttet.";
                return BackToNeed(needId);
            }
            return null;
        }
        /// <summary>
        /// The request must belong to this need, and the user must be allowed to change the need
        /// </summary>
        /// <param name="needId">The identifier of the resource need.</param>
        /// <param name="requestId">The identifier of the request.</param>
        /// <returns>A not-found or forbidden result when validation or authorization fails; otherwise, null.</returns>
        private async Task<IActionResult?> CheckRequestAsync(int needId, int requestId)
        {
            if (_requestRepository.GetNeedId(requestId) != needId)
            {
                return NotFound();
            }
            var need = _resourceNeedRepository.GetById(needId);
            if (need == null)
            {
                return NotFound();
            }
            var canUpdate = await _authorizationService.AuthorizeAsync(User, need, ResourceNeedOperations.Update);
            return canUpdate.Succeeded ? null : Forbid();
        }

        /// <summary>
        /// Parses a string containing an integer identifier and a remainder separated by a colon.
        /// "12:leverer" → 12 and "leverer"
        /// </summary>
        /// <param name="value">The string to parse.</param>
        /// <param name="id">When this method returns, contains the parsed integer identifier if parsing succeeds; otherwise, contains
        /// zero.</param>
        /// <param name="rest">When this method returns, contains the text after the colon if parsing succeeds; otherwise, contains an
        /// empty string.</param>
        /// <returns>true if value contains exactly one colon-separated integer and remainder; otherwise, false.</returns>
        private static bool TryParsePair(string? value, out int id, out string rest)
        {
            id = 0;
            rest = string.Empty;
            var parts = value?.Split(':');
            if (parts is not { Length: 2 } || !int.TryParse(parts[0], out id))
            {
                return false;
            }
            rest = parts[1];
            return true;
        }

        /// <summary>
        /// Displays the edit form for a resource need.
        /// "Rediger": the same form as "Meld behov", filled in. Lines with requests are locked (help with AI)
        /// </summary>
        /// <param name="id">The identifier of the resource need to edit.</param>
        /// <returns>An edit view, a not-found result, a forbidden result, or a redirect for a closed resource need.</returns>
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

        /// <summary>
        /// Validates the need and adds model state errors for missing or invalid values.
        /// Rules that depend on each other, so they can't be attributes on the ViewModel - Docs: Model validation
        /// https://learn.microsoft.com/aspnet/core/mvc/models/validation
        /// </summary>
        /// <remarks>Existing needs are validated only for lines and resource types; name, location, and
        /// scheduling values are validated for new needs.</remarks>
        /// <param name="model">The need model to validate.</param>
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
        /// <summary>
        /// Gets the formatted name of a request.
        /// "«traktor»" instead of "#11" in the log
        /// </summary>
        /// <param name="needId">The identifier of the need.</param>
        /// <param name="requestId">The identifier of the request.</param>
        /// <returns>The request name enclosed in guillemets, or a fallback containing the request identifier when the request or
        /// resource name is unavailable.</returns>
        private string RequestName(int needId, int requestId)
        {
            var request = _requestRepository.GetForNeed(needId).FirstOrDefault(r => r.Id == requestId);
            var name = request == null ? null : _resourceRepository.GetById(request.ResourceId)?.Name;
            return name != null ? $"«{name}»" : $"forespørsel #{requestId}";
        }

        /// <summary>
        /// Returns an embedded response that notifies the parent window when requested; otherwise redirects to the resource need.
        /// After saving: normally go to the need's page. From the side panel on the map (embed=1),
        /// tell the map instead, so it can open the new need in the panel and draw its circle (help with AI)
        /// Docs: Window.postMessage (MDN) - https://developer.mozilla.org/docs/Web/API/Window/postMessage
        /// </summary>
        /// <param name="needId">The identifier of the resource need.</param>
        /// <returns>An action result containing either an embedded notification script or a redirect to the resource need.</returns>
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
        /// <summary>
        /// Back to the need page. From the side panel on the map (embed=1) it stays in the panel (help with AI)
        /// </summary>
        /// <param name="needId">The identifier of the resource need.</param>
        /// <returns>An action result redirecting to the resource need.</returns>
        private IActionResult BackToNeed(int needId)
        {
            if (Request.HasFormContentType && Request.Form["embed"] == "1")
            {
                return RedirectToAction("Index", "ResourceNeed", new { id = needId, embed = 1 });
            }
            return RedirectToAction("Index", "ResourceNeed", new { id = needId });
        }

        /// <summary>
        /// Writes who did what in the need's log (who and when). The name is saved as text, so it stays if the user is deleted
        /// </summary>
        /// <param name="needId">The identifier of the resource need.</param>
        /// <param name="text">The text to log.</param>
        private void Log(int needId, string text)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
            var userName = User.Identity?.Name ?? "Ukjent";
            _resourceNeedRepository.AddLog(needId, userId, userName, text);
        }
    }
}
