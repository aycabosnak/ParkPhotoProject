namespace RentalParking.Api.Domain;

public sealed class EndRentalSession
{
    public Guid Id { get; set; }
    public Guid RentalId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public bool IsConsumed { get; set; }

    public Rental Rental { get; set; } = null!;

    public bool IsUsable(DateTimeOffset now) =>
        !IsConsumed && now <= ExpiresAt;
}
