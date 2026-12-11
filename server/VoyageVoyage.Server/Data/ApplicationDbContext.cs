using Microsoft.EntityFrameworkCore;
using VoyageVoyage.Server.Models;

namespace VoyageVoyage.Server.Data;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : DbContext(options)
{
    public DbSet<Trip> Trips { get; set; }
    public DbSet<TravelConstraints> TravelConstraints { get; set; }
    public DbSet<Expense> Expenses { get; set; }
    public DbSet<FrequentExpense> FrequentExpenses { get; set; }
    public DbSet<FiscalRule> FiscalRules { get; set; }
    public DbSet<PublicHoliday> PublicHolidays { get; set; }
    public DbSet<SchoolHoliday> SchoolHolidays { get; set; }
    public DbSet<PersonalLeave> PersonalLeaves { get; set; }
    public DbSet<NoTravelDay> NoTravelDays { get; set; }
    public DbSet<Receipt> Receipts { get; set; }
    public DbSet<BookingConfirmation> BookingConfirmations { get; set; }
    public DbSet<AnomalyAlert> AnomalyAlerts { get; set; }
    public DbSet<Voucher> Vouchers { get; set; }
    public DbSet<CalendarSubscription> CalendarSubscriptions { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Trip>(entity =>
        {
            entity.HasKey(t => t.Id);
            entity.HasIndex(t => t.UserId);
            entity.OwnsOne(t => t.TrainBooking, b => b.ToJson());
            entity.OwnsOne(t => t.HotelBooking, b => b.ToJson());
        });

        modelBuilder.Entity<TravelConstraints>(entity =>
        {
            entity.HasKey(c => c.Id);
            entity.HasIndex(c => c.UserId);
            entity.Property(c => c.ExpectedExpenseHistoryTripCount)
                .HasDefaultValue(global::VoyageVoyage.Server.Models.TravelConstraints.DefaultExpectedExpenseHistoryTripCount);
            entity.Property(c => c.ExpectedExpenseMinimumSampleSize)
                .HasDefaultValue(global::VoyageVoyage.Server.Models.TravelConstraints.DefaultExpectedExpenseMinimumSampleSize);
            entity.Property(c => c.ExpectedExpenseHabitThresholdPercent)
                .HasDefaultValue(global::VoyageVoyage.Server.Models.TravelConstraints.DefaultExpectedExpenseHabitThresholdPercent);
            entity.Property(c => c.ExpectedExpenseDestinationMinimumCount)
                .HasDefaultValue(global::VoyageVoyage.Server.Models.TravelConstraints.DefaultExpectedExpenseDestinationMinimumCount);
            entity.Property(c => c.OcrConfidenceThresholdPercent)
                .HasDefaultValue(global::VoyageVoyage.Server.Models.TravelConstraints.DefaultOcrConfidenceThresholdPercent);
        });

        modelBuilder.Entity<Expense>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.UserId);
        });

        modelBuilder.Entity<FrequentExpense>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.UserId);
        });

        modelBuilder.Entity<FiscalRule>(entity =>
        {
            entity.HasKey(r => r.Id);
            entity.HasIndex(r => r.UserId);
        });

        modelBuilder.Entity<PublicHoliday>(entity =>
        {
            entity.HasKey(h => h.Id);
            entity.HasIndex(h => h.UserId);
        });

        modelBuilder.Entity<SchoolHoliday>(entity =>
        {
            entity.HasKey(h => h.Id);
            entity.HasIndex(h => h.UserId);
        });

        modelBuilder.Entity<PersonalLeave>(entity =>
        {
            entity.HasKey(l => l.Id);
            entity.HasIndex(l => l.UserId);
        });

        modelBuilder.Entity<NoTravelDay>(entity =>
        {
            entity.HasKey(day => day.Id);
            entity.HasIndex(day => day.UserId);
        });

        modelBuilder.Entity<Receipt>(entity =>
        {
            entity.HasKey(r => r.Id);
            entity.HasIndex(r => r.UserId);
            entity.Property(r => r.ContentHash).HasMaxLength(64);
            // Not unique: duplicates are allowed, the upload only warns about them.
            entity.HasIndex(r => new { r.UserId, r.ContentHash });
        });

        modelBuilder.Entity<BookingConfirmation>(entity =>
        {
            entity.HasKey(c => c.Id);
            entity.HasIndex(c => c.UserId);
            entity.HasIndex(c => c.TripId);
        });

        modelBuilder.Entity<Voucher>(entity =>
        {
            entity.HasKey(v => v.Id);
            entity.HasIndex(v => v.UserId);
        });

        modelBuilder.Entity<CalendarSubscription>(entity =>
        {
            entity.HasKey(subscription => subscription.UserId);
            entity.HasIndex(subscription => subscription.Token).IsUnique();
        });

        modelBuilder.Entity<AnomalyAlert>(entity =>
        {
            entity.HasKey(a => a.Id);
            entity.HasIndex(a => a.UserId);
            entity.HasIndex(a => a.TripId);
            entity.HasIndex(a => new { a.UserId, a.Type, a.TripId, a.ExpenseId })
                .IsUnique();
        });
    }
}
