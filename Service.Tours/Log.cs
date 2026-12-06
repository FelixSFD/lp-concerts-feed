using Microsoft.Extensions.Logging;

namespace Service.Tours;

public static partial class Log
{
    [LoggerMessage(10000, LogLevel.Debug, "Start syncing concerts with last sync date: {lastSync}")]
    public static partial void StartConcertSync(ILogger logger, DateTimeOffset? lastSync);
    
    [LoggerMessage(10001, LogLevel.Information, "Finished syncing concerts with last sync date: {lastSync}; Updated: {updated}; Deleted: {deleted}; Duration: {duration}")]
    public static partial void FinishedConcertSync(ILogger logger, DateTimeOffset? lastSync, int updated, int deleted, TimeSpan duration);
    
    [LoggerMessage(10002, LogLevel.Information, "Finished syncing concerts with last sync date: {lastSync}; Updated: {updated}; Deleted: {deleted}; Duration: not measured")]
    public static partial void FinishedConcertSync(ILogger logger, DateTimeOffset? lastSync, int updated, int deleted);
    
    [LoggerMessage(10010, LogLevel.Debug, "Start syncing venues with last sync date: {lastSync}")]
    public static partial void StartVenueSync(ILogger logger, DateTimeOffset? lastSync);
    
    [LoggerMessage(10011, LogLevel.Information, "Finished syncing venues with last sync date: {lastSync}; Updated: {updated}; Deleted: {deleted}; Duration: {duration}")]
    public static partial void FinishedVenueSync(ILogger logger, DateTimeOffset? lastSync, int updated, int deleted, TimeSpan duration);
    
    [LoggerMessage(10012, LogLevel.Information, "Finished syncing venues with last sync date: {lastSync}; Updated: {updated}; Deleted: {deleted}; Duration: not measured")]
    public static partial void FinishedVenueSync(ILogger logger, DateTimeOffset? lastSync, int updated, int deleted);

    [LoggerMessage(10020, LogLevel.Debug, "Start syncing cities with last sync date: {lastSync}")]
    public static partial void StartCitySync(ILogger logger, DateTimeOffset? lastSync);
    
    [LoggerMessage(10021, LogLevel.Information, "Finished syncing cities with last sync date: {lastSync}; Updated: {updated}; Deleted: {deleted}; Duration: {duration}")]
    public static partial void FinishedCitySync(ILogger logger, DateTimeOffset? lastSync, int updated, int deleted, TimeSpan duration);
    
    [LoggerMessage(10022, LogLevel.Information, "Finished syncing cities with last sync date: {lastSync}; Updated: {updated}; Deleted: {deleted}; Duration: not measured")]
    public static partial void FinishedCitySync(ILogger logger, DateTimeOffset? lastSync, int updated, int deleted);

    [LoggerMessage(10030, LogLevel.Debug, "Start syncing countries with last sync date: {lastSync}")]
    public static partial void StartCountrySync(ILogger logger, DateTimeOffset? lastSync);
    
    [LoggerMessage(10031, LogLevel.Information, "Finished syncing countries with last sync date: {lastSync}; Updated: {updated}; Deleted: {deleted}; Duration: {duration}")]
    public static partial void FinishedCountrySync(ILogger logger, DateTimeOffset? lastSync, int updated, int deleted, TimeSpan duration);
    
    [LoggerMessage(10032, LogLevel.Information, "Finished syncing countries with last sync date: {lastSync}; Updated: {updated}; Deleted: {deleted}; Duration: not measured")]
    public static partial void FinishedCountrySync(ILogger logger, DateTimeOffset? lastSync, int updated, int deleted);
    
    [LoggerMessage(10040, LogLevel.Debug, "Generating concert stats; User: {userId}; Tour: {tourId}")]
    public static partial void StartGeneratingConcertStats(ILogger logger, string? userId, string? tourId);
    
    [LoggerMessage(10041, LogLevel.Debug, "Generated concert stats; User: {userId}; Tour: {tourId}; Concerts: {numberOfConcerts}; Venues: {numberOfVenues}; Cities: {numberOfCities}; Countries: {numberOfCountries}")]
    public static partial void FinishedGeneratingConcertStats(ILogger logger, string? userId, string? tourId, int numberOfConcerts, int numberOfVenues, int numberOfCities, int numberOfCountries);
    
