using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using RentalParking.Api.Domain;
using RentalParking.Api.Options;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Processing;

namespace RentalParking.Api.Services.Analysis;

public sealed class OpenAiParkingSceneAnalyzer(
    HttpClient httpClient,
    IOptions<ParkingOptions> options,
    ILogger<OpenAiParkingSceneAnalyzer> logger) : IParkingSceneAnalyzer
{
    private readonly ParkingOptions _options = options.Value;

    public async Task<ParkingSceneResult> AnalyzeAsync(byte[] jpegBytes, CancellationToken cancellationToken)
    {
        var apiKey = ResolveApiKey();
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return ParkingSceneResult.Unclear(ParkingMessages.CannotEvaluate);
        }

        try
        {
            var payload = BuildPayload(ToVisionJpeg(jpegBytes), apiKey);
            using var response = await httpClient.SendAsync(payload, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Vision API failed with {Status}: {Body}", (int)response.StatusCode, body);
                return ParkingSceneResult.Unclear(ParkingMessages.CannotEvaluate);
            }

            using var doc = JsonDocument.Parse(body);
            var content = doc.RootElement
                .GetProperty("choices")[0]
                .GetProperty("message")
                .GetProperty("content")
                .GetString();

            return ParkingVisionParser.Parse(content, _options.MinConfidence);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Parking scene analysis failed");
            return ParkingSceneResult.Unclear(ParkingMessages.CannotEvaluate);
        }
    }

    private string? ResolveApiKey()
    {
        if (!string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            return _options.ApiKey;
        }

        return Environment.GetEnvironmentVariable("OPENAI_API_KEY");
    }

    private HttpRequestMessage BuildPayload(byte[] jpegBytes, string apiKey)
    {
        var dataUrl = "data:image/jpeg;base64," + Convert.ToBase64String(jpegBytes);
        var requestBody = new
        {
            model = _options.Model,
            temperature = 0,
            max_tokens = 400,
            response_format = new { type = "json_object" },
            messages = new object[]
            {
                new
                {
                    role = "system",
                    content = """
                        You are a parking compliance inspector for a shared-mobility fleet (cars, scooters, mopeds, bikes).
                        The renter just took this live photo to end the rental. Decide if parking is acceptable.
                        REJECT if the vehicle blocks a roadway, sidewalk/pavement, building entrance, pedestrian crossing, or pedestrian path.
                        REJECT if the vehicle is clearly outside a legitimate parking / drop-off area.
                        APPROVE only if the vehicle is in a legitimate parking area and does not obstruct traffic, pedestrians, or building access.
                        UNCLEAR if the image is blurry, dark, distant, the vehicle is not visible, or surroundings cannot be judged confidently.
                        Be conservative: if unsure, return unclear rather than approved.
                        Return JSON:
                        {
                          "image_clear": true,
                          "vehicle_visible": true,
                          "decision": "approved" | "rejected" | "unclear",
                          "issue": "blocking_road" | "blocking_sidewalk" | "blocking_building_entrance" | "blocking_crosswalk" | "blocking_pedestrian_path" | "outside_parking_area" | "vehicle_not_visible" | null,
                          "confidence": 0.0,
                          "reason_tr": "kısa Türkçe açıklama"
                        }
                        """
                },
                new
                {
                    role = "user",
                    content = new object[]
                    {
                        new { type = "text", text = "Bu park fotoğrafını kiralama bitirme kuralına göre değerlendir." },
                        new { type = "image_url", image_url = new { url = dataUrl } }
                    }
                }
            }
        };

        var request = new HttpRequestMessage(HttpMethod.Post, "chat/completions")
        {
            Content = new StringContent(JsonSerializer.Serialize(requestBody), Encoding.UTF8, "application/json")
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        return request;
    }

    private static byte[] ToVisionJpeg(byte[] imageBytes)
    {
        using var image = Image.Load(imageBytes);
        image.Mutate(ctx => ctx.Resize(new ResizeOptions
        {
            Size = new Size(1024, 1024),
            Mode = ResizeMode.Max
        }));

        using var ms = new MemoryStream();
        image.SaveAsJpeg(ms, new SixLabors.ImageSharp.Formats.Jpeg.JpegEncoder { Quality = 80 });
        return ms.ToArray();
    }
}
