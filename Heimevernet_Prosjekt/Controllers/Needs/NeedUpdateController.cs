using Heimevernet_Prosjekt.DataAccess;
using Heimevernet_Prosjekt.Security.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace Heimevernet_Prosjekt.Controllers
{
    /// <summary>
    /// Provides administrative actions for publishing, removing, and restoring public updates for resource needs.
    /// "Info til innbyggere" on a need (help with AI): one short public message, shown on the front page and the map for everyone
    /// Needs are the operators' work: only admin and operator - Docs: Role-based authorization
    /// https://learn.microsoft.com/aspnet/core/security/authorization/roles
    /// [ValidateAntiForgeryToken] on all POST methods - Docs: Prevent Cross-Site Request Forgery (XSRF/CSRF) attacks
    /// https://learn.microsoft.com/aspnet/core/security/anti-request-forgery
    /// </summary>
    [Authorize(Roles = RoleNames.Admin + "," + RoleNames.Operator)]
    public class NeedUpdateController : NeedControllerBase
    {
        public NeedUpdateController(IResourceNeedRepository resourceNeedRepository, IAuthorizationService authorizationService)
            : base(resourceNeedRepository, authorizationService)
        {
        }

        /// <summary>
        /// Publishes an update for a resource need.
        /// "Publiser" in "Info til innbyggere": a short public message, shown on the front page and the map (help with AI).
        /// One message per need: a new one replaces the old. «Angre» in the green message puts the old one back
        /// </summary>
        /// <param name="needId">The identifier of the resource need.</param>
        /// <param name="updateText">The update text to publish.</param>
        /// <returns>An action result that redirects to the resource need.</returns>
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
        /// Removes published updates for the specified need and returns to the need page.
        /// «Fjern» in "Info til innbyggere": the need is no longer on the front page (help with AI)
        /// </summary>
        /// <param name="needId">The identifier of the need.</param>
        /// <returns>An action result that redirects to the need page.</returns>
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
        /// Restores the previous public message for a need or removes the update from the front page.
        /// «Angre» after Publiser or Fjern: puts back the text that was there before (empty = nothing was there)
        /// </summary>
        /// <param name="needId">The identifier of the need to update.</param>
        /// <param name="restoreText">The previous public message to restore, or <c>null</c> or empty to remove the update.</param>
        /// <returns>An action result that redirects to the need or indicates that access is denied.</returns>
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
    }
}