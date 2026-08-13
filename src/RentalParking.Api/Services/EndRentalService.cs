using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RentalParking.Api.Contracts;
using RentalParking.Api.Data;
using RentalParking.Api.Domain;
using RentalParking.Api.Options;
using RentalParking.Api.Services.Analysis;

namespace RentalParking.Api.Services;

public sealed class EndRentalException(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}

public sealed class EndRentalService(
    AppDbContext db,
    IPhotoStorage photoStorage,
    ImageQualityAnalyzer qualityAnalyzer,
    ParkingInspectionPipeline pipeline,
    IOptions<ParkingOptions> optionsAccessor)
{
    private readonly ParkingOptions _options = optionsAccessor.Value;

    public async Task<ActiveRentalResponse?> GetActiveAsync(Guid userId, CancellationToken cancellationToken)
    {
        var rental = (await db.Rentals
            .Include(x => x.Vehicle)
            .Where(x => x.UserId == userId && (x.Status == RentalStatus.Active || x.Status == RentalStatus.PendingReview))
            .ToListAsync(cancellationToken))
            .OrderByDescending(x => x.StartedAt)
            .FirstOrDefault();

        return rental is null ? null : Map(rental, _options.ReviewAfterAttempts);
    }

    public async Task<EndSessionResponse> StartSessionAsync(Guid rentalId, Guid userId, CancellationToken cancellationToken)
    {
        var rental = await LoadOwnedActiveAsync(rentalId, userId, cancellationToken);
        var now = DateTimeOffset.UtcNow;

        var existing = (await db.EndRentalSessions
            .Where(x => x.RentalId == rental.Id)
            .ToListAsync(cancellationToken))
            .Where(x => !x.IsConsumed && x.ExpiresAt > now)
            .OrderByDescending(x => x.CreatedAt)
            .FirstOrDefault();

        if (existing is not null)
        {
            return MapSession(existing);
        }

        var session = new EndRentalSession
        {
            Id = Guid.NewGuid(),
            RentalId = rental.Id,
            CreatedAt = now,
            ExpiresAt = now.AddMinutes(_options.SessionMinutes)
        };

        db.EndRentalSessions.Add(session);
        await db.SaveChangesAsync(cancellationToken);
        return MapSession(session);
    }

    public async Task<InspectResponse> InspectAsync(Guid rentalId, Guid userId, InspectForm form, CancellationToken cancellationToken)
    {
        var rental = await LoadOwnedActiveAsync(rentalId, userId, cancellationToken);
        var now = DateTimeOffset.UtcNow;

        var session = await db.EndRentalSessions
            .FirstOrDefaultAsync(x => x.Id == form.SessionId && x.RentalId == rental.Id, cancellationToken)
            ?? throw new EndRentalException(400, "Geçerli bir çekim oturumu yok. Kiralamayı bitirmeyi yeniden başlatın.");

        if (!session.IsUsable(now))
        {
            throw new EndRentalException(400, "Çekim oturumu doldu. Kiralamayı bitirmeyi yeniden başlatın.");
        }

        if (form.Photo is null || form.Photo.Length == 0)
        {
            throw new EndRentalException(400, ParkingMessages.PhotoMissing);
        }

        if (form.Photo.Length > _options.MaxUploadBytes)
        {
            throw new EndRentalException(400, ParkingMessages.PhotoTooLarge);
        }

        if (!IsAllowedContentType(form.Photo.ContentType))
        {
            throw new EndRentalException(400, ParkingMessages.UnsupportedFormat);
        }

        await using var buffer = new MemoryStream();
        await form.Photo.CopyToAsync(buffer, cancellationToken);
        var originalBytes = buffer.ToArray();

        var capture = CapturePolicy.Validate(
            form.CaptureSource,
            form.CapturedAt,
            now,
            session.CreatedAt,
            form.Latitude,
            form.Longitude,
            form.AccuracyMeters,
            originalBytes,
            _options);

        if (!capture.IsValid)
        {
            throw new EndRentalException(400, capture.Error ?? ParkingMessages.CameraRequired);
        }

        var jpegBytes = qualityAnalyzer.ToInspectionJpeg(originalBytes);
        var inspectionId = Guid.NewGuid();
        var photoPath = await photoStorage.SaveAsync(rental.Id, inspectionId, jpegBytes, cancellationToken);
        var analysis = await pipeline.EvaluateAsync(jpegBytes, cancellationToken);

        if (analysis.Decision == ParkingDecision.Approved && analysis.Confidence < _options.MinConfidence)
        {
            analysis = ParkingSceneResult.Unclear(ParkingMessages.CannotEvaluate, analysis.Confidence, analysis.RawJson);
        }

        var inspection = new ParkingInspection
        {
            Id = inspectionId,
            RentalId = rental.Id,
            SessionId = session.Id,
            AttemptNumber = rental.UnsuccessfulPhotoAttempts + 1,
            CapturedAt = form.CapturedAt,
            ReceivedAt = now,
            CaptureSource = capture.Source,
            Latitude = form.Latitude,
            Longitude = form.Longitude,
            AccuracyMeters = form.AccuracyMeters,
            PhotoPath = photoPath,
            Decision = analysis.Decision,
            Issue = analysis.Issue,
            UserMessage = analysis.UserMessage,
            Confidence = analysis.Confidence,
            AnalyzerRawJson = analysis.RawJson
        };

        db.ParkingInspections.Add(inspection);

        if (analysis.Decision == ParkingDecision.Approved)
        {
            rental.Status = RentalStatus.Completed;
            rental.EndedAt = now;
            rental.EndPhotoPath = photoPath;
            rental.EndLatitude = form.Latitude;
            rental.EndLongitude = form.Longitude;
            rental.EndLocationAccuracyMeters = form.AccuracyMeters;
            rental.FinalInspectionId = inspection.Id;
            session.IsConsumed = true;
            await db.SaveChangesAsync(cancellationToken);

            return new InspectResponse(
                "approved",
                ParkingMessages.Approved,
                null,
                true,
                false,
                rental.UnsuccessfulPhotoAttempts,
                inspection.Id,
                rental.EndedAt,
                ParkingMessages.Approved);
        }

        rental.UnsuccessfulPhotoAttempts += 1;
        var rejected = analysis.Decision == ParkingDecision.Rejected;
        var reason = analysis.UserMessage;
        var message = rejected
            ? $"{reason}. {ParkingMessages.MoveAndRetry}"
            : reason;

        await db.SaveChangesAsync(cancellationToken);

        return new InspectResponse(
            rejected ? "rejected" : "unclear",
            message,
            analysis.Issue == ParkingIssue.None ? null : analysis.Issue.ToString(),
            false,
            rental.CanSubmitForReview(_options.ReviewAfterAttempts),
            rental.UnsuccessfulPhotoAttempts,
            inspection.Id,
            null,
            reason);
    }

    public async Task<ReviewSubmitResponse> SubmitForReviewAsync(Guid rentalId, Guid userId, CancellationToken cancellationToken)
    {
        var rental = await db.Rentals
            .Include(x => x.Inspections)
            .Include(x => x.Review)
            .Include(x => x.Sessions)
            .FirstOrDefaultAsync(x => x.Id == rentalId, cancellationToken)
            ?? throw new EndRentalException(404, "Kiralama bulunamadı.");

        if (rental.UserId != userId)
        {
            throw new EndRentalException(403, "Bu kiralama size ait değil.");
        }

        if (rental.Status != RentalStatus.Active)
        {
            throw new EndRentalException(409, "Bu kiralama zaten kapatılmış.");
        }

        if (!rental.CanSubmitForReview(_options.ReviewAfterAttempts))
        {
            throw new EndRentalException(400, ParkingMessages.ReviewNotAvailableYet);
        }

        var last = rental.Inspections.OrderByDescending(x => x.ReceivedAt).FirstOrDefault()
            ?? throw new EndRentalException(400, "İncelemeye göndermek için en az bir fotoğraf gerekir.");

        var now = DateTimeOffset.UtcNow;
        var review = new ParkingReview
        {
            Id = Guid.NewGuid(),
            RentalId = rental.Id,
            InspectionId = last.Id,
            SubmittedAt = now,
            Status = ReviewStatus.Pending
        };

        rental.Status = RentalStatus.PendingReview;
        rental.EndedAt = now;
        rental.EndPhotoPath = last.PhotoPath;
        rental.EndLatitude = last.Latitude;
        rental.EndLongitude = last.Longitude;
        rental.EndLocationAccuracyMeters = last.AccuracyMeters;
        rental.FinalInspectionId = last.Id;

        foreach (var session in rental.Sessions.Where(x => !x.IsConsumed))
        {
            session.IsConsumed = true;
        }

        db.ParkingReviews.Add(review);
        await db.SaveChangesAsync(cancellationToken);

        return new ReviewSubmitResponse(review.Id, ParkingMessages.ReviewSubmitted, now);
    }

    public async Task<IReadOnlyList<ReviewListItem>> ListReviewsAsync(CancellationToken cancellationToken)
    {
        var reviews = await db.ParkingReviews
            .AsNoTracking()
            .Include(x => x.Rental).ThenInclude(x => x.Vehicle)
            .Include(x => x.Rental).ThenInclude(x => x.User)
            .Include(x => x.Inspection)
            .ToListAsync(cancellationToken);

        return reviews
            .OrderByDescending(x => x.SubmittedAt)
            .Select(x => new ReviewListItem(
                x.Id,
                x.RentalId,
                x.Rental.Vehicle.Plate,
                x.Rental.User.FullName,
                "/" + x.Inspection.PhotoPath,
                x.Inspection.Latitude,
                x.Inspection.Longitude,
                x.Inspection.UserMessage,
                x.SubmittedAt,
                x.Status,
                x.StaffNote,
                x.ResolvedAt))
            .ToList();
    }

    public async Task<ReviewResolveResponse> ResolveReviewAsync(
        Guid reviewId,
        ResolveReviewRequest request,
        CancellationToken cancellationToken)
    {
        var review = await db.ParkingReviews
            .Include(x => x.Rental)
            .FirstOrDefaultAsync(x => x.Id == reviewId, cancellationToken)
            ?? throw new EndRentalException(404, "İnceleme kaydı bulunamadı.");

        if (review.Status != ReviewStatus.Pending)
        {
            throw new EndRentalException(409, "Bu kayıt zaten sonuçlandırılmış.");
        }

        var now = DateTimeOffset.UtcNow;
        review.Status = request.Accepted ? ReviewStatus.ParkingAccepted : ReviewStatus.ParkingRejected;
        review.StaffNote = string.IsNullOrWhiteSpace(request.StaffNote) ? null : request.StaffNote.Trim();
        review.ResolvedAt = now;
        review.Rental.Status = RentalStatus.Completed;

        await db.SaveChangesAsync(cancellationToken);

        var message = request.Accepted
            ? "Park incelemede uygun bulundu. Kiralama kapatıldı."
            : "Park incelemede uygun bulunmadı. Fotoğraf ve konum kiralama kaydında duruyor.";

        return new ReviewResolveResponse(review.Id, review.Status, message, now);
    }

    private async Task<Rental> LoadOwnedActiveAsync(Guid rentalId, Guid userId, CancellationToken cancellationToken)
    {
        var rental = await db.Rentals
            .Include(x => x.Vehicle)
            .FirstOrDefaultAsync(x => x.Id == rentalId, cancellationToken)
            ?? throw new EndRentalException(404, "Kiralama bulunamadı.");

        if (rental.UserId != userId)
        {
            throw new EndRentalException(403, "Bu kiralama size ait değil.");
        }

        if (rental.Status != RentalStatus.Active)
        {
            throw new EndRentalException(409, "Aktif bir kiralama yok.");
        }

        return rental;
    }

    private static ActiveRentalResponse Map(Rental rental, int reviewAfterAttempts) => new(
        rental.Id,
        rental.Vehicle.Plate,
        rental.Vehicle.Model,
        rental.StartedAt,
        rental.Status,
        rental.UnsuccessfulPhotoAttempts,
        rental.CanSubmitForReview(reviewAfterAttempts));

    private static EndSessionResponse MapSession(EndRentalSession session) => new(
        session.Id,
        session.RentalId,
        session.ExpiresAt,
        "Aracın park yerini çerçeveye alıp kamerayla çekin. Galeriden seçim kapalı.",
        false);

    private static bool IsAllowedContentType(string? contentType)
    {
        var value = (contentType ?? string.Empty).ToLowerInvariant();
        return value is "image/jpeg" or "image/jpg" or "image/png" or "image/webp" or "application/octet-stream";
    }
}
