using Heimevernet_Prosjekt.DataAccess;
using Heimevernet_Prosjekt.Models.ViewModels.Resource;
using Heimevernet_Prosjekt.Security.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using System.Security.Claims;
using Heimevernet_Prosjekt.Models.Entities;




namespace Heimevernet_Prosjekt.Controllers
{
    /// <summary>
    /// Provides actions for creating, editing, deleting, and viewing resources.
    /// </summary>
    /// <remarks>Requires authentication for resource management operations and applies resource-based
    /// authorization for editing and deleting resources. Validates uploaded images, resource types, and availability
    /// settings before saving changes.</remarks>
    // Must be logged in; who can edit and delete is checked by ResourceAuthorizationHandler - Docs: Introduction to authorization
    // https://learn.microsoft.com/aspnet/core/security/authorization/introduction
    // [ValidateAntiForgeryToken] on all POST methods - Docs: Prevent Cross-Site Request Forgery (XSRF/CSRF) attacks
    // https://learn.microsoft.com/aspnet/core/security/anti-request-forgery
    //[Authorize(Roles = RoleNames.Admin)]
    [Authorize]
    public class ResourceHandlerController : Controller
    {
        private readonly IResourceRepository _resourceRepository;
        private readonly IAuthorizationService _authorizationService;
        private readonly IResourceTypeRepository _resourceTypeRepository;

        // Allowed picture types and max size (5 MB)
        private static readonly string[] AllowedImageTypes = ["image/jpeg", "image/png", "image/webp"];
        private const long MaxImageSize = 5 * 1024 * 1024;

        public ResourceHandlerController(IResourceRepository resourceRepository, IAuthorizationService authorizationService,
            IResourceTypeRepository resourceTypeRepository)
        {
            _resourceRepository = resourceRepository;
            _authorizationService = authorizationService;
            _resourceTypeRepository = resourceTypeRepository;
        }


        /// <summary>
        /// The list is on the Resources page, which only shows what the user is allowed to see.
        /// </summary>
        /// <returns>A redirect result to the resource list.</returns>
        [HttpGet]
        public IActionResult Index()
        {
            return RedirectToAction("List", "Resource");
        }
        /// <summary>
        /// Displays the resource creation form, from the map's click menu, the place comes in the address (?lat=..&lng=..)
        /// </summary>
        /// <param name="lat">The latitude at which to place the resource, or <c>null</c>.</param>
        /// <param name="lng">The longitude at which to place the resource, or <c>null</c>.</param>
        /// <returns>The resource creation view initialized with the specified coordinates.</returns>
        [HttpGet]
        // Anyone can fill in the form; saving (POST) still needs login - Docs: https://learn.microsoft.com/aspnet/core/security/authorization/simple
        [AllowAnonymous]
        public IActionResult Create(double? lat, double? lng)
        {
            LoadTypes();
            return View(new ResourceViewModel { Latitude = lat, Longitude = lng });
        }

        /// <summary>
        /// Creates a resource from the submitted model.
        /// </summary>
        /// <remarks>Associates the resource with the logged-in user and saves its answers.</remarks>
        /// <param name="model">The resource data to validate and create.</param>
        /// <returns>A view containing the model when validation fails; otherwise, a redirect to the resource list.</returns>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Create(ResourceViewModel model)
        {
            ValidateImage(model.Image);
            ValidateType(model.Type, null);
            ValidateAvailability(model);
            if (!ModelState.IsValid)
            {
                LoadTypes();
                return View(model);
            }
            // The logged-in user owns the new resource - Docs: Claims-based authorization
            model.OwnerId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var resource = _resourceRepository.Create(model);
            _resourceRepository.SaveAnswers(resource.Id, model.Answers);

            return RedirectToAction("List", "Resource", new { id = resource.Id });
        }

