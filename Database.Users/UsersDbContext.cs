using Common.Database.DataObjects;
using Database.Users.DataObjects;
using Microsoft.EntityFrameworkCore;
using System.Text;

namespace Database.Users;

/// <summary>
/// DbContext that manages tour data
/// </summary>
/// <param name="options"></param>
public class UsersDbContext(DbContextOptions<UsersDbContext> options) : DbContext(options)
{
    public DbSet<UserDo> Users { get; set; }
    public DbSet<CalendarSubscriptionDo> CalendarSubscriptions { get; set; }
    public DbSet<DeviceTokenDo> DeviceTokens { get; set; }
    public DbSet<LiveActivityStartTokenDo> LiveActivityStartTokens { get; set; }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        UpdateTimestamps();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Token bytes must compare exactly, including case and trailing spaces.
        modelBuilder.Entity<DeviceTokenDo>().Property(d => d.Token)
            .HasConversion(value => Encoding.UTF8.GetBytes(value), value => Encoding.UTF8.GetString(value))
            .HasColumnType("varbinary(2048)");
        modelBuilder.Entity<LiveActivityStartTokenDo>().Property(d => d.Token)
            .HasConversion(value => Encoding.UTF8.GetBytes(value), value => Encoding.UTF8.GetString(value))
            .HasColumnType("varbinary(2048)");

        modelBuilder.Entity<CalendarSubscriptionDo>()
            .HasOne(cs => cs.User)
            .WithMany(u => u.CalendarSubscriptions)
            .HasForeignKey(cs => new { cs.UserId })
            .HasPrincipalKey(u => new { u.Id });
        
        // Set default value for CreatedAt property of ITimestampedDataObject
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (typeof(ITimestampedDataObject).IsAssignableFrom(entityType.ClrType))
            {
                modelBuilder.Entity(entityType.ClrType)
                    .Property(nameof(ITimestampedDataObject.CreatedAt))
                    .HasDefaultValueSql("NOW()");
            }
        }
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        UpdateTimestamps();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void UpdateTimestamps()
    {
        var entries = ChangeTracker.Entries<ITimestampedDataObject>();
        var now = DateTimeOffset.UtcNow;

        foreach (var entry in entries)
        {
            if (entry.State == EntityState.Added)
            {
                if (entry.Entity.CreatedAt == default)
                {
                    entry.Entity.CreatedAt = now;
                }
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAt = now;
            }
        }
    }
}