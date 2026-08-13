namespace RentalParking.Api.Domain;

public sealed class ParkingReview
{
    public Guid Id { get; set; }
    public Guid RentalId { get; set; }
    public Guid InspectionId { get; set; }
    public DateTimeOffset SubmittedAt { get; set; }
    public ReviewStatus Status { get; set; }
    public string? StaffNote { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }

    public Rental Rental { get; set; } = null!;
    public ParkingInspection Inspection { get; set; } = null!;
}
