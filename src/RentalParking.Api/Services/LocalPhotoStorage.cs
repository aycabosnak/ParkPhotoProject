namespace RentalParking.Api.Services;

public interface IPhotoStorage
{
    Task<string> SaveAsync(Guid rentalId, Guid inspectionId, byte[] jpegBytes, CancellationToken cancellationToken);
    string ToPublicUrl(string relativePath);
}

public sealed class LocalPhotoStorage(IWebHostEnvironment environment) : IPhotoStorage
{
    public async Task<string> SaveAsync(Guid rentalId, Guid inspectionId, byte[] jpegBytes, CancellationToken cancellationToken)
    {
        var relative = Path.Combine("storage", "parking-photos", rentalId.ToString("N"), $"{inspectionId:N}.jpg");
        var fullPath = Path.Combine(environment.ContentRootPath, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        await File.WriteAllBytesAsync(fullPath, jpegBytes, cancellationToken);
        return relative.Replace('\\', '/');
    }

    public string ToPublicUrl(string relativePath) => "/" + relativePath.TrimStart('/');
}
