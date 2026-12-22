using Common.Database.DataObjects;
using Common.Database.DataObjects.Types;
using Database.Setlists.DataObjects;
using Microsoft.EntityFrameworkCore;

namespace Database.Setlists;

public class SetlistsDbContext(DbContextOptions<SetlistsDbContext> options) : DbContext(options)
{
    public DbSet<AlbumDo> Albums { get; set; }
    public DbSet<SongDo> Songs { get; set; }
    public DbSet<SongMashupDo> SongMashups { get; set; }
    public DbSet<SongVariantDo> SongVariants { get; set; }
    public DbSet<SetlistDo> Setlists { get; set; }
    public DbSet<SetlistEntryDo> SetlistEntries { get; set; }
    public DbSet<SetlistActDo> SetlistActs { get; set; }
    public DbSet<SetlistGuessDo> SetlistGuesses { get; set; }
    public DbSet<SetlistGuessEntryDo> SetlistGuessEntries { get; set; }
    public DbSet<SetlistGameResultDo> SetlistGameResults { get; set; }

    /// <inheritdoc />
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ProtectEvaluationSetlists();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    /// <inheritdoc />
    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        ProtectEvaluationSetlists();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void ProtectEvaluationSetlists()
    {
        foreach (var entry in ChangeTracker.Entries<SetlistDo>())
        {
            if (!entry.Property(s => s.IsMainSetlist).OriginalValue)
                continue;

            if (entry.State == EntityState.Deleted ||
                (entry.State == EntityState.Modified &&
                 entry.Property(s => s.ConcertId).OriginalValue != entry.Entity.ConcertId))
                throw new EvaluationSetlistInUseException();
        }
    }


    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<SetlistGuessEntryDo>(entity =>
        {
            entity.ToTable("SetlistGuessEntry", table => table.HasCheckConstraint(
                "CK_SetlistGuessEntry_OneItem",
                "((`SongId` IS NOT NULL) + (`SongVariantId` IS NOT NULL) + (`SongMashupId` IS NOT NULL)) <= 1"));
            entity.HasOne(e => e.Guess).WithMany(g => g.Entries)
                .HasForeignKey(e => new { e.ConcertId, e.UserId }).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Song).WithMany().HasForeignKey(e => e.SongId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.SongVariant).WithMany().HasForeignKey(e => e.SongVariantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.SongMashup).WithMany().HasForeignKey(e => e.SongMashupId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(e => new { e.ConcertId, e.UserId, e.SongId }).IsUnique();
            entity.HasIndex(e => new { e.ConcertId, e.UserId, e.SongVariantId }).IsUnique();
            entity.HasIndex(e => new { e.ConcertId, e.UserId, e.SongMashupId }).IsUnique();
        });

        // A unique index allows only one main setlist per concert while permitting
        // multiple non-main setlists, whose computed value is NULL.
        modelBuilder.Entity<SetlistDo>(entity =>
        {
            entity.Property(s => s.IsMainSetlist).IsConcurrencyToken();
            // MySQL permits multiple NULLs in a unique index, allowing multiple non-main setlists
            // while enforcing at most one main setlist per concert.
            entity.Property<string?>("EvaluationConcertId")
                .HasMaxLength(DataConstants.ConcertIdLength)
                .HasComputedColumnSql("CASE WHEN `IsMainSetlist` THEN `ConcertId` ELSE NULL END", stored: true);
            entity.HasIndex("EvaluationConcertId").IsUnique();
        });

        modelBuilder.Entity<SetlistEntryDo>()
            .HasOne(e => e.Act)
            .WithMany(a => a.Entries)
            .HasForeignKey(e => new { e.SetlistId, e.ActNumber })
            .HasPrincipalKey(a => new { a.SetlistId, ActNumber = (uint?)a.ActNumber })
            .IsRequired(false); // because ActNumber is nullable

        modelBuilder.Entity<SetlistEntryDo>()
            .HasOne(e => e.Setlist)
            .WithMany(s => s.Entries)
            .HasForeignKey(e => new { e.SetlistId })
            .HasPrincipalKey(s => new { s.Id });
        
        modelBuilder.Entity<SetlistEntryDo>()
            .HasMany(e => e.SongExtras)
            .WithOne(extra => extra.SetlistEntry)
            .IsRequired();
        
        modelBuilder.Entity<SetlistEntryDo>()
            .Navigation(e => e.SongExtras)
            .AutoInclude();

        modelBuilder.Entity<SetlistEntryDo>()
            .Navigation(e => e.PlayedSong)
            .AutoInclude();
        
        modelBuilder.Entity<SetlistEntryDo>()
            .Navigation(e => e.PlayedSongVariant)
            .AutoInclude();

        modelBuilder.Entity<SetlistEntrySongExtraDo>()
            .Navigation(e => e.Song)
            .AutoInclude();
        
        modelBuilder.Entity<SongDo>()
            .Navigation(s => s.Album)
            .AutoInclude();
        modelBuilder.Entity<SongDo>()
            .Navigation(s => s.Variants)
            .AutoInclude();
        
        modelBuilder.Entity<SongVariantDo>()
            .HasOne(e => e.Song)
            .WithMany(s => s.Variants)
            .HasForeignKey(e => new { e.SongId })
            .HasPrincipalKey(s => new { s.Id });
        
        modelBuilder.Entity<SongVariantDo>()
            .Navigation(v => v.Song)
            .AutoInclude();
        
        modelBuilder.Entity<SetlistEntryDo>()
            .Navigation(e => e.PlayedMashup)
            .AutoInclude();
        
        modelBuilder.Entity<SongInMashupDo>(entity =>
        {
            entity.ToTable("SongInMashup");

            entity.HasKey(x => new { x.MashupId, x.SongId });

            entity.HasOne(x => x.Mashup)
                .WithMany(m => m.Songs)
                .HasForeignKey(x => x.MashupId);

            entity.HasOne(x => x.Song)
                .WithMany()
                .HasForeignKey(x => x.SongId);
        });
        
        modelBuilder.Entity<SongMashupDo>()
            .Navigation(e => e.Songs)
            .AutoInclude();
        
        modelBuilder.Entity<SongInMashupDo>()
            .Navigation(e => e.Song)
            .AutoInclude();
        
        modelBuilder.Entity<SongInMashupDo>()
            .Navigation(e => e.Mashup)
            .AutoInclude();
        
        modelBuilder.Entity<SetlistGameResultDo>()
            .HasOne<SetlistGuessDo>()
            .WithMany()
            .HasForeignKey(e => new { e.ConcertId, e.UserId })
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<SetlistGameResultDo>()
            .HasMany(e => e.Details)
            .WithOne()
            .HasForeignKey(d => d.ResultId)
            .OnDelete(DeleteBehavior.Cascade)
            .IsRequired();
        modelBuilder.Entity<SetlistGameResultDo>()
            .Navigation(e => e.Details)
            .AutoInclude();
    }
    
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);
        
        configurationBuilder.Properties<LinkinpediaUrl>()
            .HaveMaxLength(DataConstants.LinkinpediaUrlLength)
            .HaveConversion<LinkinpediaUrlValueConverter>();
    }
}