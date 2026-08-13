using RentalParking.Api.Domain;

namespace RentalParking.Api.Services.Analysis;

public sealed record ImageQualityResult(bool IsAcceptable, ParkingIssue Issue, string? Message)
{
    public static ImageQualityResult Ok() => new(true, ParkingIssue.None, null);

    public static ImageQualityResult Fail(ParkingIssue issue, string message) =>
        new(false, issue, message);
}

public sealed record ParkingSceneResult(
    ParkingDecision Decision,
    ParkingIssue Issue,
    string UserMessage,
    double Confidence,
    string? RawJson)
{
    public static ParkingSceneResult Approved(double confidence, string? raw = null) =>
        new(ParkingDecision.Approved, ParkingIssue.None, ParkingMessages.Approved, confidence, raw);

    public static ParkingSceneResult Rejected(ParkingIssue issue, string message, double confidence, string? raw = null) =>
        new(ParkingDecision.Rejected, issue, message, confidence, raw);

    public static ParkingSceneResult Unclear(string message, double confidence = 0, string? raw = null) =>
        new(ParkingDecision.Unclear, ParkingIssue.PhotoUnclear, message, confidence, raw);
}

public interface IParkingSceneAnalyzer
{
    Task<ParkingSceneResult> AnalyzeAsync(byte[] jpegBytes, CancellationToken cancellationToken);
}
