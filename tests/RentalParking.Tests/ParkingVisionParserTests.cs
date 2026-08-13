using RentalParking.Api.Domain;
using RentalParking.Api.Services.Analysis;

namespace RentalParking.Tests;

public sealed class ParkingVisionParserTests
{
    [Fact]
    public void Rejects_blocking_sidewalk_with_canonical_message()
    {
        var result = ParkingVisionParser.Parse("""
            {
              "image_clear": true,
              "vehicle_visible": true,
              "decision": "rejected",
              "issue": "blocking_sidewalk",
              "confidence": 0.91
            }
            """, 0.7);

        Assert.Equal(ParkingDecision.Rejected, result.Decision);
        Assert.Equal(ParkingIssue.BlockingSidewalk, result.Issue);
        Assert.Equal("Kaldırımı engelliyor", result.UserMessage);
    }

    [Fact]
    public void Rejects_pedestrian_path()
    {
        var result = ParkingVisionParser.Parse("""
            { "decision": "rejected", "issue": "blocking_pedestrian_path", "confidence": 0.88 }
            """, 0.7);

        Assert.Equal("Yaya yolunu kapatıyor", result.UserMessage);
    }

    [Fact]
    public void Does_not_approve_when_model_is_unsure()
    {
        var result = ParkingVisionParser.Parse("""
            {
              "image_clear": true,
              "vehicle_visible": true,
              "decision": "approved",
              "confidence": 0.2
            }
            """, 0.7);

        Assert.Equal(ParkingDecision.Unclear, result.Decision);
        Assert.Equal(ParkingMessages.CannotEvaluate, result.UserMessage);
    }

    [Fact]
    public void Treats_explicit_unclear_as_retake_not_reject()
    {
        var result = ParkingVisionParser.Parse("""
            { "decision": "unclear", "issue": "blocking_road", "confidence": 0.4 }
            """, 0.7);

        Assert.Equal(ParkingDecision.Unclear, result.Decision);
    }

    [Fact]
    public void Overrides_approve_when_obstruction_is_present()
    {
        var result = ParkingVisionParser.Parse("""
            {
              "decision": "approved",
              "issue": "outside_parking_area",
              "confidence": 0.99
            }
            """, 0.7);

        Assert.Equal(ParkingDecision.Rejected, result.Decision);
        Assert.Equal("Park alanı dışında", result.UserMessage);
    }

    [Fact]
    public void Approves_only_clear_legitimate_parking()
    {
        var result = ParkingVisionParser.Parse("""
            {
              "image_clear": true,
              "vehicle_visible": true,
              "decision": "approved",
              "issue": null,
              "confidence": 0.86
            }
            """, 0.7);

        Assert.Equal(ParkingDecision.Approved, result.Decision);
        Assert.Equal(ParkingMessages.Approved, result.UserMessage);
    }
}
