using Heimevernet_Prosjekt.DataAccess;
using Heimevernet_Prosjekt.Models;
using Heimevernet_Prosjekt.Models.Entities;
using Heimevernet_Prosjekt.Security.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Heimevernet_Prosjekt.Controllers;

/// <summary>
/// Provides administrative actions for managing resource types.
/// "Annet" is the fallback type for everything that doesn't fit, so it can't be renamed or deleted
/// Admin page for resource types: add, rename and delete (help with AI)
/// Only admin can use this page - Docs: Role-based authorization
/// https://learn.microsoft.com/aspnet/core/security/authorization/roles
/// </summary>
[Authorize(Roles = RoleNames.Admin)]
public class ResourceTypeController : Controller
{
    private const string OtherType = "Annet";
    private const int NameMaxLength = 100;
    private const int ExamplesMaxLength = 300;

    private readonly IResourceTypeRepository typeRepository;

    public ResourceTypeController(IResourceTypeRepository typeRepository)
    {
        this.typeRepository = typeRepository;
    }

    /// <summary>
    /// Displays all types and the number of resources associated with each type.
    /// </summary>
    /// <returns></returns>
    [HttpGet]
    public IActionResult Index()
    {
        var types = typeRepository.GetAll();
        ViewData["Counts"] = types.ToDictionary(t => t.Id, t => typeRepository.CountResourcesUsing(t.Name));
        return View(types);
    }

    /// <summary>
    /// Creates a new resource type.
    /// </summary>
    /// <param name="name">The name of the new type.</param>
    /// <param name="examples">Examples of the new type.</param>
    /// <returns></returns>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Create(string? name, string? examples)
    {
        name = name?.Trim();
        examples = string.IsNullOrWhiteSpace(examples) ? null : examples.Trim();

        var result = Validate(name, examples, currentName: null);
        if (result != ResourceTypeValidation.Valid)
        {
            TempData["Error"] = ErrorMessage(result, name);
            return RedirectToAction(nameof(Index));
        }

        typeRepository.Create(name!, examples);
        TempData["Message"] = $"«{name}» er lagt til.";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// Displays the edit view for the specified type.
    /// </summary>
    /// <param name="id">The identifier of the type to edit.</param>
    /// <returns>An edit view for the type, or a not-found result if the type does not exist.</returns>
    [HttpGet]
    public IActionResult Edit(int id)
    {
        var type = typeRepository.GetById(id);
        if (type == null)
        {
            return NotFound();
        }
        return View(type);
    }

    /// <summary> 
    /// Renaming also updates the resources that use the old name (done in EfResourceTypeRepository.Update)
    /// Show the form again with what the user typed - Docs: Model validation
    /// https://learn.microsoft.com/aspnet/core/mvc/models/validation
    /// </summary>
    /// <param name="id">The identifier of the resource type to update.</param>
    /// <param name="name">The new name of the resource type.</param>
    /// <param name="examples">The examples associated with the resource type.</param>
    /// <returns>A not-found result if the resource type does not exist, the edit view with validation errors if the input is
    /// invalid, or a redirect to the index action after a successful update.</returns>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Edit(int id, string? name, string? examples)
    {
        var type = typeRepository.GetById(id);
        if (type == null)
        {
            return NotFound();
        }

        name = name?.Trim();
        examples = string.IsNullOrWhiteSpace(examples) ? null : examples.Trim();

        var result = Validate(name, examples, currentName: type.Name);
        if (result != ResourceTypeValidation.Valid)
        {
            ModelState.AddModelError(string.Empty, ErrorMessage(result, name));
            return View(new ResourceType { Id = id, Name = name ?? string.Empty, Examples = examples });
        }

        var oldName = type.Name;
        typeRepository.Update(id, name!, examples);
        TempData["Message"] = oldName == name
            ? $"«{name}» er oppdatert."
            : $"«{oldName}» har fått nytt navn: «{name}».";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// Deletes the type identified by the specified ID.
    /// Deleting is allowed even if resources use the type: they keep the old names and are marked "Gammel type"
    /// </summary>
    /// <remarks>The reserved type cannot be deleted. Resources using the deleted type may need a new
    /// type.</remarks>
    /// <param name="id">The ID of the type to delete.</param>
    /// <returns>A not-found result if the type does not exist; otherwise, a redirect to the index action.</returns>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Delete(int id)
    {
        var type = typeRepository.GetById(id);
        if (type == null)
        {
            return NotFound();
        }

        if (type.Name == OtherType)
        {
            TempData["Error"] = $"«{OtherType}» kan ikke slettes.";
            return RedirectToAction(nameof(Index));
        }

        var count = typeRepository.CountResourcesUsing(type.Name);
        typeRepository.Delete(id);
        TempData["Message"] = count == 0
            ? $"«{type.Name}» er slettet."
            : $"«{type.Name}» er slettet. {count} {(count == 1 ? "ressurs må" : "ressurser må")} få ny type.";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// Validates a name and its examples.
    /// Same rules as on ResourceType (Required, MaxLength 100 / 300). currentName lets a type keep its own name when editing
    /// </summary>
    /// <param name="name">The name to validate.</param>
    /// <param name="examples">The examples to validate, or <c>null</c>.</param>
    /// <param name="currentName">The current name, used to allow an unchanged name.</param>
    /// <returns>The validation result for the name and examples.</returns>
    private ResourceTypeValidation Validate(string? name, string? examples, string? currentName)
    {
        if (currentName == OtherType && name != OtherType)
        {
            return ResourceTypeValidation.OtherTypeCannotBeRenamed;
        }
        if (string.IsNullOrEmpty(name))
        {
            return ResourceTypeValidation.NameMissing;
        }
        if (name.Length > NameMaxLength)
        {
            return ResourceTypeValidation.NameTooLong;
        }
        if (examples != null && examples.Length > ExamplesMaxLength)
        {
            return ResourceTypeValidation.ExamplesTooLong;
        }
        if (!string.Equals(name, currentName, StringComparison.OrdinalIgnoreCase) && typeRepository.Exists(name))
        {
            return ResourceTypeValidation.NameTaken;
        }
        return ResourceTypeValidation.Valid;
    }

    /// <summary>
    /// Gets the error message for a resource type validation result.
    /// The text shown to the admin for each rule that was broken (help with AI)
    /// Docs: switch expression - https://learn.microsoft.com/dotnet/csharp/language-reference/operators/switch-expression
    /// </summary>
    /// <param name="result">The resource type validation result.</param>
    /// <param name="name">The resource type name, if required for the validation message.</param>
    /// <returns>The corresponding error message, or an empty string when no message applies.</returns>
    private static string ErrorMessage(ResourceTypeValidation result, string? name) => result switch
    {
        ResourceTypeValidation.OtherTypeCannotBeRenamed => $"«{OtherType}» kan ikke få nytt navn, men du kan endre eksemplene.",
        ResourceTypeValidation.NameMissing => "Skriv inn et navn.",
        ResourceTypeValidation.NameTooLong => $"Navnet kan ikke være lengre enn {NameMaxLength} tegn.",
        ResourceTypeValidation.ExamplesTooLong => $"Eksemplene kan ikke være lengre enn {ExamplesMaxLength} tegn.",
        ResourceTypeValidation.NameTaken => $"Typen «{name}» finnes allerede.",
        _ => string.Empty
    };
}
