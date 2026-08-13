using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;
using System.Text.Json.Serialization;
using RentalParking.Api.Data;
using RentalParking.Api.Domain;
using RentalParking.Api.Options;
using RentalParking.Api.Services;
using RentalParking.Api.Services.Analysis;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<ParkingOptions>(builder.Configuration.GetSection(ParkingOptions.SectionName));
builder.Services.Configure<FormOptions>(options => options.MultipartBodyLengthLimit = 10_485_760);

var dataDir = Path.Combine(builder.Environment.ContentRootPath, "App_Data");
Directory.CreateDirectory(dataDir);
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite($"Data Source={Path.Combine(dataDir, "rental.db")}"));

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HeaderCurrentUser>();
builder.Services.AddSingleton<IPhotoStorage, LocalPhotoStorage>();
builder.Services.AddSingleton<ImageQualityAnalyzer>();
builder.Services.AddSingleton<UnavailableParkingSceneAnalyzer>();
builder.Services.AddSingleton<LocalParkingSceneAnalyzer>();
builder.Services.AddHttpClient<OpenAiParkingSceneAnalyzer>((sp, client) =>
{
    var options = sp.GetRequiredService<IOptions<ParkingOptions>>().Value;
    client.BaseAddress = new Uri(string.IsNullOrWhiteSpace(options.BaseUrl)
        ? "https://api.openai.com/v1/"
        : options.BaseUrl);
    client.Timeout = TimeSpan.FromSeconds(45);
});
builder.Services.AddScoped<IParkingSceneAnalyzer>(sp =>
{
    var options = sp.GetRequiredService<IOptions<ParkingOptions>>().Value;
    var key = string.IsNullOrWhiteSpace(options.ApiKey)
        ? Environment.GetEnvironmentVariable("OPENAI_API_KEY")
        : options.ApiKey;

    if (string.Equals(options.Provider, "OpenAI", StringComparison.OrdinalIgnoreCase)
        && !string.IsNullOrWhiteSpace(key))
    {
        return sp.GetRequiredService<OpenAiParkingSceneAnalyzer>();
    }

    return sp.GetRequiredService<LocalParkingSceneAnalyzer>();
});
builder.Services.AddScoped<ParkingInspectionPipeline>();
builder.Services.AddScoped<EndRentalService>();
builder.Services.AddControllers()
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddOpenApi();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.EnsureCreatedAsync();
    await DbSeeder.SeedAsync(db);
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

var storagePath = Path.Combine(app.Environment.ContentRootPath, "storage");
Directory.CreateDirectory(storagePath);
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(storagePath),
    RequestPath = "/storage"
});

app.MapControllers();

if (app.Environment.IsDevelopment())
{
    app.MapPost("/api/dev/reset-rental", async (AppDbContext db) =>
    {
        db.ParkingReviews.RemoveRange(db.ParkingReviews);
        db.ParkingInspections.RemoveRange(db.ParkingInspections);
        db.EndRentalSessions.RemoveRange(db.EndRentalSessions);
        db.Rentals.RemoveRange(db.Rentals);
        await db.SaveChangesAsync();

        var vehicle = await db.Vehicles.FindAsync(DemoIds.VehicleId);
        if (vehicle is not null)
        {
            vehicle.Plate = "34 SM 100";
            vehicle.Model = "Paylaşımlı scooter";
        }

        db.Rentals.Add(new Rental
        {
            Id = DemoIds.RentalId,
            UserId = DemoIds.UserId,
            VehicleId = DemoIds.VehicleId,
            StartedAt = DateTimeOffset.UtcNow.AddHours(-1),
            Status = RentalStatus.Active
        });
        await db.SaveChangesAsync();
        return Results.Ok(new { message = "Aktif kiralama sıfırlandı." });
    });
}

app.Run();

public partial class Program;
