namespace RentalParking.Api.Domain;

public sealed class UserAccount
{
    public Guid Id { get; set; }
    public required string FullName { get; set; }
    public ICollection<Rental> Rentals { get; set; } = new List<Rental>();
}
