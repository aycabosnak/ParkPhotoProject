using System.Text.Json;
using System.Text.Json.Serialization;
using RentalParking.Api.Domain;

namespace RentalParking.Api.Services.Analysis;

public static class ParkingVisionParser
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true
    };

    public static ParkingSceneResult Parse(string? content, double minConfidence)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return ParkingSceneResult.Unclear(ParkingMessages.CannotEvaluate);
        }

        var json = ExtractJson(content);
        VisionDto? dto;
        try
        {
            dto = JsonSerializer.Deserialize<VisionDto>(json, JsonOptions);
        }
        catch
        {
            return ParkingSceneResult.Unclear(ParkingMessages.CannotEvaluate, 0, content);
        }

        if (dto is null)
        {
            return ParkingSceneResult.Unclear(ParkingMessages.CannotEvaluate, 0, content);
        }

        var issue = ParkingMessages.ParseIssue(dto.Issue);
        var decision = (dto.Decision ?? string.Empty).Trim().ToLowerInvariant();

        if (dto.VehicleVisible == false || issue == ParkingIssue.VehicleNotVisible)
        {
            return ParkingSceneResult.Unclear(ParkingMessages.VehicleNotVisible, dto.Confidence, json);
        }

        if (dto.ImageClear == false || issue == ParkingIssue.PhotoUnclear || decision == "unclear")
        {
            return ParkingSceneResult.Unclear(ParkingMessages.CannotEvaluate, dto.Confidence, json);
        }

        if (decision == "rejected" || ParkingMessages.IsObstruction(issue))
        {
            if (!ParkingMessages.IsObstruction(issue))
            {
                issue = ParkingIssue.OutsideParkingArea;
            }

            return ParkingSceneResult.Rejected(issue, ParkingMessages.ForIssue(issue), dto.Confidence, json);
        }

        if (decision == "approved")
        {
            if (dto.Confidence < minConfidence)
            {
                return ParkingSceneResult.Unclear(ParkingMessages.CannotEvaluate, dto.Confidence, json);
            }

            return ParkingSceneResult.Approved(dto.Confidence, json);
        }

        return ParkingSceneResult.Unclear(ParkingMessages.CannotEvaluate, dto.Confidence, json);
    }

    private static string ExtractJson(string content)
    {
        var start = content.IndexOf('{');
        var end = content.LastIndexOf('}');
        if (start >= 0 && end > start)
        {
            return content[start..(end + 1)];
        }

        return content;
    }

    private sealed class VisionDto
    {
        public bool? ImageClear { get; set; }
        public bool? VehicleVisible { get; set; }
        public string? Decision { get; set; }
        public string? Issue { get; set; }
        public double Confidence { get; set; }

        [JsonPropertyName("reason_tr")]
        public string? ReasonTr { get; set; }
    }
}