    [LoggerMessage(10042, LogLevel.Debug, "Loaded {numberOfConcerts} concerts for stats; User: {userId}; Tour: {tourId}")]
    public static partial void LoadedConcertsForStats(ILogger logger, int numberOfConcerts, string? userId, string? tourId);
    
    [LoggerMessage(10045, LogLevel.Debug, "Generating song stats; User: {userId}; Tour: {tourId}")]
    public static partial void StartGeneratingSongStats(ILogger logger, string? userId, string? tourId);
    
    [LoggerMessage(10046, LogLevel.Debug, "Generated song stats; User: {userId}; Tour: {tourId}; Number of songs: {numberOfSongs}")]
    public static partial void FinishedGeneratingSongStats(ILogger logger, string? userId, string? tourId, int numberOfSongs);

    [LoggerMessage(10047, LogLevel.Debug, "Loading live song counts for {numberOfConcerts} concerts; User: {userId}; Tour: {tourId}")]
    public static partial void LoadingLiveSongCounts(ILogger logger, int numberOfConcerts, string? userId, string? tourId);

    [LoggerMessage(10048, LogLevel.Debug, "Loaded {numberOfSongs} live song counts; User: {userId}; Tour: {tourId}")]
    public static partial void LoadedLiveSongCounts(ILogger logger, int numberOfSongs, string? userId, string? tourId);

    [LoggerMessage(10049, LogLevel.Debug, "Generating song rarity stats; Selection user: {selectionUserId}; Selection tour: {selectionTourId}; Reference user: {referenceUserId}; Reference tour: {referenceTourId}")]
    public static partial void StartGeneratingSongRarityStats(ILogger logger, string? selectionUserId, string? selectionTourId, string? referenceUserId, string? referenceTourId);

    [LoggerMessage(10050, LogLevel.Debug, "Generated song rarity stats; Selection user: {selectionUserId}; Selection tour: {selectionTourId}; Reference user: {referenceUserId}; Reference tour: {referenceTourId}; Songs: {numberOfSongs}; Reference concerts with setlists: {concertsWithSetlists}; Reference concerts: {referenceConcerts}")]
    public static partial void FinishedGeneratingSongRarityStats(ILogger logger, string? selectionUserId, string? selectionTourId, string? referenceUserId, string? referenceTourId, int numberOfSongs, int concertsWithSetlists, int referenceConcerts);

    [LoggerMessage(10051, LogLevel.Debug, "Loading song rarity data for {numberOfConcerts} concerts; Reference user: {referenceUserId}; Reference tour: {referenceTourId}")]
    public static partial void LoadingSongRarityData(ILogger logger, int numberOfConcerts, string? referenceUserId, string? referenceTourId);

    [LoggerMessage(10052, LogLevel.Debug, "Loaded song rarity data; Reference user: {referenceUserId}; Reference tour: {referenceTourId}; Concerts with setlists: {concertsWithSetlists}; Song-concert counts: {numberOfSongConcertCounts}")]
    public static partial void LoadedSongRarityData(ILogger logger, string? referenceUserId, string? referenceTourId, int concertsWithSetlists, int numberOfSongConcertCounts);

    [LoggerMessage(10053, LogLevel.Information, "Main stage time changed for concert {concertId}. Previous: {previousStageTime}, New: {newStageTime}")]
    public static partial void MainStageTimeChanged(ILogger logger, string concertId, DateTime? previousStageTime, DateTime? newStageTime);

    [LoggerMessage(10054, LogLevel.Error, "Failed to queue stage time confirmed notification for concert {concertId}. The concert was saved anyway.")]
    public static partial void FailedToQueueStageTimeNotification(ILogger logger, string concertId, Exception exception);
    
    [LoggerMessage(10055, LogLevel.Error, "Failed to queue silent sync notification. The concert was saved anyway.")]
    public static partial void FailedToQueueSilentSyncNotification(ILogger logger, Exception exception);
}