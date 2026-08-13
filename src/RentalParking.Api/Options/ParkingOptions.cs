namespace RentalParking.Api.Options;

public sealed class ParkingOptions
{
    public const string SectionName = "ParkingAnalysis";

    public string Provider { get; set; } = "OpenAI";
    public string ApiKey { get; set; } = "";
    public string BaseUrl { get; set; } = "https://api.openai.com/v1/";
    public string Model { get; set; } = "gpt-4o-mini";
    public double MinConfidence { get; set; } = 0.7;
    public int ReviewAfterAttempts { get; set; } = 3;
    public int MaxPhotoAgeSeconds { get; set; } = 120;
    public int SessionMinutes { get; set; } = 15;
    public int MinWidth { get; set; } = 640;
    public int MinHeight { get; set; } = 480;
    public int MaxUploadBytes { get; set; } = 10 * 1024 * 1024;
    public double MaxLocationAccuracyMeters { get; set; } = 150;
}
