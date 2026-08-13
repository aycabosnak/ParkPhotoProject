using Microsoft.AspNetCore.Http;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Metadata.Profiles.Exif;
using SixLabors.ImageSharp.PixelFormats;

namespace RentalParking.Tests;

internal static class TestImageFactory
{
    public static byte[] SharpJpeg(int width = 800, int height = 600)
    {
        using var image = new Image<Rgba32>(width, height);
        image.ProcessPixelRows(accessor =>
        {
            for (var y = 0; y < height; y++)
            {
                var row = accessor.GetRowSpan(y);
                for (var x = 0; x < width; x++)
                {
                    var on = ((x / 8) + (y / 8)) % 2 == 0;
                    var tone = (byte)(on ? 40 + (x % 80) : 180 + (y % 40));
                    row[x] = new Rgba32(tone, (byte)(255 - tone), (byte)((x + y) % 255));
                }
            }
        });

        using var ms = new MemoryStream();
        image.SaveAsJpeg(ms);
        return ms.ToArray();
    }

    public static byte[] BlackJpeg()
    {
        using var image = new Image<Rgba32>(800, 600, Color.Black);
        using var ms = new MemoryStream();
        image.SaveAsJpeg(ms);
        return ms.ToArray();
    }

    public static Image<Rgba32> ParkingBay()
    {
        var image = new Image<Rgba32>(800, 600, new Rgba32(72, 74, 78));
        FillRect(image, 260, 310, 280, 170, new Rgba32(18, 24, 48));
        FillRect(image, 80, 420, 18, 140, new Rgba32(230, 230, 230));
        FillRect(image, 80, 542, 160, 18, new Rgba32(230, 230, 230));
        FillRect(image, 700, 420, 18, 140, new Rgba32(230, 230, 230));
        FillRect(image, 560, 542, 158, 18, new Rgba32(230, 230, 230));
        AddNoise(image, 7);
        return image;
    }

    public static Image<Rgba32> Crosswalk()
    {
        var image = new Image<Rgba32>(800, 600);
        image.ProcessPixelRows(accessor =>
        {
            for (var y = 0; y < 600; y++)
            {
                var on = (y / 22) % 2 == 0;
                var tone = on ? new Rgba32(245, 245, 245) : new Rgba32(52, 52, 52);
                var row = accessor.GetRowSpan(y);
                for (var x = 0; x < 800; x++)
                {
                    row[x] = tone;
                }
            }
        });
        FillRect(image, 270, 220, 240, 140, new Rgba32(16, 20, 36));
        return image;
    }

    public static Image<Rgba32> Sidewalk()
    {
        var image = new Image<Rgba32>(800, 600);
        image.ProcessPixelRows(accessor =>
        {
            for (var y = 0; y < 600; y++)
            {
                var row = accessor.GetRowSpan(y);
                for (var x = 0; x < 800; x++)
                {
                    var on = ((x / 28) + (y / 28)) % 2 == 0;
                    row[x] = on ? new Rgba32(168, 166, 160) : new Rgba32(198, 196, 188);
                }
            }
        });
        FillRect(image, 280, 300, 230, 150, new Rgba32(22, 26, 40));
        return image;
    }

    public static Image<Rgba32> RoadWithLane()
    {
        var image = new Image<Rgba32>(800, 600, new Rgba32(48, 50, 52));
        FillRect(image, 0, 250, 800, 10, new Rgba32(230, 200, 40));
        FillRect(image, 270, 320, 250, 150, new Rgba32(16, 20, 38));
        return image;
    }

    public static Image<Rgba32> BuildingEntrance()
    {
        var image = new Image<Rgba32>(800, 600, new Rgba32(186, 168, 148));
        FillRect(image, 330, 20, 140, 320, new Rgba32(18, 16, 14));
        FillRect(image, 270, 340, 250, 160, new Rgba32(20, 24, 42));
        return image;
    }

    private static void FillRect(Image<Rgba32> image, int x, int y, int w, int h, Rgba32 color)
    {
        var x1 = Math.Min(image.Width, x + w);
        var y1 = Math.Min(image.Height, y + h);
        x = Math.Max(0, x);
        y = Math.Max(0, y);
        image.ProcessPixelRows(accessor =>
        {
            for (var yy = y; yy < y1; yy++)
            {
                var row = accessor.GetRowSpan(yy);
                for (var xx = x; xx < x1; xx++)
                {
                    row[xx] = color;
                }
            }
        });
    }

    private static void AddNoise(Image<Rgba32> image, int amplitude)
    {
        var random = new Random(7);
        image.ProcessPixelRows(accessor =>
        {
            for (var y = 0; y < image.Height; y++)
            {
                var row = accessor.GetRowSpan(y);
                for (var x = 0; x < image.Width; x++)
                {
                    var n = random.Next(-amplitude, amplitude + 1);
                    var p = row[x];
                    row[x] = new Rgba32(
                        (byte)Math.Clamp(p.R + n, 0, 255),
                        (byte)Math.Clamp(p.G + n, 0, 255),
                        (byte)Math.Clamp(p.B + n, 0, 255));
                }
            }
        });
    }

    public static byte[] JpegWithExifDate(string dateTimeOriginal)
    {
        using var image = Image.Load<Rgba32>(SharpJpeg());
        image.Metadata.ExifProfile = new ExifProfile();
        image.Metadata.ExifProfile.SetValue(ExifTag.DateTimeOriginal, dateTimeOriginal);
        using var ms = new MemoryStream();
        image.SaveAsJpeg(ms);
        return ms.ToArray();
    }

    public static IFormFile FormFile(byte[] bytes, string contentType = "image/jpeg") =>
        new InMemoryFormFile(bytes, contentType);
}

internal sealed class InMemoryFormFile : IFormFile
{
    private readonly byte[] _bytes;

    public InMemoryFormFile(byte[] bytes, string contentType)
    {
        _bytes = bytes;
        ContentType = contentType;
        Length = bytes.Length;
        Name = "Photo";
        FileName = "parking.jpg";
        Headers = new HeaderDictionary();
    }

    public string ContentType { get; }
    public string ContentDisposition => $"form-data; name=\"{Name}\"; filename=\"{FileName}\"";
    public IHeaderDictionary Headers { get; }
    public long Length { get; }
    public string Name { get; }
    public string FileName { get; }

    public void CopyTo(Stream target) => target.Write(_bytes);
    public Task CopyToAsync(Stream target, CancellationToken cancellationToken) =>
        target.WriteAsync(_bytes, cancellationToken).AsTask();

    public Stream OpenReadStream() => new MemoryStream(_bytes, writable: false);
}
