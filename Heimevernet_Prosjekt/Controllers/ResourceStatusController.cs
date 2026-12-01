using Heimevernet_Prosjekt.DataAccess;
using Heimevernet_Prosjekt.Security.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using Heimevernet_Prosjekt.Models.Entities;

namespace Heimevernet_Prosjekt.Controllers;

/// <summary>
/// Manages resource status and availability.
/// The status buttons on the resource page. Only those who may edit the resource (owner, admin) - Docs: Resource-based authorization
/// https://learn.microsoft.com/aspnet/core/security/authorization/resourcebased
/// Gyldig (= "Ledig") or Ugyldig. "I bruk" and "Lever tilbake" come from the needs, "Ikke tilgjengelig" from SetUnavailable
/// </summary>
[Authorize]
public class ResourceStatusController : Controller
{
    private static readonly string[] Allowed = { "Ledig", "Ugyldig" };

    private readonly IResourceRepository _resourceRepository;
    private readonly IResourceRequestRepository _requestRepository;
    private readonly IAuthorizationService _authorizationService;

    /// <summary>
    /// Initializes a new instance of the ResourceStatusController class.
    /// </summary>
    /// <param name="resourceRepository">The repository for accessing resource data.</param>
    /// <param name="requestRepository">The repository for accessing resource request data.</param>
    /// <param name="authorizationService">The service for evaluating authorization requirements.</param>
    public ResourceStatusController(IResourceRepository resourceRepository,
        IResourceRequestRepository requestRepository, IAuthorizationService authorizationService)
    {
        _resourceRepository = resourceRepository;
        _requestRepository = requestRepository;
        _authorizationService = authorizationService;
    }

    /// <summary>
    /// Sets the status of a resource.
    /// Lent out to a need: it becomes free when it is marked as returned, not by hand
    /// </summary>
    /// <remarks>The status is not changed when the resource is currently lent out to a need.</remarks>
    /// <param name="id">The identifier of the resource.</param>
    /// <param name="status">The new status. Must be an allowed status value.</param>
    /// <returns>An action result that indicates whether the status was updated, the request was invalid, the resource was not
    /// found, access was denied, or the resource is currently in use.</returns>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Set(int id, string status)
    {
        if (!Allowed.Contains(status))
        {
            return BadRequest();
        }

        var resource = _resourceRepository.GetById(id);
        if (resource == null)
        {
            return NotFound();
        }

        var canEdit = await _authorizationService.AuthorizeAsync(User, resource, ResourceOperations.Update);
        if (!canEdit.Succeeded)
        {
            return Forbid();
        }

        if (_requestRepository.GetResourceIdsInUse().Contains(id))
        {
            TempData["Message"] = "Ressursen er utlånt til et behov. Den blir ledig når den er markert som levert tilbake.";
            return RedirectToAction("Index", "Resource", new { id });
        }

        _resourceRepository.SetStatus(id, status);
        TempData["Message"] = $"Status er endret til «{status}».";
        return RedirectToAction("Index", "Resource", new { id });
    }
    /// <summary>
    /// Marks a resource as unavailable:
    /// "⏸ Ikke tilgjengelig": the time in the form is Norwegian time, saved as UTC
    /// </summary>
    /// <param name="id">The identifier of the resource.</param>
    /// <param name="reason">The reason the resource is unavailable, if known.</param>
    /// <param name="until">The local date and time when the resource is expected to become available.</param>
    /// <param name="unknown">A value indicating whether the availability date is unknown.</param>
    /// <returns>An action result that redirects to the resource index, or indicates that the resource was not found or the
    /// operation is forbidden.</returns>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetUnavailable(int id, string? reason, DateTime? until, bool unknown)
    {
        var resource = _resourceRepository.GetById(id);
        if (resource == null)
        {
            return NotFound();
        }

        var canEdit = await _authorizationService.AuthorizeAsync(User, resource, ResourceOperations.Update);
        if (!canEdit.Succeeded)
        {
            return Forbid();
        }

        if (_requestRepository.GetResourceIdsInUse().Contains(id))
        {
            TempData["Message"] = "Ressursen er utlånt til et behov. Den blir ledig når den er markert som levert tilbake.";
            return RedirectToAction("Index", "Resource", new { id });
        }

        DateTime? untilUtc = null;
        if (!unknown)
        {
            if (until == null)
            {
                TempData["Message"] = "Velg når ressursen er ledig igjen, eller kryss av for «Vet ikke når».";
                return RedirectToAction("Index", "Resource", new { id });
            }
            var oslo = TimeZoneInfo.FindSystemTimeZoneById("Europe/Oslo");
            untilUtc = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(until.Value, DateTimeKind.Unspecified), oslo);
            if (untilUtc <= DateTime.UtcNow)
            {
                TempData["Message"] = "Tidspunktet må være fram i tid.";
                return RedirectToAction("Index", "Resource", new { id });
            }
        }

