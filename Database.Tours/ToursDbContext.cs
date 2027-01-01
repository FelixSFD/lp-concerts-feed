using Common.Database.DataObjects;
using Common.Database.DataObjects.Types;
using Database.Tours.DataObjects;
using Microsoft.EntityFrameworkCore;

namespace Database.Tours;

/// <summary>
/// DbContext that manages tour data
/// </summary>
/// <param name="options"></param>
public class ToursDbContext(DbContextOptions<ToursDbContext> options) : DbContext(options)
{
    public DbSet<ConcertTypeDo> ConcertTypes { get; set; }
    public DbSet<ConcertDo> Concerts { get; set; }
    public DbSet<UserConcertBookmarkDo> ConcertBookmarks { get; set; }
    public DbSet<ConcertNotificationHistoryDo> ConcertNotificationHistory { get; set; }
    public DbSet<ConcertLiveStatusDo> ConcertLiveStatuses { get; set; }
    public DbSet<ConcertLiveStatusEventDo> ConcertLiveStatusEvents { get; set; }
    public DbSet<ConcertLiveBroadcastDo> ConcertLiveBroadcasts { get; set; }
    
    public DbSet<CountryDo> Countries { get; set; }
    public DbSet<StateDo> States { get; set; }
    public DbSet<CityDo> Cities { get; set; }
    public DbSet<VenueDo> Venues { get; set; }
    public DbSet<PreviousVenueNameDo> PreviousVenueNames { get; set; }
    
    public DbSet<TourDo> Tours { get; set; }
    public DbSet<TourLegDo> TourLegs { get; set; }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        UpdateTimestamps();
        if (!RecordConcertStarts() || Database.CurrentTransaction is not null)
            return base.SaveChanges(acceptAllChangesOnSuccess);

