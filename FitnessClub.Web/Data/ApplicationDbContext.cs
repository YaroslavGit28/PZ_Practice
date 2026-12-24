using FitnessClub.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace FitnessClub.Web.Data;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(
        DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Client> Clients => Set<Client>();

    public DbSet<Membership> Memberships => Set<Membership>();

    public DbSet<Visit> Visits => Set<Visit>();

    public DbSet<IpAccess> IpAccesses => Set<IpAccess>();

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public DbSet<DeviceSession> DeviceSessions => Set<DeviceSession>();
    
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Client>()
            .HasMany(c => c.Memberships)
            .WithOne(m => m.Client)
            .HasForeignKey(m => m.ClientId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Membership>()
            .HasMany(m => m.Visits)
            .WithOne(v => v.Membership)
            .HasForeignKey(v => v.MembershipId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Membership>()
            .Property(m => m.Price)
            .HasPrecision(10, 2);

        modelBuilder.Entity<IpAccess>()
            .HasIndex(ip => ip.IpAddress)
            .IsUnique();

        modelBuilder.Entity<AuditLog>()
            .HasIndex(log => log.CreatedAt);

        modelBuilder.Entity<Client>()
            .HasIndex(c => c.ExternalId)
            .IsUnique();

        modelBuilder.Entity<Membership>()
            .HasIndex(m => m.ExternalId)
            .IsUnique();

        modelBuilder.Entity<Visit>()
            .HasIndex(v => v.ExternalId)
            .IsUnique();
    
        modelBuilder.Entity<DeviceSession>()
            .HasOne(s => s.Client)
            .WithMany()
            .HasForeignKey(s => s.ClientId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<DeviceSession>()
            .HasIndex(s => s.TokenHash)
            .IsUnique();

        modelBuilder.Entity<DeviceSession>()
            .HasIndex(s => s.ClientId);

        modelBuilder.Entity<DeviceSession>()
            .HasIndex(s => s.ExpiresAt);
    }
}
