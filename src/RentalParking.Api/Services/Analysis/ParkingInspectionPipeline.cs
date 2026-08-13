using RentalParking.Api.Domain;

namespace RentalParking.Api.Services.Analysis;

public sealed class UnavailableParkingSceneAnalyzer : IParkingSceneAnalyzer
{
    public Task<ParkingSceneResult> AnalyzeAsync(byte[] jpegBytes, CancellationToken cancellationToken) =>
        Task.FromResult(ParkingSceneResult.Unclear(ParkingMessages.CannotEvaluate));
}

public sealed class ParkingInspectionPipeline(
    ImageQualityAnalyzer qualityAnalyzer,
    IParkingSceneAnalyzer sceneAnalyzer)
{
    public async Task<ParkingSceneResult> EvaluateAsync(byte[] imageBytes, CancellationToken cancellationToken)
    {
        var quality = qualityAnalyzer.Evaluate(imageBytes);
        if (!quality.IsAcceptable)
        {
            return ParkingSceneResult.Unclear(quality.Message ?? ParkingMessages.CannotEvaluate);
        }

        return await sceneAnalyzer.AnalyzeAsync(imageBytes, cancellationToken);
    }
}
