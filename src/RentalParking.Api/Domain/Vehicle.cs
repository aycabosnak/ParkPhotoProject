namespace RentalParking.Api.Domain;

public sealed class Vehicle
{
    public Guid Id { get; set; }
    public required string Plate { get; set; }
    public required string Model { get; set; }
    public ICollection<Rental> Rentals { get; set; } = new List<Rental>();
}
