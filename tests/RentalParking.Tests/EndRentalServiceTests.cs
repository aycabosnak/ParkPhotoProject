using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RentalParking.Api.Contracts;
using RentalParking.Api.Data;
using RentalParking.Api.Domain;
using RentalParking.Api.Options;
using RentalParking.Api.Services;
using RentalParking.Api.Services.Analysis;

namespace RentalParking.Tests;

public sealed class EndRentalServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _db;
    private readonly MemoryPhotoStorage _photos = new();
    private readonly FakeParkingSceneAnalyzer _analyzer = new();
    private readonly EndRentalService _service;
    private readonly Guid _userId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private readonly Guid _rentalId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    public EndRentalServiceTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options;
        _db = new AppDbContext(options);
        _db.Database.EnsureCreated();

        var parking = Options.Create(new ParkingOptions
        {
            MinConfidence = 0.7,
            ReviewAfterAttempts = 3,
            MaxPhotoAgeSeconds = 120,
            SessionMinutes = 15,
            MinWidth = 640,
            MinHeight = 480,
            MaxUploadBytes = 10 * 1024 * 1024,
            MaxLocationAccuracyMeters = 150
        });

        _service = new EndRentalService(
            _db,
            _photos,
            new ImageQualityAnalyzer(parking),
            new ParkingInspectionPipeline(new ImageQualityAnalyzer(parking), _analyzer),
            parking);

        Seed();
    }

    [Fact]
    public async Task Approves_parking_and_stores_photo_with_location()
    {
        _analyzer.Next = ParkingSceneResult.Approved(0.9);
        var session = await _service.StartSessionAsync(_rentalId, _userId, CancellationToken.None);

        var result = await _service.InspectAsync(_rentalId, _userId, LivePhoto(session.SessionId), CancellationToken.None);

        Assert.Equal("approved", result.Outcome);
        Assert.True(result.RentalEnded);
        Assert.Equal(ParkingMessages.Approved, result.Message);

        var rental = await _db.Rentals.AsNoTracking().SingleAsync(x => x.Id == _rentalId);
        Assert.Equal(RentalStatus.Completed, rental.Status);
        Assert.NotNull(rental.EndPhotoPath);
        Assert.Equal(41.0082, rental.EndLatitude);
        Assert.Equal(28.9784, rental.EndLongitude);
        Assert.True(_photos.Files.ContainsKey(rental.EndPhotoPath!));
    }

    [Fact]
    public async Task Rejects_blocking_parking_without_ending_rental()
    {
        _analyzer.Next = ParkingSceneResult.Rejected(
            ParkingIssue.BlockingPedestrianPath,
            ParkingMessages.ForIssue(ParkingIssue.BlockingPedestrianPath),
            0.93);
        var session = await _service.StartSessionAsync(_rentalId, _userId, CancellationToken.None);

        var result = await _service.InspectAsync(_rentalId, _userId, LivePhoto(session.SessionId), CancellationToken.None);

        Assert.Equal("rejected", result.Outcome);
        Assert.False(result.RentalEnded);
        Assert.Contains("Yaya yolunu kapatıyor", result.Message);
        Assert.Contains(ParkingMessages.MoveAndRetry, result.Message);
        Assert.False(result.CanSubmitForReview);

        var rental = await _db.Rentals.AsNoTracking().SingleAsync(x => x.Id == _rentalId);
        Assert.Equal(RentalStatus.Active, rental.Status);
        Assert.Null(rental.EndedAt);
        Assert.Equal(1, rental.UnsuccessfulPhotoAttempts);
    }

    [Fact]
    public async Task Asks_for_a_clearer_photo_when_evaluation_is_uncertain()
    {
        _analyzer.Next = ParkingSceneResult.Unclear(ParkingMessages.CannotEvaluate, 0.1);
        var session = await _service.StartSessionAsync(_rentalId, _userId, CancellationToken.None);

        var result = await _service.InspectAsync(_rentalId, _userId, LivePhoto(session.SessionId), CancellationToken.None);

        Assert.Equal("unclear", result.Outcome);
        Assert.False(result.RentalEnded);
        Assert.Equal(ParkingMessages.CannotEvaluate, result.Message);
        Assert.Equal(RentalStatus.Active, (await _db.Rentals.FindAsync(_rentalId))!.Status);
    }

    [Fact]
    public async Task Rejects_gallery_upload()
    {
        var session = await _service.StartSessionAsync(_rentalId, _userId, CancellationToken.None);
        var form = LivePhoto(session.SessionId);
        form.CaptureSource = "gallery";

        var ex = await Assert.ThrowsAsync<EndRentalException>(
            () => _service.InspectAsync(_rentalId, _userId, form, CancellationToken.None));

        Assert.Equal(400, ex.StatusCode);
        Assert.Equal(ParkingMessages.CameraRequired, ex.Message);
        Assert.Equal(RentalStatus.Active, (await _db.Rentals.FindAsync(_rentalId))!.Status);
    }

    [Fact]
    public async Task Enables_review_after_three_failed_attempts_and_keeps_evidence()
    {
        _analyzer.Next = ParkingSceneResult.Unclear(ParkingMessages.CannotEvaluate);
        var session = await _service.StartSessionAsync(_rentalId, _userId, CancellationToken.None);

        InspectResponse last = null!;
        for (var i = 0; i < 3; i++)
        {
            last = await _service.InspectAsync(_rentalId, _userId, LivePhoto(session.SessionId), CancellationToken.None);
        }

        Assert.False(last.RentalEnded);
        Assert.True(last.CanSubmitForReview);

        var submitted = await _service.SubmitForReviewAsync(_rentalId, _userId, CancellationToken.None);
        Assert.Equal(ParkingMessages.ReviewSubmitted, submitted.Message);

        var rental = await _db.Rentals.AsNoTracking().SingleAsync(x => x.Id == _rentalId);
        Assert.Equal(RentalStatus.PendingReview, rental.Status);
        Assert.NotNull(rental.EndPhotoPath);
        Assert.Equal(41.0082, rental.EndLatitude);
        Assert.Equal(28.9784, rental.EndLongitude);
        Assert.True(_db.ParkingReviews.Any(x => x.Id == submitted.ReviewId));
    }

    [Fact]
    public async Task Asks_for_a_new_photo_when_image_is_too_dark()
    {
        var session = await _service.StartSessionAsync(_rentalId, _userId, CancellationToken.None);
        var form = LivePhoto(session.SessionId);
        form.Photo = TestImageFactory.FormFile(TestImageFactory.BlackJpeg());

        var result = await _service.InspectAsync(_rentalId, _userId, form, CancellationToken.None);

        Assert.Equal("unclear", result.Outcome);
        Assert.False(result.RentalEnded);
        Assert.Equal(ParkingMessages.TooDark, result.Message);
        Assert.Equal(RentalStatus.Active, (await _db.Rentals.FindAsync(_rentalId))!.Status);
    }

    [Fact]
    public async Task Does_not_offer_review_before_threshold()
    {
        _analyzer.Next = ParkingSceneResult.Rejected(
            ParkingIssue.OutsideParkingArea,
            ParkingMessages.ForIssue(ParkingIssue.OutsideParkingArea),
            0.8);
        var session = await _service.StartSessionAsync(_rentalId, _userId, CancellationToken.None);
        await _service.InspectAsync(_rentalId, _userId, LivePhoto(session.SessionId), CancellationToken.None);

        var ex = await Assert.ThrowsAsync<EndRentalException>(
            () => _service.SubmitForReviewAsync(_rentalId, _userId, CancellationToken.None));

        Assert.Equal(ParkingMessages.ReviewNotAvailableYet, ex.Message);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    private void Seed()
    {
        _db.Users.Add(new UserAccount { Id = _userId, FullName = "Test User" });
        _db.Vehicles.Add(new Vehicle { Id = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc"), Plate = "34 SM 100", Model = "Scooter" });
        _db.Rentals.Add(new Rental
        {
            Id = _rentalId,
            UserId = _userId,
            VehicleId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc"),
            StartedAt = DateTimeOffset.UtcNow.AddHours(-1),
            Status = RentalStatus.Active
        });
        _db.SaveChanges();
    }

    private static InspectForm LivePhoto(Guid sessionId) => new()
    {
        SessionId = sessionId,
        Photo = TestImageFactory.FormFile(TestImageFactory.SharpJpeg()),
        Latitude = 41.0082,
        Longitude = 28.9784,
        AccuracyMeters = 12,
        CapturedAt = DateTimeOffset.UtcNow,
        CaptureSource = "camera"
    };
}

internal sealed class FakeParkingSceneAnalyzer : IParkingSceneAnalyzer
{
    public ParkingSceneResult Next { get; set; } = ParkingSceneResult.Unclear(ParkingMessages.CannotEvaluate);

    public Task<ParkingSceneResult> AnalyzeAsync(byte[] jpegBytes, CancellationToken cancellationToken) =>
        Task.FromResult(Next);
}

internal sealed class MemoryPhotoStorage : IPhotoStorage
{
    public Dictionary<string, byte[]> Files { get; } = new(StringComparer.Ordinal);

    public Task<string> SaveAsync(Guid rentalId, Guid inspectionId, byte[] jpegBytes, CancellationToken cancellationToken)
    {
        var path = $"storage/parking-photos/{rentalId:N}/{inspectionId:N}.jpg";
        Files[path] = jpegBytes;
        return Task.FromResult(path);
    }

    public string ToPublicUrl(string relativePath) => "/" + relativePath.TrimStart('/');
}
