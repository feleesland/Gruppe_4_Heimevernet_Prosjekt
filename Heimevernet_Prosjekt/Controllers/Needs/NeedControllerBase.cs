using Heimevernet_Prosjekt.DataAccess;
using Heimevernet_Prosjekt.Security.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace Heimevernet_Prosjekt.Controllers
{
    // What the three need controllers share (help with AI): ResourceNeedHandler (the need itself),
    // NeedRequest (the requests to owners) and NeedUpdate ("Info til innbyggere").
    // abstract: MVC never uses it as a controller of its own - Docs: Inheritance (C#)
    // https://learn.microsoft.com/dotnet/csharp/fundamentals/object-oriented/inheritance
    public abstract class NeedControllerBase : Controller
    {
        protected readonly IResourceNeedRepository _resourceNeedRepository;
        protected readonly IAuthorizationService _authorizationService;

        protected NeedControllerBase(IResourceNeedRepository resourceNeedRepository, IAuthorizationService authorizationService)
        {
            _resourceNeedRepository = resourceNeedRepository;
            _authorizationService = authorizationService;
        }

        // The need must exist, be active, and the user must be allowed to change it
        protected async Task<IActionResult?> CheckNeedAsync(int needId)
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

        // Back to the need page. From the side panel on the map (embed=1) it stays in the panel (help with AI)
        protected IActionResult BackToNeed(int needId)
        {
            if (Request.HasFormContentType && Request.Form["embed"] == "1")
            {
                return RedirectToAction("Index", "ResourceNeed", new { id = needId, embed = 1 });
            }
            return RedirectToAction("Index", "ResourceNeed", new { id = needId });
        }

        // Writes who did what in the need's log (who and when). The name is saved as text, so it stays if the user is deleted
        protected void Log(int needId, string text)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
            var userName = User.Identity?.Name ?? "Ukjent";
            _resourceNeedRepository.AddLog(needId, userId, userName, text);
        }
    }
}