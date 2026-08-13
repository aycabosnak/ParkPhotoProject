using RentalParking.Api.Domain;
using RentalParking.Api.Options;
using RentalParking.Api.Services;

namespace RentalParking.Tests;

public sealed class CapturePolicyTests
{
    private static readonly ParkingOptions Options = new();

    [Fact]
    public void Rejects_gallery_source()
    {
        var now = DateTimeOffset.UtcNow;
        var result = CapturePolicy.Validate(
            "gallery",
            now,
            now,
            now.AddMinutes(-1),
            41.0,
            29.0,
            12,
            TestImageFactory.SharpJpeg(),
            Options);

        Assert.False(result.IsValid);
        Assert.Equal(ParkingMessages.CameraRequired, result.Error);
    }

    [Fact]
    public void Rejects_photo_taken_before_end_session()
    {
        var now = DateTimeOffset.UtcNow;
        var result = CapturePolicy.Validate(
            "camera",
            now.AddMinutes(-20),
            now,
            now.AddMinutes(-1),
            41.0,
            29.0,
            12,
            TestImageFactory.SharpJpeg(),
            Options);

        Assert.False(result.IsValid);
        Assert.Equal(ParkingMessages.PhotoTooOld, result.Error);
    }

    [Fact]
    public void Rejects_missing_location()
    {
        var now = DateTimeOffset.UtcNow;
        var result = CapturePolicy.Validate(
            "camera",
            now,
            now,
            now.AddMinutes(-1),
            0,
            0,
            12,
            TestImageFactory.SharpJpeg(),
            Options);

        Assert.False(result.IsValid);
        Assert.Equal(ParkingMessages.LocationRequired, result.Error);
    }

    [Fact]
    public void Rejects_old_exif_gallery_photo()
    {
        var now = DateTimeOffset.UtcNow;
        var result = CapturePolicy.Validate(
            "camera",
            now,
            now,
            now.AddMinutes(-1),
            41.0,
            29.0,
            12,
            TestImageFactory.JpegWithExifDate("2020:01:01 12:00:00"),
            Options);

        Assert.False(result.IsValid);
        Assert.Equal(ParkingMessages.PhotoTooOld, result.Error);
    }

    [Fact]
    public void Accepts_live_camera_photo_with_location()
    {
        var now = DateTimeOffset.UtcNow;
        var result = CapturePolicy.Validate(
            "camera",
            now,
            now,
            now.AddMinutes(-1),
            41.0082,
            28.9784,
            18,
            TestImageFactory.SharpJpeg(),
            Options);

        Assert.True(result.IsValid);
        Assert.Equal(CaptureSource.Camera, result.Source);
    }
}
