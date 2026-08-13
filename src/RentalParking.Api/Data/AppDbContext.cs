using Microsoft.EntityFrameworkCore;
using RentalParking.Api.Domain;

namespace RentalParking.Api.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<UserAccount> Users => Set<UserAccount>();
    public DbSet<Vehicle> Vehicles => Set<Vehicle>();
    public DbSet<Rental> Rentals => Set<Rental>();
    public DbSet<EndRentalSession> EndRentalSessions => Set<EndRentalSession>();
    public DbSet<ParkingInspection> ParkingInspections => Set<ParkingInspection>();
    public DbSet<ParkingReview> ParkingReviews => Set<ParkingReview>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<UserAccount>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.FullName).HasMaxLength(120).IsRequired();
        });

        modelBuilder.Entity<Vehicle>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Plate).HasMaxLength(20).IsRequired();
            entity.Property(x => x.Model).HasMaxLength(80).IsRequired();
        });

        modelBuilder.Entity<Rental>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.UserId, x.Status });
            entity.HasOne(x => x.User).WithMany(x => x.Rentals).HasForeignKey(x => x.UserId);
            entity.HasOne(x => x.Vehicle).WithMany(x => x.Rentals).HasForeignKey(x => x.VehicleId);
            entity.HasOne(x => x.Review).WithOne(x => x.Rental).HasForeignKey<ParkingReview>(x => x.RentalId);
        });

        modelBuilder.Entity<EndRentalSession>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasOne(x => x.Rental).WithMany(x => x.Sessions).HasForeignKey(x => x.RentalId);
        });

        modelBuilder.Entity<ParkingInspection>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.PhotoPath).HasMaxLength(400).IsRequired();
            entity.Property(x => x.UserMessage).HasMaxLength(300).IsRequired();
            entity.HasOne(x => x.Rental).WithMany(x => x.Inspections).HasForeignKey(x => x.RentalId);
        });

        modelBuilder.Entity<ParkingReview>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasOne(x => x.Inspection).WithMany().HasForeignKey(x => x.InspectionId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