        if (reason?.Length > 200)
        {
            reason = reason[..200];
        }

        _resourceRepository.SetUnavailable(id, reason, untilUtc);
        TempData["Message"] = "Ressursen er satt til «Ikke tilgjengelig».";
        return RedirectToAction("Index", "Resource", new { id });
    }

    /// <summary>
    /// Sets the availability for a resource.
    /// "Endre" on Tilgjengelig (help with AI): "Hele tiden", "faste tider" (also over midnight, e.g. 16:00-08:00) or a period.
    /// Only the owner: the times belong to them. Admin can set "Ikke tilgjengelig" (SetUnavailable) or "Ugyldig" (Set)
    /// Also only real weekdays (1, 2, 4 ... 64), added together to one number.
    /// </summary>
    /// <remarks>Weekly availability requires a start time, an end time, and at least one day. Period
    /// availability requires a valid start and end date.</remarks>
    /// <param name="id">The resource identifier.</param>
    /// <param name="kind">The availability kind.</param>
    /// <param name="fromTime">The start time for weekly availability.</param>
    /// <param name="toTime">The end time for weekly availability.</param>
    /// <param name="days">The days of the week for weekly availability.</param>
    /// <param name="fromDate">The start date for period availability.</param>
    /// <param name="toDate">The end date for period availability.</param>
    /// <returns>An action result that redirects to the resource or returns a failure result.</returns>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetAvailability(int id, AvailabilityKind kind, TimeSpan? fromTime, TimeSpan? toTime,
        List<int>? days, DateTime? fromDate, DateTime? toDate)
    {
        var resource = _resourceRepository.GetById(id);
        if (resource == null)
        {
            return NotFound();
        }

        if (resource.OwnerId != User.FindFirstValue(ClaimTypes.NameIdentifier))
        {
            return Forbid();
        }

        if (_requestRepository.GetResourceIdsInUse().Contains(id))
        {
            TempData["Message"] = "Ressursen er utlånt til et behov. Tidene kan endres når den er levert tilbake.";
            return RedirectToAction("Index", "Resource", new { id });
        }

        var dayBits = (days ?? new List<int>()).Where(d => d is >= 1 and <= 64 && (d & (d - 1)) == 0).Distinct().Sum();

        if (kind == AvailabilityKind.Weekly && (fromTime == null || toTime == null || dayBits == 0))
        {
            TempData["Message"] = "Velg fra, til og minst én dag.";
            return RedirectToAction("Index", "Resource", new { id });
        }
        if (kind == AvailabilityKind.Period && (fromDate == null || toDate == null || toDate < fromDate))
        {
            TempData["Message"] = "Velg en periode der «til» er etter «fra».";
            return RedirectToAction("Index", "Resource", new { id });
        }

        _resourceRepository.SetAvailability(id, kind,
            kind == AvailabilityKind.Weekly ? fromTime : null,
            kind == AvailabilityKind.Weekly ? toTime : null,
            kind == AvailabilityKind.Weekly ? dayBits : 127,
            kind == AvailabilityKind.Period ? fromDate : null,
            kind == AvailabilityKind.Period ? toDate : null);
        TempData["Message"] = "Tilgjengeligheten er lagret.";
        return RedirectToAction("Index", "Resource", new { id });
    }
}