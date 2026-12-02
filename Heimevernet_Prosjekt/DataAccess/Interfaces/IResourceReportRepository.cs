using Heimevernet_Prosjekt.Models.Entities;

namespace Heimevernet_Prosjekt.DataAccess;

/// <summary>
/// One open message with the resource's name, for the notification bell (🔔) next to the name
/// </summary>
public sealed record ReportNotification(int Id, int ResourceId, string ResourceName, string ReporterEmail, string Message, DateTime CreatedAt);

/// <summary>
/// Messages from operators to admin about a resource (same pattern as IResourceRepository)
/// </summary>
public interface IResourceReportRepository
{
    // An operator sends a message, and admin marks it as solved
    ResourceReport Create(int resourceId, string reporterId, string reporterEmail, string message);
    bool Resolve(int id);

    // Open messages: on one resource (the resource page), for the bell (newest first), the number on the bell,
    // and the number per resource (the "⚑ X meldinger" marker in the list)
    IReadOnlyCollection<ResourceReport> GetOpenForResource(int resourceId);
    IReadOnlyCollection<ReportNotification> GetOpenNotifications(int max = 10);
    int CountOpen();
    IReadOnlyDictionary<int, int> CountOpenByResource();
}