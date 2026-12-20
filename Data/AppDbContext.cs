using Microsoft.EntityFrameworkCore;
using SmartParking.Models;

namespace SmartParking.Data;

public partial class AppDbContext : DbContext
{
    internal Services.ParkingUpdates? Updates { get; }
    public AppDbContext(DbContextOptions<AppDbContext> options, IHttpContextAccessor? http = null,
        Services.ParkingUpdates? updates = null) : base(options)
    {
        _http = http;
        Updates = updates;
    }

    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();
    public DbSet<User> Users => Set<User>();
    public DbSet<ParkingLot> ParkingLots => Set<ParkingLot>();
    public DbSet<GatePhoto> GatePhotos => Set<GatePhoto>();
    public DbSet<GateReading> GateReadings => Set<GateReading>();
    public DbSet<Vehicle> Vehicles => Set<Vehicle>();
    public DbSet<ParkingSession> ParkingSessions => Set<ParkingSession>();
    public DbSet<PaymentTransaction> PaymentTransactions => Set<PaymentTransaction>();
    public DbSet<ParkingMapCell> ParkingMapCells => Set<ParkingMapCell>();
    public DbSet<ParkingDevice> ParkingDevices => Set<ParkingDevice>();
    public DbSet<ServicePackage> ServicePackages => Set<ServicePackage>();
    public DbSet<Reservation> Reservations => Set<Reservation>();
    public DbSet<Incident> Incidents => Set<Incident>();
    public DbSet<AlertRead> AlertReads => Set<AlertRead>();
    public DbSet<CapacityPoint> CapacityPoints => Set<CapacityPoint>();
    public DbSet<ServiceRenewal> ServiceRenewals => Set<ServiceRenewal>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<CapacityPoint>().HasIndex(p => new { p.ParkingLotId, p.EffectiveUtc });
        modelBuilder.Entity<CapacityPoint>().HasOne<ParkingLot>().WithMany().HasForeignKey(p => p.ParkingLotId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<AlertRead>().HasOne<User>().WithMany().HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<AlertRead>().HasOne<ParkingLot>().WithMany().HasForeignKey(a => a.ParkingLotId).OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<AuditEvent>(entity =>
        {
            entity.HasIndex(e => new { e.ParkingLotId, e.OccurredUtc, e.Id });
            entity.HasIndex(e => new { e.Action, e.OccurredUtc });
            entity.HasIndex(e => e.CorrelationId);
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.Property(u => u.SessionVersion).HasDefaultValueSql("NEWID()");
            entity.HasIndex(u => u.Email).IsUnique();
            entity.HasOne(u => u.AssignedParkingLot)
                .WithMany(p => p.StaffMembers)
                .HasForeignKey(u => u.ParkingLotId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<ParkingLot>(entity =>
        {
            entity.Property(p => p.UsesMap).HasDefaultValue(true).HasSentinel(true);
            entity.Property(p => p.PricePerUnit).HasPrecision(18, 2).IsConcurrencyToken();
            entity.Property(p => p.MaxDailyPrice).HasPrecision(18, 2);
            entity.HasOne(p => p.Owner)
                .WithMany(u => u.OwnedParkingLots)
                .HasForeignKey(p => p.OwnerId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(p => p.ServicePackage)
                .WithMany(sp => sp.ParkingLots)
                .HasForeignKey(p => p.ServicePackageId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<ServicePackage>(entity =>
        {
            entity.HasKey(sp => sp.PackageId);
            entity.Property(sp => sp.Price).HasPrecision(18, 2);
        });

        const string plateFormat = "DATALENGTH([Plate]) = 16 AND [Plate] COLLATE Latin1_General_100_BIN2 LIKE '[0-9][0-9][A-Z][0-9][0-9][0-9][0-9][0-9]'";
        modelBuilder.Entity<Reservation>(entity =>
        {
            entity.ToTable(t => t.HasCheckConstraint("CK_Reservations_Plate", plateFormat));
            entity.HasIndex(r => r.RequestId).IsUnique();
            entity.HasIndex(r => r.Code).IsUnique();
            entity.HasIndex(r => r.PhoneKey).IsUnique().HasFilter("[Status] IN ('HELD','ARRIVED')");
            entity.HasIndex(r => r.Plate).IsUnique().HasFilter("[Status] IN ('HELD','ARRIVED')");
            entity.HasIndex(r => new { r.ParkingLotId, r.Status, r.ExpiresUtc });
            entity.HasIndex(r => r.SessionId).IsUnique();
            entity.HasOne(r => r.ParkingLot).WithMany(p => p.Reservations)
                .HasForeignKey(r => r.ParkingLotId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(r => r.Session).WithMany().HasForeignKey(r => r.SessionId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Vehicle>(entity =>
        {
            entity.HasIndex(v => v.Plate).IsUnique();
            entity.ToTable(t => t.HasCheckConstraint("CK_Vehicles_Plate", plateFormat));
        });

        modelBuilder.Entity<ParkingSession>(entity =>
        {
            entity.HasOne(s => s.Vehicle).WithMany()
                .HasForeignKey(s => new { s.VehicleId, s.LicensePlateNormalized })
                .HasPrincipalKey(v => new { v.Id, v.Plate })
                .OnDelete(DeleteBehavior.Restrict);
            entity.Property(e => e.Ticket).HasDefaultValueSql("NEWID()");
            entity.HasIndex(e => e.Ticket).IsUnique();
            entity.HasIndex(e => new { e.ParkingLotId, e.LicensePlateNormalized })
                .IsUnique().HasFilter("[Status] IN ('PARKING','PAID')");
            entity.HasIndex(e => e.SlotId).IsUnique().HasFilter("[SlotId] IS NOT NULL AND [Status] IN ('PARKING','PAID')");
            entity.HasOne(s => s.Slot).WithMany().HasForeignKey(s => s.SlotId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(e => e.LicensePlateNormalized);
            entity.HasIndex(e => e.Status);
            entity.Property(e => e.AmountDue).HasPrecision(18, 2);
            entity.Property(e => e.AmountPaid).HasPrecision(18, 2);
            entity.Property(e => e.QuotedAmount).HasPrecision(18, 2);
            entity.Property(e => e.AppliedPricePerUnit).HasPrecision(18, 2);
            entity.Property(e => e.AppliedMaxDailyPrice).HasPrecision(18, 2);
            entity.HasOne(e => e.ParkingLot)
                .WithMany(p => p.Sessions)
                .HasForeignKey(e => e.ParkingLotId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<GateReading>().HasKey(r => new { r.SessionId, r.IsExit });
        modelBuilder.Entity<GateReading>().HasIndex(r => r.RequestId).IsUnique();
        modelBuilder.Entity<GateReading>().HasIndex(r => r.RecordedUtc);
        modelBuilder.Entity<GatePhoto>().HasOne(p => p.Session).WithOne()
            .HasForeignKey<GatePhoto>(p => p.SessionId);
        modelBuilder.Entity<PaymentTransaction>(entity =>
        {
            entity.HasIndex(e => e.PaymentRef).IsUnique();
            entity.Property(e => e.Amount).HasPrecision(18, 2);
            entity.HasOne(t => t.Session)
                .WithMany(s => s.Transactions)
                .HasForeignKey(t => t.SessionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ParkingMapCell>(entity =>
        {
            entity.HasIndex(c => new { c.ParkingLotId, c.Floor, c.Row, c.Col }).IsUnique();
            entity.HasOne(c => c.ParkingLot)
                .WithMany(p => p.MapCells)
                .HasForeignKey(c => c.ParkingLotId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ParkingDevice>(entity =>
        {
            entity.HasOne(d => d.ParkingLot)
                .WithMany(p => p.Devices)
                .HasForeignKey(d => d.ParkingLotId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Incident>(entity =>
        {
            entity.Property(i => i.Version).HasDefaultValueSql("NEWID()");
            entity.HasIndex(i => new { i.ParkingLotId, i.Status, i.CreatedUtc });
            entity.HasIndex(i => new { i.ParkingLotId, i.Kind, i.TargetType, i.TargetId })
                .IsUnique()
                .HasFilter("[Status] IN ('OPEN','IN_PROGRESS')");
            entity.HasOne(i => i.ParkingLot)
                .WithMany(p => p.Incidents)
                .HasForeignKey(i => i.ParkingLotId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ServiceRenewal>(entity =>
        {
            entity.HasIndex(r => r.RequestId).IsUnique();
            entity.HasIndex(r => new { r.ParkingLotId, r.CreatedAt });
            entity.Property(r => r.UnitPrice).HasPrecision(18, 2);
            entity.Property(r => r.Amount).HasPrecision(18, 2);
            entity.HasOne(r => r.ParkingLot)
                .WithMany(p => p.ServiceRenewals)
                .HasForeignKey(r => r.ParkingLotId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(r => r.Package)
                .WithMany()
                .HasForeignKey(r => r.PackageId)
                .OnDelete(DeleteBehavior.SetNull);
        });
    }
}
