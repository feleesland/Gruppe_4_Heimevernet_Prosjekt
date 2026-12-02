using Heimevernet_Prosjekt.Models.Entities;
using Heimevernet_Prosjekt.Models.ViewModels.ResourceNeed;

namespace Heimevernet_Prosjekt.DataAccess
{
    /// <summary>
    /// Needs: the need and its lines, the log and "Info til innbyggere" (same pattern as IResourceRepository).
    /// The details for each method are in EfResourceNeedRepository
    /// </summary>
    public interface IResourceNeedRepository
    {
        // Reading: all needs, one need (with or without its lines), active needs whose circle contains a point,
        // and the most used types for "Ofte brukt" in "Meld behov"
        IReadOnlyCollection<ResourceNeed> GetAll();
        ResourceNeed? GetById(int id);
        ResourceNeed? GetWithItems(int id);
        IReadOnlyCollection<ResourceNeed> GetActiveAt(double latitude, double longitude);
        IReadOnlyList<string> GetPopularTypes(int count);

        // Changing a need: "Meld behov", "Legg til i ...", "Rediger", "Avslutt" and soft delete
        ResourceNeed CreateWithItems(ReportNeedViewModel model, string ownerId);
        bool AddItems(int needId, IEnumerable<NeedLineInput> lines);
        bool UpdateWithItems(int id, ReportNeedViewModel model);
        bool Close(int id);
        bool Delete(int id);

        // When a user is deleted: remove the link to them, or delete all their needs
        int RemoveOwner(string ownerId);
        int DeleteAllByOwner(string ownerId);

        // The need's log: who did what, and when
        void AddLog(int needId, string userId, string userName, string text);
        IReadOnlyList<ResourceNeedLog> GetLog(int needId);

        // "Info til innbyggere": one message per need. SetUpdate and RemoveUpdates return the old text for «Angre»
        string? SetUpdate(int needId, string userId, string userName, string text);
        string? RemoveUpdates(int needId);
        IReadOnlyList<NeedUpdate> GetUpdates(int needId);
    }
}