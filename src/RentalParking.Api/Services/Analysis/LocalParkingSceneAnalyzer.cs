using RentalParking.Api.Domain;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace RentalParking.Api.Services.Analysis;

/// <summary>
/// OpenAI yokken kullanılan kural tabanlı sahne denetimi.
/// Belirsizse onaylamaz; yaya geçidi, yol çizgisi, kaldırım dokusu ve kapı boşluğunu ayırır.
/// </summary>
public sealed class LocalParkingSceneAnalyzer : IParkingSceneAnalyzer
{
    public Task<ParkingSceneResult> AnalyzeAsync(byte[] jpegBytes, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var image = Image.Load<Rgba32>(jpegBytes);
        return Task.FromResult(Classify(image));
    }

    public static ParkingSceneResult Classify(Image<Rgba32> source)
    {
        using var sample = source.Clone(ctx => ctx.Resize(new ResizeOptions
        {
            Size = new Size(320, 240),
            Mode = ResizeMode.Max
        }));

        var scores = SceneScores.From(sample);

        if (scores.Stripe >= 0.55)
        {
            return ParkingSceneResult.Rejected(
                ParkingIssue.BlockingCrosswalk,
                ParkingMessages.ForIssue(ParkingIssue.BlockingCrosswalk),
                Clamp(scores.Stripe),
                scores.ToJson());
        }

        if (scores.YellowLane >= 0.45)
        {
            return ParkingSceneResult.Rejected(
                ParkingIssue.BlockingRoad,
                ParkingMessages.ForIssue(ParkingIssue.BlockingRoad),
                Clamp(scores.YellowLane),
                scores.ToJson());
        }

        if (scores.Entrance >= 0.48)
        {
            return ParkingSceneResult.Rejected(
                ParkingIssue.BlockingBuildingEntrance,
                ParkingMessages.ForIssue(ParkingIssue.BlockingBuildingEntrance),
                Clamp(scores.Entrance),
                scores.ToJson());
        }

        if (scores.Walkway >= 0.42)
        {
            var issue = scores.WalkwayLight ? ParkingIssue.BlockingSidewalk : ParkingIssue.BlockingPedestrianPath;
            return ParkingSceneResult.Rejected(issue, ParkingMessages.ForIssue(issue), Clamp(scores.Walkway), scores.ToJson());
        }

        if (scores.Vehicle < 0.22)
        {
            return ParkingSceneResult.Unclear(ParkingMessages.VehicleNotVisible, scores.Vehicle, scores.ToJson());
        }

        if (scores.Asphalt >= 0.4 && scores.MaxObstruction < 0.4)
        {
            return ParkingSceneResult.Approved(Math.Max(0.72, scores.Vehicle), scores.ToJson());
        }

        return ParkingSceneResult.Unclear(ParkingMessages.CannotEvaluate, scores.Vehicle, scores.ToJson());
    }

    private static double Clamp(double value) => Math.Clamp(value, 0.7, 0.98);
}

