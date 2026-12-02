using Heimevernet_Prosjekt.Models.Entities;
using Heimevernet_Prosjekt.Models.ViewModels.Resource;


namespace Heimevernet_Prosjekt.DataAccess
{
    /// <summary>
    /// Resources: create, read, update and soft delete, the status, the times and the answers to the type's questions
    /// </summary>
    public interface IResourceRepository
    {
        Resource Create(ResourceViewModel model);
        bool Delete(int id);
        IReadOnlyCollection<Resource> GetAll();
        Resource? GetById(int id);
        bool Update(int id, ResourceViewModel model);
        int RemoveOwner(string ownerId);
        int DeleteAllByOwner(string ownerId);
        bool SetStatus(int id, string status);
        bool SetUnavailable(int id, string? reason, DateTime? untilUtc);
        // "Endre" on Tilgjengelig: the kind and the times. Ends "Ikke tilgjengelig" (help with AI)
        void SetAvailability(int id, AvailabilityKind kind, TimeSpan? fromTime, TimeSpan? toTime, int days, DateTime? fromDate, DateTime? toDate);

        // The answers to the type's questions (step 2 in "Ny ressurs")
        IReadOnlyList<ResourceAttributeValue> GetAnswers(int resourceId);
        void SaveAnswers(int resourceId, IDictionary<int, string?> answers);

    }
}