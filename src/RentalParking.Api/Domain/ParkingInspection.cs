namespace RentalParking.Api.Domain;

public sealed class ParkingInspection
{
    public Guid Id { get; set; }
    public Guid RentalId { get; set; }
    public Guid SessionId { get; set; }
    public int AttemptNumber { get; set; }
    public DateTimeOffset CapturedAt { get; set; }
    public DateTimeOffset ReceivedAt { get; set; }
    public CaptureSource CaptureSource { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public double? AccuracyMeters { get; set; }
    public required string PhotoPath { get; set; }
    public ParkingDecision Decision { get; set; }
    public ParkingIssue Issue { get; set; }
    public required string UserMessage { get; set; }
    public double Confidence { get; set; }
    public string? AnalyzerRawJson { get; set; }

    public Rental Rental { get; set; } = null!;
}
