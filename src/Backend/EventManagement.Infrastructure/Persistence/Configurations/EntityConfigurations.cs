using EventManagement.Domain.Entities;
using EventManagement.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventManagement.Infrastructure.Persistence.Configurations;

public sealed class EventConfiguration : IEntityTypeConfiguration<Event>
{
    public void Configure(EntityTypeBuilder<Event> builder)
    {
        builder.ToTable("Events");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.Title).IsRequired().HasMaxLength(200);
        builder.Property(e => e.Description).HasMaxLength(4000);
        builder.Property(e => e.Location).IsRequired().HasMaxLength(300);
        builder.Property(e => e.OrganiserId).IsRequired().HasMaxLength(450);

        // Enums stored as readable strings
        builder.Property(e => e.Category).HasConversion<string>().HasMaxLength(30);
        builder.Property(e => e.Status).HasConversion<string>().HasMaxLength(20);

        // Optimistic concurrency token: every seat change generates a new stamp, so two
        // requests racing for the last seat cannot both succeed.
        builder.Property(e => e.ConcurrencyStamp).IsConcurrencyToken();

        builder.Ignore(e => e.AvailableSeats);
        builder.Ignore(e => e.IsFull);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(e => e.OrganiserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(e => e.Bookings)
            .WithOne(b => b.Event)
            .HasForeignKey(b => b.EventId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(e => new { e.Status, e.StartDate });
        builder.HasIndex(e => e.OrganiserId);
        builder.HasIndex(e => e.Category);
    }
}

public sealed class BookingConfiguration : IEntityTypeConfiguration<Booking>
{
    public void Configure(EntityTypeBuilder<Booking> builder)
    {
        builder.ToTable("Bookings");
        builder.HasKey(b => b.Id);
        builder.Property(b => b.Id).ValueGeneratedNever();

        builder.Property(b => b.UserId).IsRequired().HasMaxLength(450);
        builder.Property(b => b.Status).HasConversion<string>().HasMaxLength(20);
        builder.Ignore(b => b.IsActive);

        // Duplicate-booking prevention at the database level.
        builder.HasIndex(b => new { b.EventId, b.UserId }).IsUnique();

        // Fast FIFO waitlist lookups.
        builder.HasIndex(b => new { b.EventId, b.Status, b.WaitlistedAt });
        builder.HasIndex(b => b.UserId);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(b => b.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("Notifications");
        builder.HasKey(n => n.Id);
        builder.Property(n => n.Id).ValueGeneratedNever();

        builder.Property(n => n.UserId).IsRequired().HasMaxLength(450);
        builder.Property(n => n.Type).HasConversion<string>().HasMaxLength(40);
        builder.Property(n => n.Subject).IsRequired().HasMaxLength(250);
        builder.Property(n => n.Message).IsRequired().HasMaxLength(2000);

        builder.HasIndex(n => new { n.UserId, n.CreatedAt });

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(n => n.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
