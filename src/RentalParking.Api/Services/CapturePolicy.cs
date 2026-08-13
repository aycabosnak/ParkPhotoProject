using RentalParking.Api.Domain;
using RentalParking.Api.Options;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Metadata.Profiles.Exif;

namespace RentalParking.Api.Services;

public sealed class CaptureValidationResult
{
    public bool IsValid { get; init; }
    public string? Error { get; init; }
    public CaptureSource Source { get; init; }

    public static CaptureValidationResult Ok(CaptureSource source) => new()
    {
        IsValid = true,
        Source = source
    };

    public static CaptureValidationResult Fail(string error) => new()
    {
        IsValid = false,
        Error = error,
        Source = CaptureSource.Unknown
    };
}

public static class CapturePolicy
{
    public static CaptureValidationResult Validate(
        string captureSourceRaw,
        DateTimeOffset capturedAt,
        DateTimeOffset receivedAt,
        DateTimeOffset sessionCreatedAt,
        double latitude,
        double longitude,
        double? accuracyMeters,
        byte[] imageBytes,
        ParkingOptions options)
    {
        if (!TryParseSource(captureSourceRaw, out var source) || source != CaptureSource.Camera)
        {
            return CaptureValidationResult.Fail(ParkingMessages.CameraRequired);
        }

        if (capturedAt > receivedAt.AddSeconds(30))
        {
            return CaptureValidationResult.Fail(ParkingMessages.PhotoTooOld);
        }

        if (receivedAt - capturedAt > TimeSpan.FromSeconds(options.MaxPhotoAgeSeconds))
        {
            return CaptureValidationResult.Fail(ParkingMessages.PhotoTooOld);
        }

        if (capturedAt < sessionCreatedAt.AddSeconds(-5))
        {
            return CaptureValidationResult.Fail(ParkingMessages.PhotoTooOld);
        }

        if (latitude is < -90 or > 90 || longitude is < -180 or > 180 || (latitude == 0 && longitude == 0))
        {
            return CaptureValidationResult.Fail(ParkingMessages.LocationRequired);
        }

        if (accuracyMeters is > 0 && accuracyMeters > options.MaxLocationAccuracyMeters)
        {
            return CaptureValidationResult.Fail(ParkingMessages.LocationUnreliable);
        }

        if (LooksLikeOldGalleryPhoto(imageBytes, receivedAt, options.MaxPhotoAgeSeconds))
        {
            return CaptureValidationResult.Fail(ParkingMessages.PhotoTooOld);
        }

        return CaptureValidationResult.Ok(source);
    }

    public static bool TryParseSource(string? raw, out CaptureSource source)
    {
        source = (raw ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "camera" => CaptureSource.Camera,
            "gallery" or "library" or "photos" => CaptureSource.Gallery,
            _ => CaptureSource.Unknown
        };

        return source != CaptureSource.Unknown;
    }

    private static bool LooksLikeOldGalleryPhoto(byte[] imageBytes, DateTimeOffset receivedAt, int maxAgeSeconds)
    {
        try
        {
            using var image = Image.Load(imageBytes);
            var exif = image.Metadata.ExifProfile;
            if (exif is null)
            {
                return false;
            }

            if (!exif.TryGetValue(ExifTag.DateTimeOriginal, out var value) &&
                !exif.TryGetValue(ExifTag.DateTime, out value))
            {
                return false;
            }

            var raw = value.Value?.ToString();
            if (string.IsNullOrWhiteSpace(raw))
            {
                return false;
            }

            if (!DateTime.TryParseExact(
                    raw,
                    ["yyyy:MM:dd HH:mm:ss", "yyyy-MM-dd HH:mm:ss"],
                    System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.AssumeLocal,
                    out var taken))
            {
                return false;
            }

            var takenUtc = DateTime.SpecifyKind(taken, DateTimeKind.Local).ToUniversalTime();
            return receivedAt.UtcDateTime - takenUtc > TimeSpan.FromSeconds(maxAgeSeconds + 60);
        }
        catch
        {
            return false;
        }
    }
}