        /// <summary>
        /// Displays the edit form for a resource.
        /// </summary>
        /// <remarks>Editing is restricted to users authorized for the resource update
        /// operation.</remarks>
        /// <param name="id">The identifier of the resource to edit.</param>
        /// <returns>The edit view when the resource exists and the user is authorized; otherwise, a not-found or forbidden
        /// result.</returns>
        [HttpGet]
        public async Task<ActionResult> Edit(int id)
        {
            var resource = _resourceRepository.GetById(id);
            if (resource == null)
            {
                return NotFound();
            }
            // Only the owner or admin can edit (not operator) - Docs: Resource-based authorization
            var authorizationResult = await _authorizationService.AuthorizeAsync(User, resource, ResourceOperations.Update);
            if (!authorizationResult.Succeeded)
            {
                return Forbid();
            }
            var model = new ResourceViewModel
            {
                Id = resource.Id,
                Name = resource.Name,
                Description = resource.Description,
                Type = resource.Type,
                Status = resource.Status,
                Notes = resource.Notes,
                HasImage = resource.ImageData != null,

                // Address and position on the map
                Address = resource.Address,
                City = resource.City,
                Municipality = resource.Municipality,
                ZipCode = resource.ZipCode,
                Latitude = resource.Latitude,
                Longitude = resource.Longitude,
                CreatedAt = resource.CreatedAt,

                // "Når er den tilgjengelig?" - the weekdays number is split back into ticked boxes (1, 2, 4 ... 64)
                AvailabilityKind = resource.AvailabilityKind,
                AvailableFromTime = resource.AvailableFromTime,
                AvailableToTime = resource.AvailableToTime,
                AvailableDayBits = Enumerable.Range(0, 7).Select(i => 1 << i).Where(bit => (resource.AvailableDays & bit) != 0).ToList(),
                AvailableFromDate = resource.AvailableFromDate,
                AvailableToDate = resource.AvailableToDate
            };
            model.Answers = _resourceRepository.GetAnswers(id).ToDictionary(v => v.ResourceAttributeId, v => (string?)v.Value);
            LoadTypes();
            return View(model);
        }
        /// <summary>
        /// Updates an existing resource. Check the form token before saving changes.
        /// </summary>
        /// <param name="model">The resource values to update.</param>
        /// <returns>An action result that displays the edit view when validation fails, returns a bad request when the resource
        /// identifier is missing, returns not found when the resource does not exist or cannot be updated, returns
        /// forbidden when the user is not authorized, or redirects to the resource list after a successful update.</returns>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Edit(ResourceViewModel model)
        {
            // An old type (from before the fixed list) may be kept until the owner chooses a new one
            var oldType = model.Id != null ? _resourceRepository.GetById(model.Id.Value)?.Type : null;

            ValidateImage(model.Image);
            ValidateType(model.Type, oldType);
            ValidateAvailability(model);
            if (!ModelState.IsValid)
            {
                LoadTypes();
                return View(model);
            }
            if (model.Id == null)
            {
                return BadRequest();
            }
            var existing = _resourceRepository.GetById(model.Id.Value);
          
            if (existing == null)
            {
                return NotFound();
            }
            // Only the owner or admin can save changes - Docs: Resource-based authorization
            var authorizationResult = await _authorizationService.AuthorizeAsync(User, existing, ResourceOperations.Update);
            if (!authorizationResult.Succeeded)
            {
                return Forbid();
            }
            var success = _resourceRepository.Update(model.Id.Value, model);

            if (!success)
            {
                return NotFound();
            }

            _resourceRepository.SaveAnswers(model.Id.Value, model.Answers);  
          // Saved from the side panel on the map: back to the resource in the panel
            if (Request.Query["embed"] == "1")
            {
                return RedirectToAction("Index", "Resource", new { id = model.Id, embed = "1" });
            }
            return RedirectToAction("List", "Resource");
        }

        /// <summary>
        /// Deletes the specified resource.
        /// </summary>
        /// <remarks>Deletion is authorized for the resource owner or an administrator and is performed as
        /// a soft delete.</remarks>
        /// <param name="id">The identifier of the resource to delete.</param>
        /// <returns>An action result that redirects to the resource list when deletion succeeds; otherwise, a not-found or
        /// forbidden result.</returns>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Delete(int id)
        {
            var resource = _resourceRepository.GetById(id);
            if (resource == null)
            {
                return NotFound();
            }
            // Only the owner or admin can delete (soft delete, the resource is kept) - Docs: Resource-based authorization
            var authorizationResult = await _authorizationService.AuthorizeAsync(User, resource, ResourceOperations.Delete);
            if (!authorizationResult.Succeeded)
            {
                return Forbid();
            }
            var success = _resourceRepository.Delete(id);
            if (!success)
            {
                return NotFound();
            }

            return RedirectToAction("List", "Resource");
        }
        /// <summary>
        /// Displays the status change page for the specified resource.
        /// </summary>
        /// <param name="id">The identifier of the resource.</param>
        /// <returns>The status change view for the resource, or a not-found result if the resource does not exist.</returns>
        [HttpGet]
        [Authorize(Roles = "Admin,Operator")]
        public IActionResult ChangeStatus(int id)
        {
            var resource = _resourceRepository.GetById(id);
            if (resource == null)
            {
                return NotFound();
            }
            return View(resource);
        }

