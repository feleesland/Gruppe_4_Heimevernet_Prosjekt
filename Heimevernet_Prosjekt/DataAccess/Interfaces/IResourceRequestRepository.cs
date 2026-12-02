using Heimevernet_Prosjekt.Models.Entities;

namespace Heimevernet_Prosjekt.DataAccess;

/// <summary>
/// Requests to owners: "can your resource cover this need line?" (same pattern as IResourceRepository).
/// The rules for each method (who may answer, deadlines, when a resource is free again) are in EfResourceRequestRepository
/// </summary>
public interface IResourceRequestRepository
{
    // Reading: the requests on a need, the resources in use (accepted and not returned), the owner's own requests and a resource's loans
    IReadOnlyCollection<ResourceRequest> GetForNeed(int needId);
    IReadOnlySet<int> GetResourceIdsInUse();
    IReadOnlyList<OwnerRequest> GetForOwner(string ownerId);
    IReadOnlyList<ResourceLoan> GetLoansForResource(int resourceId);
    int? GetNeedId(int requestId);

    // Sending and answering: the owner in the app, or the operator from the phone (Undo takes back a phone answer)
    IReadOnlyList<int> Create(int itemId, IEnumerable<int> resourceIds, string requestedById, DateTime answerByUtc);
    AnswerResult Answer(int requestId, string ownerId, bool yes, DeliveryMethod? delivery, string? comment);
    AnswerResult ConfirmByPhone(int requestId, bool yes, DeliveryMethod? delivery);
    bool Undo(int requestId);

    // After the answer: more time, cancel, delivered and returned
    bool Extend(int requestId, int minutes);
    bool Cancel(int requestId);
    bool MarkDelivered(int requestId);
    bool MarkReturned(int requestId);
}

/// <summary>
/// One request as the owner sees it
/// </summary>
public record OwnerRequest(
    int Id, string ResourceName, int NeedId, string NeedName, string NeedPlace,
    NeedUrgency Urgency, DateTime? NeededFrom, string LineType, int LineQuantity,
    RequestStatus Status, DateTime SentAt, DateTime AnswerBy, DeliveryMethod? Delivery, string? Comment)
{
    // Waiting for the owner's answer, and the deadline has not passed
    public bool IsOpen(DateTime nowUtc) => Status == RequestStatus.Sendt && AnswerBy >= nowUtc;

    // The need's kontaktpunkt, if it has its own (help with AI)
    public string? MeetingPoint { get; init; }
}

/// <summary>
/// What happened when an owner answered a request
/// </summary>
public enum AnswerResult { Accepted, Declined, AlreadyCovered, NotOpen, NotFound }

/// <summary>
/// One loan of a resource: which need it was lent to, and when it was delivered and returned
/// </summary>
public record ResourceLoan(int NeedId, string NeedName, bool NeedClosed, DeliveryMethod? Delivery,
    DateTime? AnsweredAt, DateTime? DeliveredAt, DateTime? ReturnedAt);