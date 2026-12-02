using System.ComponentModel.DataAnnotations;
using Heimevernet_Prosjekt.Models.Entities;

namespace Heimevernet_Prosjekt.Models.ViewModels.Resource
{
    /// <summary>
    /// The resource form ("Ny ressurs" and "Rediger") and the resource page. The error messages are shown on the form
    /// </summary>
    public class ResourceViewModel
    {
        // New resources do not have an ID yet.
        public int? Id { get; init; }

        // A resource must have a name.
        [Required(ErrorMessage = "Skriv inn et navn på ressursen.")]
        [MaxLength(200, ErrorMessage = "Navnet kan ikke være lengre enn 200 tegn.")]
        [Display(Name = "Navn")]
        public string Name { get; init; } = string.Empty;

        // A description is optional.
        [MaxLength(2000, ErrorMessage = "Beskrivelsen kan ikke være lengre enn 2000 tegn.")]
        [Display(Name = "Beskrivelse")]
        public string? Description { get; init; }

        // A resource must have a type, chosen from the list (checked again in ResourceHandlerController.ValidateType)
        [Required(ErrorMessage = "Velg en ressurstype.")]
        [MaxLength(100, ErrorMessage = "Typen kan ikke være lengre enn 100 tegn.")]
        [Display(Name = "Type")]
        public string Type { get; init; } = string.Empty;
        public string? Status { get; init; } = "Ledig";
        // "Ikke tilgjengelig": why, and when it is free again (UTC)
        public string? UnavailableReason { get; init; }
        public DateTime? UnavailableUntil { get; init; }

        // The owner's contact info, read from the account (AspNetUsers) - not saved on the resource
        public string? OwnerName { get; set; }
        public string? OwnerEmail { get; set; }
        public string? OwnerPhone { get; set; }
        public string? OwnerId { get; set; }
        public bool OwnerRemoved { get; init; }

        // Position on the map
        public double? Latitude { get; init; }
        public double? Longitude { get; init; }

        // The municipality from Kartverket (hidden field, filled in by location-picker.js)
        public string? Municipality { get; init; }

        // The answers in step 2: question id -> answer ("true", "5", "BE"). The form fields are named Answers[12]
        // Docs: Model binding to dictionaries - https://learn.microsoft.com/aspnet/core/mvc/models/model-binding#dictionaries
        public Dictionary<int, string?> Answers { get; set; } = new();

        // "Når er den tilgjengelig?" in step 2 (see AvailabilityKind). Saved on the resource, checked in ResourceAvailabilityService
        public AvailabilityKind AvailabilityKind { get; init; } = AvailabilityKind.Always;
        public TimeSpan? AvailableFromTime { get; init; }
        public TimeSpan? AvailableToTime { get; init; }
        // The ticked weekdays (1 = Monday, 2 = Tuesday ... 64 = Sunday); added together to one number when saving
        public List<int> AvailableDayBits { get; init; } = new();
        public DateTime? AvailableFromDate { get; init; }
        public DateTime? AvailableToDate { get; init; }

        // "Ledig fra 16:00" in the list, when it is free later (worked out in ResourceController.ShownStatus)
        public string? FreeFrom { get; set; }

        // For the table on Ressursoversikt (set in ResourceController.List): the type's icon and category,
        // and the need it is lent to ("I bruk: Flom Vennesla")
        public string? Icon { get; set; }
        public string? Category { get; set; }
        public string? UsedByNeedName { get; set; }
        // The resource page: the status people see now ("I bruk", "Lever tilbake", "Ledig senere") and the need it is lent to
        // (Status above is what is saved: "Ledig", "Ikke tilgjengelig", "Ugyldig") (help with AI)
        public string? ShownStatus { get; set; }
        public int? UsedByNeedId { get; set; }

        // Address (used to find the position on the map)
        [Display(Name = "Adresse")]
        public string? Address { get; init; }
        [Display(Name = "Poststed")]
        public string? City { get; init; }
        [Display(Name = "Postnummer")]
        public string? ZipCode { get; init; }

        // When the resource was registered (only shown, never typed in)
        public DateTime? CreatedAt { get; init; }

        [MaxLength(2000, ErrorMessage = "Merknadene kan ikke være lengre enn 2000 tegn.")]
        [Display(Name = "Merknader")]
        public string? Notes { get; init; }

        // The picture the user uploads in the form (only used when saving) - Docs: Upload files in ASP.NET Core
        // https://learn.microsoft.com/aspnet/core/mvc/models/file-uploads
        [Display(Name = "Bilde")]
        public IFormFile? Image { get; init; }

        // True if the resource already has a picture (used to show it)
        public bool HasImage { get; init; }
        // Whether the logged-in user can edit or delete (used to show or hide the buttons) - Docs: View-based authorization
        // https://learn.microsoft.com/aspnet/core/security/authorization/views
        public bool CanEdit { get; init; }
        public bool CanDelete { get; init; }
    }
}