        //[HttpPost]
        //[ValidateAntiForgeryToken]
        //[Authorize(Roles = "Admin,Operator")]
        //public IActionResult ChangeStatus(int id, string status)
        //{
        //    var resource = _resourceRepository.GetById(id);
        //    if (resource == null)
        //    {
        //        return NotFound();
        //    }
        //    resource.Status = status;

        //    _resourceRepository.Save();

        //    return RedirectToAction("List", "Resource");

        //}

        /// <summary>
        /// Validates the uploaded image type and size.
        /// </summary>
        /// <remarks>Adds model-state errors when the image type is not allowed or its size exceeds the
        /// maximum limit.</remarks>
        /// <param name="image">The uploaded image to validate, or <c>null</c>.</param>
        // Checks the uploaded picture before it is saved: only images, max 5 MB - Docs: Upload files in ASP.NET Core (security considerations)
        // https://learn.microsoft.com/aspnet/core/mvc/models/file-uploads
        private void ValidateImage(IFormFile? image)
        {
            if (image == null)
            {
                return;
            }
            if (!AllowedImageTypes.Contains(image.ContentType))
            {
                ModelState.AddModelError(nameof(ResourceViewModel.Image), "Bildet må være JPG, PNG eller WebP.");
            }
            if (image.Length > MaxImageSize)
            {
                ModelState.AddModelError(nameof(ResourceViewModel.Image), "Bildet kan ikke være større enn 5 MB.");
            }
        }

        /// <summary>
        /// Validates availability settings and adds model errors for invalid values."Når er den tilgjengelig?": fixed times need both times and at least one weekday, a period needs a start date
        /// and an end date that isn't before it. Checked on the server too, like the type (help with AI)
        /// </summary>
        /// <param name="model">The resource view model containing availability settings.</param>
        private void ValidateAvailability(ResourceViewModel model)
        {
            if (model.AvailabilityKind == AvailabilityKind.Weekly)
            {
                if (model.AvailableFromTime == null || model.AvailableToTime == null)
                {
                    ModelState.AddModelError(nameof(ResourceViewModel.AvailableFromTime), "Velg fra og til klokkeslett.");
                }
                if (model.AvailableDayBits.Count == 0)
                {
                    ModelState.AddModelError(nameof(ResourceViewModel.AvailableDayBits), "Velg minst én ukedag.");
                }
            }
            else if (model.AvailabilityKind == AvailabilityKind.Period)
            {
                if (model.AvailableFromDate == null)
                {
                    ModelState.AddModelError(nameof(ResourceViewModel.AvailableFromDate), "Velg når perioden starter.");
                }
                else if (model.AvailableToDate != null && model.AvailableToDate < model.AvailableFromDate)
                {
                    ModelState.AddModelError(nameof(ResourceViewModel.AvailableToDate), "Sluttdatoen kan ikke være før startdatoen.");
                }
            }
        }

        /// <summary>
        /// Loads resource types and categories into view data.The types for the dropdown in Create/Edit (from the ResourceTypes table)
        /// </summary>
        private void LoadTypes()
        {
            ViewData["ResourceTypes"] = _resourceTypeRepository.GetAll();
            ViewData["Categories"] = _resourceTypeRepository.GetCategories();
        }

        /// <summary>
        /// Validates a resource type and adds a model-state error when it is not available.
        /// The type must be one of the types in the list, so the filter always works - the server checks it,
        /// because a user could send any text without using the dropdown. oldType: the resource's current type is allowed on Edit
        /// </summary>
        /// <param name="type">The resource type to validate.</param>
        /// <param name="oldType">The previously assigned resource type.</param>
        private void ValidateType(string? type, string? oldType)
        {
            if (string.IsNullOrWhiteSpace(type) || type == oldType)
            {
                return; // empty is handled by [Required] in the ViewModel
            }
            if (!_resourceTypeRepository.Exists(type))
            {
                ModelState.AddModelError(nameof(ResourceViewModel.Type), "Velg en type fra listen.");
            }
        }
    }
}