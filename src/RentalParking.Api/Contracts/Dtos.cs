using RentalParking.Api.Domain;

namespace RentalParking.Api.Contracts;

public sealed record ActiveRentalResponse(
    Guid RentalId,
    string VehiclePlate,
    string VehicleModel,
    DateTimeOffset StartedAt,
    RentalStatus Status,
    int UnsuccessfulPhotoAttempts,
    bool CanSubmitForReview);

public sealed record EndSessionResponse(
    Guid SessionId,
    Guid RentalId,
    DateTimeOffset ExpiresAt,
    string Instruction,
    bool GalleryAllowed);

public sealed class InspectForm
{
    public Guid SessionId { get; set; }
    public IFormFile? Photo { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public double? AccuracyMeters { get; set; }
    public DateTimeOffset CapturedAt { get; set; }
    public string CaptureSource { get; set; } = "";
}

public sealed record InspectResponse(
    string Outcome,
    string Message,
    string? Issue,
    bool RentalEnded,
    bool CanSubmitForReview,
    int AttemptCount,
    Guid? InspectionId,
    DateTimeOffset? EndedAt,
    string? Reason = null);

public sealed record ReviewSubmitResponse(
    Guid ReviewId,
    string Message,
    DateTimeOffset SubmittedAt);

public sealed record ReviewListItem(
    Guid ReviewId,
    Guid RentalId,
    string VehiclePlate,
    string UserName,
    string PhotoUrl,
    double Latitude,
    double Longitude,
    string LastMessage,
    DateTimeOffset SubmittedAt,
    ReviewStatus Status,
    string? StaffNote,
    DateTimeOffset? ResolvedAt);

public sealed class ResolveReviewRequest
{
    public bool Accepted { get; set; }
    public string? StaffNote { get; set; }
}

public sealed record ReviewResolveResponse(
    Guid ReviewId,
    ReviewStatus Status,
    string Message,
    DateTimeOffset ResolvedAt);
