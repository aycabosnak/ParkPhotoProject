using RentalParking.Api.Domain;
using RentalParking.Api.Services.Analysis;

namespace RentalParking.Tests;

public sealed class LocalParkingSceneAnalyzerTests
{
    [Fact]
    public void Approves_marked_parking_bay()
    {
        using var image = TestImageFactory.ParkingBay();
        var result = LocalParkingSceneAnalyzer.Classify(image);

        Assert.Equal(ParkingDecision.Approved, result.Decision);
    }

    [Fact]
    public void Rejects_crosswalk_with_reason()
    {
        using var image = TestImageFactory.Crosswalk();
        var result = LocalParkingSceneAnalyzer.Classify(image);

        Assert.Equal(ParkingDecision.Rejected, result.Decision);
        Assert.Equal(ParkingIssue.BlockingCrosswalk, result.Issue);
        Assert.Equal("Yaya geçişini kapatıyor", result.UserMessage);
    }

    [Fact]
    public void Rejects_sidewalk()
    {
        using var image = TestImageFactory.Sidewalk();
        var result = LocalParkingSceneAnalyzer.Classify(image);

        Assert.Equal(ParkingDecision.Rejected, result.Decision);
        Assert.True(result.Issue is ParkingIssue.BlockingSidewalk or ParkingIssue.BlockingPedestrianPath);
        Assert.Contains(result.UserMessage, new[] { "Kaldırımı engelliyor", "Yaya yolunu kapatıyor" });
    }

    [Fact]
    public void Rejects_road_with_lane_marking()
    {
        using var image = TestImageFactory.RoadWithLane();
        var result = LocalParkingSceneAnalyzer.Classify(image);

        Assert.Equal(ParkingDecision.Rejected, result.Decision);
        Assert.Equal(ParkingIssue.BlockingRoad, result.Issue);
        Assert.Equal("Araç yolunu kapatıyor", result.UserMessage);
    }

    [Fact]
    public void Rejects_building_entrance()
    {
        using var image = TestImageFactory.BuildingEntrance();
        var result = LocalParkingSceneAnalyzer.Classify(image);

        Assert.Equal(ParkingDecision.Rejected, result.Decision);
        Assert.Equal(ParkingIssue.BlockingBuildingEntrance, result.Issue);
        Assert.Equal("Bina girişini kapatıyor", result.UserMessage);
    }
}
