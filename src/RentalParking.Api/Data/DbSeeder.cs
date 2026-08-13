using Microsoft.EntityFrameworkCore;
using RentalParking.Api.Domain;

namespace RentalParking.Api.Data;

public static class DbSeeder
{
    public static async Task SeedAsync(AppDbContext db, CancellationToken cancellationToken = default)
    {
        if (await db.Rentals.AnyAsync(cancellationToken))
        {
            return;
        }

        var user = new UserAccount
        {
            Id = DemoIds.UserId,
            FullName = "Ayça Demir"
        };

        var vehicle = new Vehicle
        {
            Id = DemoIds.VehicleId,
            Plate = "34 SM 100",
            Model = "Paylaşımlı scooter"
        };

        var rental = new Rental
        {
            Id = DemoIds.RentalId,
            UserId = user.Id,
            VehicleId = vehicle.Id,
            StartedAt = DateTimeOffset.UtcNow.AddHours(-2),
            Status = RentalStatus.Active
        };

        db.Users.Add(user);
        db.Vehicles.Add(vehicle);
        db.Rentals.Add(rental);
        await db.SaveChangesAsync(cancellationToken);
    }
}