internal readonly record struct SceneScores(
    double Stripe,
    double YellowLane,
    double Walkway,
    double Entrance,
    double Vehicle,
    double Asphalt,
    bool WalkwayLight,
    double MaxObstruction)
{
    public string ToJson() =>
        $$"""{"stripe":{{Stripe:0.00}},"yellow_lane":{{YellowLane:0.00}},"walkway":{{Walkway:0.00}},"entrance":{{Entrance:0.00}},"vehicle":{{Vehicle:0.00}},"asphalt":{{Asphalt:0.00}}}""";

    public static SceneScores From(Image<Rgba32> image)
    {
        var width = image.Width;
        var height = image.Height;
        var lum = new double[height, width];
        var yellow = 0;
        double lumSum = 0;
        var pixels = width * height;

        image.ProcessPixelRows(accessor =>
        {
            for (var y = 0; y < height; y++)
            {
                var row = accessor.GetRowSpan(y);
                for (var x = 0; x < width; x++)
                {
                    var p = row[x];
                    var value = 0.299 * p.R + 0.587 * p.G + 0.114 * p.B;
                    lum[y, x] = value;
                    lumSum += value;
                    if (IsYellowLanePixel(p))
                    {
                        yellow++;
                    }
                }
            }
        });

        var mean = lumSum / pixels;
        var stripe = StripeScore(lum, height, width);
        var walkway = WalkwayScore(lum, height, width, out var walkwayLight);
        var entrance = EntranceScore(lum, height, width);
        var vehicle = VehicleScore(lum, height, width, mean);
        var asphalt = AsphaltScore(mean, stripe, walkway);
        var yellowLane = Math.Min(1, yellow / (pixels * 0.012));
        var grid = GridScore(lum, height, width);
        if (grid > walkway && mean >= 118)
        {
            walkway = grid;
            walkwayLight = true;
        }
        var maxObstruction = Math.Max(Math.Max(stripe, yellowLane), Math.Max(walkway, entrance));

        return new SceneScores(stripe, yellowLane, walkway, entrance, vehicle, asphalt, walkwayLight, maxObstruction);
    }

    private static bool IsYellowLanePixel(Rgba32 p) =>
        p.R > 140 && p.G > 115 && p.B < 110 && p.R + p.G > p.B * 3;

    private static double StripeScore(double[,] lum, int height, int width)
    {
        var rowMean = new double[height];
        var colMean = new double[width];

        for (var y = 0; y < height; y++)
        {
            double sum = 0;
            for (var x = 0; x < width; x++)
            {
                sum += lum[y, x];
                colMean[x] += lum[y, x];
            }

            rowMean[y] = sum / width;
        }

        for (var x = 0; x < width; x++)
        {
            colMean[x] /= height;
        }

        var row = RegularTransitionScore(rowMean, 28);
        var col = RegularTransitionScore(colMean, 28);
        return Math.Max(row, col);
    }

    private static double RegularTransitionScore(double[] profile, double threshold)
    {
        var crossings = 0;
        var last = 0;
        for (var i = 1; i < profile.Length; i++)
        {
            var delta = profile[i] - profile[i - 1];
            var dir = delta > threshold ? 1 : delta < -threshold ? -1 : 0;
            if (dir != 0 && dir != last)
            {
                crossings++;
                last = dir;
            }
        }

        if (crossings < 6)
        {
            return crossings / 12.0;
        }

        return Math.Min(1, (crossings - 4) / 10.0);
    }

    private static double WalkwayScore(double[,] lum, int height, int width, out bool light)
    {
        var y0 = height / 2;
        double localVar = 0;
        double regionMean = 0;
        var count = 0;

        for (var y = y0; y < height - 1; y++)
        {
            for (var x = 1; x < width - 1; x++)
            {
                var center = lum[y, x];
                var gx = lum[y, x + 1] - lum[y, x - 1];
                var gy = lum[y + 1, x] - lum[y - 1, x];
                localVar += gx * gx + gy * gy;
                regionMean += center;
                count++;
            }
        }

        regionMean /= count;
        var edge = Math.Sqrt(localVar / count);
        light = regionMean >= 125;
        if (regionMean < 118)
        {
            return 0;
        }

        var brightness = Math.Clamp((regionMean - 118) / 60.0, 0, 1);
        var texture = Math.Clamp((edge - 14) / 40.0, 0, 1);
        return 0.35 + 0.65 * Math.Max(brightness, texture);
    }

    private static double GridScore(double[,] lum, int height, int width)
    {
        double rowTransitions = 0;
        var rows = 0;
        for (var y = height / 2; y < height; y += 2)
        {
            var crossings = 0;
            for (var x = 1; x < width; x++)
            {
                if (Math.Abs(lum[y, x] - lum[y, x - 1]) > 16)
                {
                    crossings++;
                }
            }

            rowTransitions += crossings;
            rows++;
        }

        var avg = rowTransitions / Math.Max(1, rows);
        if (avg < 10)
        {
            return 0;
        }

        return Math.Min(1, avg / 22.0);
    }

    private static double EntranceScore(double[,] lum, int height, int width)
    {
        var best = 0.0;
        var winW = Math.Max(24, width / 6);
        var winH = Math.Max(48, height / 2);
        var maxY = Math.Max(0, height / 2 - 8);

        for (var y = 0; y <= maxY && y <= height - winH; y += 8)
        {
            for (var x = 0; x <= width - winW; x += 8)
            {
                double sum = 0;
                for (var yy = y; yy < y + winH; yy++)
                {
                    for (var xx = x; xx < x + winW; xx++)
                    {
                        sum += lum[yy, xx];
                    }
                }

                var avg = sum / (winW * winH);
                if (avg > 42)
                {
                    continue;
                }

                var surround = SurroundMean(lum, height, width, x, y, winW, winH);
                if (surround - avg < 55)
                {
                    continue;
                }

                var aspect = winH / (double)winW;
                var darkness = Math.Clamp((42 - avg) / 42.0, 0, 1);
                var score = darkness * Math.Clamp((aspect - 1.2) / 1.2, 0, 1);
                if (score > best)
                {
                    best = score;
                }
            }
        }

        return best;
    }

    private static double SurroundMean(double[,] lum, int height, int width, int x, int y, int winW, int winH)
    {
        var x0 = Math.Max(0, x - 12);
        var y0 = Math.Max(0, y - 12);
        var x1 = Math.Min(width, x + winW + 12);
        var y1 = Math.Min(height, y + winH + 12);
        double sum = 0;
        var count = 0;

        for (var yy = y0; yy < y1; yy++)
        {
            for (var xx = x0; xx < x1; xx++)
            {
                var inside = xx >= x && xx < x + winW && yy >= y && yy < y + winH;
                if (inside)
                {
                    continue;
                }

                sum += lum[yy, xx];
                count++;
            }
        }

        return count == 0 ? 0 : sum / count;
    }

    private static double VehicleScore(double[,] lum, int height, int width, double mean)
    {
        var x0 = width / 5;
        var x1 = width - x0;
        var y0 = height / 5;
        var y1 = height - height / 8;
        var objectPixels = 0;
        var regionPixels = 0;

        for (var y = y0; y < y1; y++)
        {
            for (var x = x0; x < x1; x++)
            {
                regionPixels++;
                if (Math.Abs(lum[y, x] - mean) > 28)
                {
                    objectPixels++;
                }
            }
        }

        var ratio = objectPixels / (double)regionPixels;
        if (ratio is < 0.06 or > 0.72)
        {
            return Math.Clamp(ratio < 0.06 ? ratio * 2 : 0.2, 0, 1);
        }

        return Math.Clamp(0.25 + ratio, 0, 1);
    }

    private static double AsphaltScore(double mean, double stripe, double walkway)
    {
        if (mean is < 28 or > 115 || stripe > 0.4 || walkway > 0.4)
        {
            return 0;
        }

        return Math.Clamp(1 - Math.Abs(mean - 70) / 70.0, 0, 1);
    }
}