        var strategy = Database.CreateExecutionStrategy();
        return strategy.Execute(() =>
        {
            using var transaction = Database.BeginTransaction();
            var result = base.SaveChanges(false);
            transaction.Commit();
            if (acceptAllChangesOnSuccess) ChangeTracker.AcceptAllChanges();
            return result;
        });
    }

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        UpdateTimestamps();
        if (!RecordConcertStarts() || Database.CurrentTransaction is not null)
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);

        var strategy = Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await Database.BeginTransactionAsync(cancellationToken);
            var result = await base.SaveChangesAsync(false, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            if (acceptAllChangesOnSuccess) ChangeTracker.AcceptAllChanges();
            return result;
        });
    }

    private bool RecordConcertStarts()
    {
        // The tracked original value distinguishes real transitions from repeated saves.
        // Keeping the outbox entry in this context commits it atomically with the concert.
        var starts = ChangeTracker.Entries<ConcertDo>()
            .Where(e => e.State == EntityState.Modified &&
                        e.Property(c => c.Status).OriginalValue == ConcertDo.ConcertStatus.Planned &&
                        e.Entity.Status == ConcertDo.ConcertStatus.LiveRightNow)
            .Select(e => e.Entity.Id).ToArray();
        var pending = ChangeTracker.Entries<ConcertLiveBroadcastDo>()
            .Where(e => e.State == EntityState.Added).Select(e => e.Entity.ConcertId).ToHashSet();
        foreach (var concertId in starts.Where(id => !pending.Contains(id)))
            ConcertLiveBroadcasts.Add(new ConcertLiveBroadcastDo
            {
                Id = Guid.NewGuid().ToString("D"), ConcertId = concertId, CreatedAt = DateTimeOffset.UtcNow
            });
        return starts.Length > 0;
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


    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ConcertDo>().Property(c => c.Status).IsConcurrencyToken();
        modelBuilder.Entity<ConcertLiveBroadcastDo>().Property(b => b.LeaseOwner).IsConcurrencyToken();
        modelBuilder.Entity<ConcertLiveBroadcastDo>()
            .HasOne<ConcertDo>().WithMany().HasForeignKey(e => e.ConcertId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<ConcertLiveStatusDo>()
            .HasOne<ConcertDo>().WithOne().HasForeignKey<ConcertLiveStatusDo>(s => s.ConcertId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<ConcertLiveStatusEventDo>()
            .HasOne<ConcertDo>().WithMany().HasForeignKey(e => e.ConcertId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<ConcertNotificationHistoryDo>()
            .HasIndex(h => h.ConcertId);
        modelBuilder.Entity<ConcertNotificationHistoryDo>()
            .HasOne(h => h.Concert)
            .WithMany()
            .HasForeignKey(h => h.ConcertId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<CityDo>()
            .HasOne(c => c.State)
            .WithMany()
            .HasForeignKey(c => new { c.CountryCode, c.StateCode })
            .HasPrincipalKey(s => new { s.CountryCode, s.Code })
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<VenueDo>()
            .HasOne(v => v.City)
            .WithMany()
            .HasForeignKey(v => new { v.CountryCode, v.CityId })
            .HasPrincipalKey(c => new { c.CountryCode, c.Id })
            .OnDelete(DeleteBehavior.Restrict);
        
        modelBuilder.Entity<VenueDo>()
            .HasOne(v => v.State)
            .WithMany()
            .HasForeignKey(v => new { v.CountryCode, v.StateCode })
            .HasPrincipalKey(s => new { s.CountryCode, s.Code })
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<VenueDo>()
            .HasMany(v => v.PreviousNames)
            .WithOne(pn => pn.Venue)
            .HasForeignKey(pn => new { pn.VenueId })
            .HasPrincipalKey(v => new { v.Id });
        
        modelBuilder.Entity<TourLegDo>()
            .HasOne(tl => tl.Tour)
            .WithMany(t => t.Legs)
            .HasForeignKey(tl => new { tl.TourId })
            .HasPrincipalKey(t => new { t.Id });
        
        modelBuilder.Entity<ConcertDo>()
            .HasOne(c => c.TourLeg)
            .WithMany()
            .HasForeignKey(c => new { c.TourLegId })
            .HasPrincipalKey(tl => new { tl.Id })
            .OnDelete(DeleteBehavior.Restrict);
        
        modelBuilder.Entity<UserConcertBookmarkDo>()
            .HasOne(ucb => ucb.Concert)
            .WithMany(c => c.Bookmarks)
            .HasForeignKey(ucb => new { ucb.ConcertId })
            .HasPrincipalKey(c => new { c.Id })
            .OnDelete(DeleteBehavior.Cascade); // Delete bookmarks when concert is deleted
        
        modelBuilder.Entity<ConcertDo>()
            .Navigation(c => c.Venue)
            .AutoInclude();
        
        modelBuilder.Entity<TourDo>()
            .Navigation(t => t.Legs)
            .AutoInclude();
        modelBuilder.Entity<TourLegDo>()
            .Navigation(tl => tl.Tour)
            .AutoInclude();
        
        modelBuilder.Entity<PreviousVenueNameDo>()
            .Property(x => x.From)
            .HasConversion(
                d => d.ToDateTime(TimeOnly.MinValue),
                d => DateOnly.FromDateTime(d));

        modelBuilder.Entity<PreviousVenueNameDo>()
            .Property(x => x.To)
            .HasConversion(
                d => d.HasValue
                    ? d.Value.ToDateTime(TimeOnly.MinValue)
                    : (DateTime?)null,
                d => d.HasValue
                    ? DateOnly.FromDateTime(d.Value)
                    : null);
        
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
        
        // define static data for ConcertTypes
        modelBuilder.Entity<ConcertTypeDo>()
            .HasData(
                new ConcertTypeDo { Id = 1, Name = "Linkin Park Show" },
                new ConcertTypeDo { Id = 2, Name = "Festival" },
                new ConcertTypeDo { Id = 3, Name = "Other" }
                );
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);
        
        configurationBuilder.Properties<LinkinpediaUrl>()
            .HaveMaxLength(DataConstants.LinkinpediaUrlLength)
            .HaveConversion<LinkinpediaUrlValueConverter>();
    }


    /// <summary>
    /// Makes sure some ConcertTypes exist
    /// </summary>
    public async Task SeedConcertTypes()
    {
        var minimumRequiredTypes = new List<ConcertTypeDo>
        {
            new() { Id = 1, Name = "Linkin Park Show" },
            new() { Id = 2, Name = "Festival" },
            new() { Id = 3, Name = "Other" }
        };

        var existingTypes = await Set<ConcertTypeDo>().ToListAsync();
        var typesToSeed = minimumRequiredTypes.Except(existingTypes).ToList();

        if (typesToSeed.Count != 0)
        {
            await Set<ConcertTypeDo>().AddRangeAsync(typesToSeed);
            await SaveChangesAsync();
        }
    }
}