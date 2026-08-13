namespace RentalParking.Api.Domain;

public sealed class Rental
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid VehicleId { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? EndedAt { get; set; }
    public RentalStatus Status { get; set; }
    public int UnsuccessfulPhotoAttempts { get; set; }
    public string? EndPhotoPath { get; set; }
    public double? EndLatitude { get; set; }
    public double? EndLongitude { get; set; }
    public double? EndLocationAccuracyMeters { get; set; }
    public Guid? FinalInspectionId { get; set; }

    public UserAccount User { get; set; } = null!;
    public Vehicle Vehicle { get; set; } = null!;
    public ICollection<ParkingInspection> Inspections { get; set; } = new List<ParkingInspection>();
    public ICollection<EndRentalSession> Sessions { get; set; } = new List<EndRentalSession>();
    public ParkingReview? Review { get; set; }

    public bool CanSubmitForReview(int threshold) =>
        Status == RentalStatus.Active && UnsuccessfulPhotoAttempts >= threshold;
}
