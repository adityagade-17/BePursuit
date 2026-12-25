using AdityaHealthcare.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AdityaHealthcare.Infrastructure.Persistence;

internal class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> b)
    {
        b.Property(u => u.FullName).HasMaxLength(100);
        b.Property(u => u.Email).HasMaxLength(254);
        b.Property(u => u.Phone).HasMaxLength(20);
        b.Property(u => u.PasswordHash).HasMaxLength(200);
        b.HasIndex(u => u.Email).IsUnique();
    }
}

internal class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> b)
    {
        b.Property(t => t.TokenHash).HasMaxLength(64).IsUnicode(false);
        b.HasIndex(t => t.TokenHash).IsUnique();
        b.HasIndex(t => t.ExpiresAtUtc);
    }
}

internal class PasswordResetTokenConfiguration : IEntityTypeConfiguration<PasswordResetToken>
{
    public void Configure(EntityTypeBuilder<PasswordResetToken> b)
    {
        b.Property(t => t.TokenHash).HasMaxLength(64).IsUnicode(false);
        b.HasIndex(t => t.TokenHash).IsUnique();
    }
}

internal class HealthServiceConfiguration : IEntityTypeConfiguration<HealthService>
{
    public void Configure(EntityTypeBuilder<HealthService> b)
    {
        b.ToTable("Services");
        b.Property(s => s.Name).HasMaxLength(80);
        b.Property(s => s.Slug).HasMaxLength(80).IsUnicode(false);
        b.Property(s => s.Summary).HasMaxLength(160);
        b.Property(s => s.Description).HasMaxLength(4000);
        b.Property(s => s.Icon).HasMaxLength(50).IsUnicode(false);
        b.HasIndex(s => s.Slug).IsUnique();
        b.HasMany(s => s.Practitioners).WithMany(p => p.Services).UsingEntity("PractitionerServices",
            r => r.HasOne(typeof(Practitioner)).WithMany().HasForeignKey("PractitionerId"),
            l => l.HasOne(typeof(HealthService)).WithMany().HasForeignKey("ServiceId"));
    }
}

internal class TimeSlotConfiguration : IEntityTypeConfiguration<TimeSlot>
{
    public void Configure(EntityTypeBuilder<TimeSlot> b)
    {
        b.ToTable(t => t.HasCheckConstraint("CK_TimeSlots_Places", "[BookedCount] >= 0 AND [BookedCount] <= [Capacity]"));
        b.HasIndex(s => new { s.ServiceId, s.StartUtc }).IsUnique();
        b.HasIndex(s => s.StartUtc);
    }
}

internal class PractitionerConfiguration : IEntityTypeConfiguration<Practitioner>
{
    public void Configure(EntityTypeBuilder<Practitioner> b)
    {
        b.Property(p => p.FullName).HasMaxLength(100);
        b.Property(p => p.Specialty).HasMaxLength(100);
        b.Property(p => p.Qualification).HasMaxLength(150);
        b.Property(p => p.RegistrationNumber).HasMaxLength(50);
        b.Property(p => p.Phone).HasMaxLength(20);
    }
}

internal class BookingConfiguration : IEntityTypeConfiguration<Booking>
{
    public void Configure(EntityTypeBuilder<Booking> b)
    {
        b.Property(x => x.Reference).HasMaxLength(12).IsUnicode(false);
        b.Property(x => x.PatientName).HasMaxLength(100);
        b.Property(x => x.ContactPhone).HasMaxLength(20);
        b.Property(x => x.Address).HasMaxLength(300);
        b.Property(x => x.Notes).HasMaxLength(500);
        b.Property(x => x.CancellationReason).HasMaxLength(300);
        b.HasIndex(x => x.Reference).IsUnique();
        b.HasIndex(x => new { x.Status, x.CreatedAtUtc });

        // Bookings are records, so nothing they point to can be deleted while they exist.
        b.HasOne(x => x.User).WithMany(u => u.Bookings).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Service).WithMany().HasForeignKey(x => x.ServiceId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.TimeSlot).WithMany().HasForeignKey(x => x.TimeSlotId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Practitioner).WithMany(p => p.Bookings).OnDelete(DeleteBehavior.Restrict);
    }
}

internal class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> b)
    {
        b.Property(p => p.Currency).HasMaxLength(3).IsUnicode(false).IsFixedLength();
        b.Property(p => p.GatewayOrderId).HasMaxLength(64).IsUnicode(false);
        b.Property(p => p.GatewayPaymentId).HasMaxLength(64).IsUnicode(false);
        b.Property(p => p.GatewayRefundId).HasMaxLength(64).IsUnicode(false);
        b.HasIndex(p => p.GatewayOrderId).IsUnique();
        b.HasIndex(p => new { p.Status, p.PaidAtUtc });
        b.HasOne(p => p.Booking).WithOne(x => x.Payment).HasForeignKey<Payment>(p => p.BookingId);
    }
}

internal class EnquiryConfiguration : IEntityTypeConfiguration<Enquiry>
{
    public void Configure(EntityTypeBuilder<Enquiry> b)
    {
        b.Property(e => e.Name).HasMaxLength(100);
        b.Property(e => e.Phone).HasMaxLength(20);
        b.Property(e => e.Email).HasMaxLength(254);
        b.Property(e => e.PreferredTime).HasMaxLength(100);
        b.Property(e => e.Message).HasMaxLength(1000);
        b.Property(e => e.StaffNotes).HasMaxLength(2000);
        b.HasIndex(e => e.Status);
        b.HasOne(e => e.Service).WithMany().HasForeignKey(e => e.ServiceId).OnDelete(DeleteBehavior.SetNull);
    }
}
