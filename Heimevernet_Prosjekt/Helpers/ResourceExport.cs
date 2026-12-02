using Heimevernet_Prosjekt.DataAccess;
using Heimevernet_Prosjekt.Models.Entities;
using Heimevernet_Prosjekt.Models.ViewModels.Resource;
using static Heimevernet_Prosjekt.Helpers.ResourcePageText;

namespace Heimevernet_Prosjekt.Helpers;

/// <summary>
/// Eksporter on the resource page (help with AI): the resource, its answers and its loans.
/// CSV gets one row per loan (or the resource alone), JSON everything. Made in the browser by resource-export.js
/// Moved out of Views/Resource/index.cshtml, the same as NeedExport for the need page
/// </summary>
public static class ResourceExport
{
    public static Dictionary<string, object?> ExportData(ResourceViewModel resource, string statusText, string availability,
        IEnumerable<ResourceAttributeValue> answers, IEnumerable<ResourceLoan> loans) => new()
        {
            ["Ressurs"] = resource.Name,
            ["Id"] = resource.Id,
            ["Type"] = resource.Type,
            ["Kategori"] = resource.Category,
            ["Status"] = statusText,
            ["Tilgjengelig"] = availability,
            ["Eier"] = resource.OwnerName,
            ["Telefon"] = resource.OwnerPhone,
            ["Adresse"] = string.Join(", ", new[] { resource.Address, resource.ZipCode, resource.City }.Where(s => !string.IsNullOrWhiteSpace(s))),
            ["Registrert"] = When(resource.CreatedAt),
            ["Egenskaper"] = string.Join(" · ", answers.Select(a => AnswerChip(a).Text)),
            ["Utlån"] = loans.Select(l => new Dictionary<string, object?>
            {
                ["Behov"] = l.NeedName,
                ["Levering"] = l.Delivery == DeliveryMethod.Hentes ? "Hentes" : "Eieren leverer",
                ["Sa ja"] = When(l.AnsweredAt),
                ["Levert"] = When(l.DeliveredAt),
                ["Levert tilbake"] = When(l.ReturnedAt)
            }).ToList()
        };
}