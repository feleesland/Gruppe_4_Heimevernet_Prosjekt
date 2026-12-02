using Heimevernet_Prosjekt.DataAccess;
using Heimevernet_Prosjekt.Models.Entities;
using Heimevernet_Prosjekt.Security.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using System.Text.Encodings.Web;

namespace Heimevernet_Prosjekt.Controllers
{
    /// <summary>
    /// Provides administrative operations for sending and managing resource requests associated with resource needs.
    /// The requests to owners on a need page (help with AI): send, the answer on the phone, more time, cancel,
    /// delivered and returned. The owner's own answers are in ResourceRequestController ("Mine forespørsler")
    /// Needs are the operators' work: only admin and operator - Docs: Role-based authorization
    /// https://learn.microsoft.com/aspnet/core/security/authorization/roles
    /// [ValidateAntiForgeryToken] on all POST methods - Docs: Prevent Cross-Site Request Forgery (XSRF/CSRF) attacks
    /// https://learn.microsoft.com/aspnet/core/security/anti-request-forgery
    /// </summary>
    /// <remarks>Access is restricted to administrators and operators.</remarks>
    [Authorize(Roles = RoleNames.Admin + "," + RoleNames.Operator)]
    public class NeedRequestController : NeedControllerBase
    {
        private readonly IResourceRequestRepository _requestRepository;
        private readonly IResourceRepository _resourceRepository;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IEmailSender _emailSender;

        public NeedRequestController(
            IResourceNeedRepository resourceNeedRepository,
            IAuthorizationService authorizationService,
            IResourceRequestRepository requestRepository,
            IResourceRepository resourceRepository,
            UserManager<ApplicationUser> userManager,
            IEmailSender emailSender)
            : base(resourceNeedRepository, authorizationService)
        {
            _requestRepository = requestRepository;
            _resourceRepository = resourceRepository;
            _userManager = userManager;
            _emailSender = emailSender;
        }

        // The deadlines the form can choose (minutes): 30 min, 1 h, 3 h, 1 day, 2 days
        private static readonly int[] AnswerMinutes = { 30, 60, 180, 1440, 2880 };

        /// <summary>
        /// Sends resource requests for the selected resources.
        /// "Send forespørsler" on the need page: all ticked resources on all lines, sent in one go (help with AI)
        /// Each tick is "lineId:resourceId", so one list can hold choices for several lines
        /// </summary>
        /// <param name="needId">The identifier of the resource need.</param>
        /// <param name="picks">The selected resource line and quantity pairs.</param>
        /// <param name="answerMinutes">The requested response deadline in minutes.</param>
        /// <returns>An action result that redirects back to the resource need, or returns a not-found or forbidden result.</returns>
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
        /// Confirms a response received by phone.
        /// "Eieren svarte på telefon": ja (leverer / hentes) or nei
        /// </summary>
        /// <param name="needId">The identifier of the need associated with the response.</param>
        /// <param name="phoneAnswer">The phone response, including the request identifier and selected delivery option.</param>
        /// <returns>An action result that redirects to the need or returns a bad-request or error response.</returns>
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
        /// Undoes a telephone answer for a request.
        /// "↩︎ Angre": undo an answer the operator registered by phone (back to "Venter")
        /// </summary>
        /// <param name="needId">The identifier of the request.</param>
        /// <param name="undo">The identifier of the answer to undo.</param>
        /// <returns>An action result that redirects to the request or returns an access-denied result.</returns>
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
        /// Marks an accepted request as delivered.
        /// "📦 Levert": the resource has arrived. From Oversikt (back=overview) it goes back to Oversikt (help with AI)
        /// </summary>
        /// <param name="needId">The identifier of the resource need.</param>
        /// <param name="delivered">The identifier of the request to mark as delivered.</param>
        /// <returns>An action result that redirects to the overview or back to the resource need.</returns>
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
        /// <param name="needId">The identifier of the need associated with the resource.</param>
        /// <param name="returned">The identifier of the returned resource.</param>
        /// <returns>An action result that redirects back to the need.</returns>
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
        /// <returns>An action result that redirects back to the need, or returns <see cref="NotFoundResult"/> if the need does
        /// not exist or <see cref="ForbidResult"/> if the user is not authorized.</returns>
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
        /// Extends the response deadline for a request.
        /// "+30 min / +1 t": more time to answer
        /// </summary>
        /// <param name="needId">The identifier of the need associated with the request.</param>
        /// <param name="extend">The encoded request identifier and extension duration.</param>
        /// <returns>An action result that redirects to the need or returns a bad-request or authorization response.</returns>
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
        /// Checks whether a request belongs to a need and whether the current user can update it.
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
        /// Attempts to parse an integer identifier and the remaining value separated by a colon.
        /// "12:leverer" → 12 and "leverer"
        /// </summary>
        /// <param name="value">The value to parse.</param>
        /// <param name="id">When this method returns, contains the parsed integer identifier, or zero if parsing fails.</param>
        /// <param name="rest">When this method returns, contains the portion of the value following the colon, or an empty string if
        /// parsing fails.</param>
        /// <returns>true if value contains exactly one colon and the portion before it is a valid integer; otherwise, false.</returns>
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
        /// Gets the name of a request.
        /// "«traktor»" instead of "#11" in the log
        /// </summary>
        /// <param name="needId">The identifier of the need.</param>
        /// <param name="requestId">The identifier of the request.</param>
        /// <returns>The request name enclosed in guillemets, or a fallback containing the request identifier when the name is
        /// unavailable.</returns>
        private string RequestName(int needId, int requestId)
        {
            var request = _requestRepository.GetForNeed(needId).FirstOrDefault(r => r.Id == requestId);
            var name = request == null ? null : _resourceRepository.GetById(request.ResourceId)?.Name;
            return name != null ? $"«{name}»" : $"forespørsel #{requestId}";
        }
    }
}