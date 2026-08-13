using Microsoft.Extensions.Options;
using RentalParking.Api.Domain;
using RentalParking.Api.Options;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace RentalParking.Api.Services.Analysis;

public sealed class ImageQualityAnalyzer(IOptions<ParkingOptions> options)
{
    private readonly ParkingOptions _options = options.Value;

    public ImageQualityResult Evaluate(byte[] imageBytes)
    {
        try
        {
            using var image = Image.Load<Rgba32>(imageBytes);

            if (image.Width < _options.MinWidth || image.Height < _options.MinHeight)
            {
                return ImageQualityResult.Fail(ParkingIssue.PhotoUnclear, ParkingMessages.TooSmall);
            }

            using var sample = image.Clone(ctx => ctx.Resize(new ResizeOptions
            {
                Size = new Size(160, 160),
                Mode = ResizeMode.Max
            }));

            var stats = Measure(sample);
            if (stats.Mean < 32)
            {
                return ImageQualityResult.Fail(ParkingIssue.PhotoUnclear, ParkingMessages.TooDark);
            }

            if (stats.Mean > 245)
            {
                return ImageQualityResult.Fail(ParkingIssue.PhotoUnclear, ParkingMessages.TooBright);
            }

            if (stats.LaplacianVariance < 12)
            {
                return ImageQualityResult.Fail(ParkingIssue.PhotoUnclear, ParkingMessages.TooBlurry);
            }

            return ImageQualityResult.Ok();
        }
        catch
        {
            return ImageQualityResult.Fail(ParkingIssue.PhotoUnclear, ParkingMessages.CannotEvaluate);
        }
    }

    public byte[] ToInspectionJpeg(byte[] imageBytes)
    {
        using var image = Image.Load(imageBytes);
        image.Mutate(ctx => ctx.Resize(new ResizeOptions
        {
            Size = new Size(1600, 1600),
            Mode = ResizeMode.Max
        }));

        using var ms = new MemoryStream();
        image.SaveAsJpeg(ms, new SixLabors.ImageSharp.Formats.Jpeg.JpegEncoder { Quality = 85 });
        return ms.ToArray();
    }

    private static (double Mean, double LaplacianVariance) Measure(Image<Rgba32> image)
    {
        var width = image.Width;
        var height = image.Height;
        var gray = new double[height, width];
        double sum = 0;
        var count = width * height;

        image.ProcessPixelRows(accessor =>
        {
            for (var y = 0; y < height; y++)
            {
                var row = accessor.GetRowSpan(y);
                for (var x = 0; x < width; x++)
                {
                    var pixel = row[x];
                    var luminance = 0.299 * pixel.R + 0.587 * pixel.G + 0.114 * pixel.B;
                    gray[y, x] = luminance;
                    sum += luminance;
                }
            }
        });

        var mean = sum / count;
        double lapSum = 0;
        double lapSq = 0;
        var lapCount = 0;

        for (var y = 1; y < height - 1; y++)
        {
            for (var x = 1; x < width - 1; x++)
            {
                var laplacian = gray[y, x + 1] + gray[y, x - 1] + gray[y + 1, x] + gray[y - 1, x] - 4 * gray[y, x];
                lapSum += laplacian;
                lapSq += laplacian * laplacian;
                lapCount++;
            }
        }

        var lapMean = lapSum / lapCount;
        var variance = lapSq / lapCount - lapMean * lapMean;
        return (mean, variance);
    }
}
