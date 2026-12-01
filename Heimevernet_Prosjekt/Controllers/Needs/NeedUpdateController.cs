using Heimevernet_Prosjekt.DataAccess;
using Heimevernet_Prosjekt.Security.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace Heimevernet_Prosjekt.Controllers
{
    // "Info til innbyggere" on a need (help with AI): one short public message, shown on the front page and the map for everyone
    // Needs are the operators' work: only admin and operator - Docs: Role-based authorization
    // https://learn.microsoft.com/aspnet/core/security/authorization/roles
    // [ValidateAntiForgeryToken] on all POST methods - Docs: Prevent Cross-Site Request Forgery (XSRF/CSRF) attacks
    // https://learn.microsoft.com/aspnet/core/security/anti-request-forgery
    [Authorize(Roles = RoleNames.Admin + "," + RoleNames.Operator)]
    public class NeedUpdateController : NeedControllerBase
    {
        public NeedUpdateController(IResourceNeedRepository resourceNeedRepository, IAuthorizationService authorizationService)
            : base(resourceNeedRepository, authorizationService)
        {
        }

        // "Publiser" in "Info til innbyggere": a short public message, shown on the front page and the map (help with AI).
        // One message per need: a new one replaces the old. «Angre» in the green message puts the old one back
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

        // «Fjern» in "Info til innbyggere": the need is no longer on the front page (help with AI)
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

        // «Angre» after Publiser or Fjern: puts back the text that was there before (empty = nothing was there)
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