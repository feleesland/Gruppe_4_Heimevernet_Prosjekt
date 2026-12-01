using Heimevernet_Prosjekt.Models.Entities;

namespace Heimevernet_Prosjekt.DataAccess;

// Requests to owners: "can your resource cover this need line?" (same pattern as IResourceRepository)
public interface IResourceRequestRepository
{
    IReadOnlyCollection<ResourceRequest> GetForNeed(int needId);

    // Accepted and not returned yet
    IReadOnlySet<int> GetResourceIdsInUse();

    // Skips resources of another type and those already asked. Returns the resources that got a request
    IReadOnlyList<int> Create(int itemId, IEnumerable<int> resourceIds, string requestedById, DateTime answerByUtc);

    // Newest first (for "Mine forespørsler" and the bell)
    IReadOnlyList<OwnerRequest> GetForOwner(string ownerId);

    // Checks that the request is the owner's and still open; the first ones who say yes get the job
    AnswerResult Answer(int requestId, string ownerId, bool yes, DeliveryMethod? delivery, string? comment);

    // Allowed after the deadline too, as long as nobody has answered
    AnswerResult ConfirmByPhone(int requestId, bool yes, DeliveryMethod? delivery);

    // Only answers registered by phone. The request goes back to "Venter"
    bool Undo(int requestId);

    // Waiting or accepted (not delivered). The resource becomes free again
    bool Cancel(int requestId);

    // Only accepted requests that are not delivered yet
    bool MarkDelivered(int requestId);

    // The resource becomes free again
    bool MarkReturned(int requestId);

    // From the deadline, or from now if it has passed. False if the request isn't waiting
    bool Extend(int requestId, int minutes);

    int? GetNeedId(int requestId);

    IReadOnlyList<ResourceLoan> GetLoansForResource(int resourceId);
}

// One request as the owner sees it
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

public enum AnswerResult { Accepted, Declined, AlreadyCovered, NotOpen, NotFound }

// One loan of a resource: which need it was lent to, and when it was delivered and returned
public record ResourceLoan(int NeedId, string NeedName, bool NeedClosed, DeliveryMethod? Delivery,
    DateTime? AnsweredAt, DateTime? DeliveredAt, DateTime? ReturnedAt);