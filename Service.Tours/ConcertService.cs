using System.Diagnostics;
using Common.Database;
using Common.Database.Repositories;
using Common.Utils;
using Common.Utils.Diagnostics;
using Common.Utils.Pagination;
using Database.Tours.DataObjects;
using Database.Tours.Filters;
using Database.Tours.Repositories;
using LPCalendar.DataStructure;
using LPCalendar.DataStructure.Tours;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.Extensions.Logging;
using Service.PushNotifications;
using Service.PushNotifications.Notifications;
using Service.Tours.DataStructure;
using Service.Tours.Exceptions;

namespace Service.Tours;

/// <summary>
/// Service to manage concert data
/// </summary>
/// <param name="concertRepository"></param>
/// <param name="concertTypeRepository"></param>
/// <param name="logger"></param>
public class ConcertService(
    IConcertRepository concertRepository,
    IConcertTypeRepository concertTypeRepository,
    IUserConcertBookmarkRepository userConcertBookmarkRepository,
    IPushNotificationQueue pushNotificationQueue,
    IOutputCacheStore outputCacheStore,
    ILogger<ConcertService> logger)
{
    private static readonly ActivitySource ActivitySource = ActivitySourceProvider.Default;
    
    #region Concert Types
    
    /// <summary>
    /// Creates a new type of concert
    /// </summary>
    /// <param name="request"></param>
    /// <returns></returns>
    public async Task<ConcertTypeBo> CreateConcertTypeAsync(CreateConcertTypeRequest request)
    {
        logger.LogDebug("Creating concert type with name: {typeName}", request.Name);
        var typeDo = request.ToDo();
        concertTypeRepository.Add(typeDo);
        await concertTypeRepository.SaveChangesAsync();
        logger.LogDebug("Successfully created concert type with name: {typeName} (ID: {id})", request.Name, typeDo.Id);
        return typeDo.ToBo();
    }
    
    /// <summary>
    /// Updates a type of concert
    /// </summary>
    /// <param name="request"></param>
    /// <param name="id">ID of the concert type</param>
    /// <returns></returns>
    public async Task<ConcertTypeBo> UpdateConcertTypeAsync(UpdateConcertTypeRequest request, uint id)
    {
        logger.LogDebug("Updating concert type with ID: {id}", id);
        var typeDo = await concertTypeRepository.GetByPrimaryKeyWithoutReferencesAsync(id) ?? throw new ConcertTypeNotFoundException(id);
        typeDo.UpdateFromRequestDto(request);
        concertTypeRepository.Update(typeDo);
        await concertTypeRepository.SaveChangesAsync();
        logger.LogDebug("Successfully updated concert type with name: {typeName} (ID: {id})", request.Name, typeDo.Id);
        return typeDo.ToBo();
    }

    /// <summary>
    /// Returns the <see cref="ConcertTypeBo"/> for a given ID
    /// </summary>
    /// <param name="id">ID of the concert type</param>
    /// <returns>Information about the concert type</returns>
    /// <exception cref="ConcertTypeNotFoundException">if the type does not exist</exception>
    public async Task<ConcertTypeBo> GetConcertTypeAsync(uint id)
    {
        logger.LogDebug("Read concert type with ID: {id}", id);
        var type = await concertTypeRepository.GetByPrimaryKeyAsync(id) ?? throw new ConcertTypeNotFoundException(id);
        logger.LogDebug("Found concert type: {name}", type.Name);
        return type.ToBo();
    }
    
    /// <summary>
    /// Returns all <see cref="ConcertTypeBo"/>s
    /// </summary>
    /// <param name="cancellationToken">Token to cancel the request</param>
    /// <returns>Information about all concert types</returns>
    public IAsyncEnumerable<ConcertTypeBo> GetConcertTypesAsync(CancellationToken cancellationToken)
    {
        logger.LogDebug("Read all concert types");
        return concertTypeRepository
            .FindAsync(cancellationToken: cancellationToken)
            .Select(DoMapper.ToBo);
    }
    
    #endregion

    /// <summary>
    /// Creates a new concert
    /// </summary>
    /// <param name="request"></param>
    public async Task<RawConcertBo> CreateConcertAsync(CreateConcertRequestBo request)
    {
        logger.LogDebug("Requested to create a new concert");
        var concert = request.ToDo();
        concertRepository.Add(concert);
        await concertRepository.SaveChangesAsync();
        logger.LogDebug("Successfully created concert with ID: {concertId}", concert.Id);
        var concertDetails = await concertRepository.GetByPrimaryKeyAsync(concert.Id) ?? throw new ConcertNotFoundException("new");
        SendSilentSyncNotification();
        return concertDetails.ToBo();
    }
    
    /// <summary>
    /// Updates an existing concert
    /// </summary>
    /// <param name="request"></param>
    /// <param name="concertId">ID of the concert to update</param>
    public async Task<RawConcertBo> UpdateConcertAsync(string concertId, UpdateConcertRequestBo request)
    {
        logger.LogDebug("Requested to update the concert with ID: {concertId}", concertId);
        using var activity = ActivitySource.StartActivity();
        
        var concert = await concertRepository.GetByPrimaryKeyWithoutReferencesAsync(concertId) ?? throw new ConcertNotFoundException(concertId);
        var previousStageTime = concert.MainStageTime;
        concert.UpdateFromRequestBo(request);
        concertRepository.Update(concert);
        await concertRepository.SaveChangesAsync();
        logger.LogDebug("Successfully updated concert with ID: {concertId}", concert.Id);
        var concertDetails = await concertRepository.GetByPrimaryKeyAsync(concert.Id) ?? throw new ConcertNotFoundException(concert.Id);
        
        SendSilentSyncNotification();
        
        if (previousStageTime != concertDetails.MainStageTime && concertDetails.MainStageTime != null)
        {
            SendStageTimeConfirmedNotification(previousStageTime, concertDetails);
        }
        
        return concertDetails.ToBo();
    }

    /// <summary>
    /// Sends a <see cref="StageTimeConfirmedNotification"/> if the main stage time of a concert has changed.
    /// </summary>
    /// <param name="previousStageTime"></param>
    /// <param name="concertDetails"></param>
    private void SendStageTimeConfirmedNotification(DateTime? previousStageTime,
        ConcertDo concertDetails)
    {
        if (!concertDetails.MainStageTime.HasValue)
            return;
        
        Log.MainStageTimeChanged(logger, concertDetails.Id, previousStageTime, concertDetails.MainStageTime);
            
        using var activity = ActivitySource.StartActivity();
            
        try
        {
            var notification = new StageTimeConfirmedNotification
            {
                ConcertId = concertDetails.Id,
                MainStageTime = concertDetails.MainStageTime.Value,
                CityName = concertDetails.Venue.City.Name,
                CountryName = concertDetails.Venue.City.Country.Name,
                TimeZone = TimeZoneInfo.FindSystemTimeZoneById(concertDetails.Venue.TimeZone),
            };
            pushNotificationQueue.TryEnqueue(notification);
        }
        catch (Exception ex)
        {
            Log.FailedToQueueStageTimeNotification(logger, concertDetails.Id, ex);
        }
    }

    /// <summary>
    /// Returns the concert without any of the referenced objects like the venue
    /// </summary>
    /// <param name="id">ID of the concert</param>
    /// <param name="includeDeleted">true, if deleted concerts are allowed to be returned. (Default: false)</param>
    /// <returns></returns>
    /// <exception cref="ConcertNotFoundException">if the concert does not exist</exception>
    public async Task<RawConcertBo> GetConcertWithoutDetailsByIdAsync(string id, bool includeDeleted = false)
    {
        logger.LogDebug("Requested concert without references to other objects. ID: {id}", id);
        var concert = await concertRepository.GetByPrimaryKeyWithoutReferencesAsync(id) ?? throw new ConcertNotFoundException(id);
        if (!includeDeleted)
        {
            ThrowNotFoundExceptionIfConcertDeleted(concert);
        }
        logger.LogDebug("Found concert.");
        return concert.ToBo();
    }
    
    /// <summary>
    /// Returns the concert including all the referenced objects like the venue
    /// </summary>
    /// <param name="id">ID of the concert</param>
    /// <param name="includeDeleted">true, if deleted concerts are allowed to be returned. (Default: false)</param>
    /// <returns></returns>
    /// <exception cref="ConcertNotFoundException">if the concert does not exist</exception>
    public async Task<ConcertDetailsBo> GetConcertByIdAsync(string id, bool includeDeleted = false)
    {
        logger.LogDebug("Requested concert including references to other objects. ID: {id}", id);
        var concert = await concertRepository.GetByPrimaryKeyAsync(id) ?? throw new ConcertNotFoundException(id);
        if (!includeDeleted)
        {
            ThrowNotFoundExceptionIfConcertDeleted(concert);
        }
        logger.LogDebug("Found concert.");
        return concert.ToBoWithDetails();
    }

    private void ThrowNotFoundExceptionIfConcertDeleted(ConcertDo concert)
    {
        if (concert.DeletedAt != null && concert.DeletedAt <= DateTimeOffset.UtcNow)
        {
            logger.LogInformation("The concert with ID '{concertId}' was found in the database, but it's marked as deleted.", concert.Id);
           throw new ConcertNotFoundException(concert.Id); 
        }
    }

    /// <summary>
    /// Returns the next concert after the current time.
    /// </summary>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<ConcertDetailsBo?> GetNextConcert(CancellationToken cancellationToken)
    {
        var concertFilter = new ConcertFilter
        {
            After = DateTimeOffset.Now.AddHours(-4),
        };
        
        var paginationParams = new PaginationParams(0, 1);
        var sortDescriptor = new SortDescriptor("date");
        
        logger.LogDebug("Getting first concert after {afterDate}", concertFilter.After);
        
        var concert = await concertRepository
            .FindAsync(concertFilter, [sortDescriptor], paginationParams: paginationParams, cancellationToken: cancellationToken)
            .FirstOrDefaultAsync(cancellationToken);
        return concert?.ToBoWithDetails();
    }

    /// <summary>
    /// Returns a (filtered) list of concerts.
    /// </summary>
    /// <param name="cancellationToken"></param>
    /// <param name="filter">Filter and sorting</param>
    /// <returns>Details about the concerts matching the filter</returns>
    public async Task<AsyncPaginationResult<ConcertDetailsBo>> GetConcertsWithDetailsPaginatedAsync(CancellationToken cancellationToken, GetConcertsFilterDto filter)
    {
        logger.LogDebug("Getting concerts with details... Fetching starting with result {offset} and take {limit}", filter.Skip, filter.Limit);
        var paginationParams = new PaginationParams(filter.Skip, filter.Limit);
        var timeFilter = new TimeOnly(12, 0);
        var concertFilter = new ConcertFilter
        {
            TourId = filter.TourId,
            TourLegId = filter.TourLegId,
            CountryCode = filter.CountryCode,
            Country = filter.Country,
            City = filter.City,
            Venue = filter.Venue,
            CustomTitle = filter.CustomTitle,
            Before = filter.Before?.ToDateTime(timeFilter),
            After = filter.After?.ToDateTime(timeFilter),
            StatusIn = filter.StatusIn?.Select(DoMapper.ToDo).ToList(),
        };
        var paginatedResult = await concertRepository
            .GetConcertsAsync(cancellationToken, concertFilter, orderBy: filter.OrderBy.Select(SortDescriptor.FromString), paginationParams);
        logger.LogDebug("Query would return {count} concerts. A maximum of {limit} will be returned", paginatedResult.TotalCount, filter.Limit);
        return new AsyncPaginationResult<ConcertDetailsBo>
        {
            TotalResults = paginatedResult.TotalCount,
            Limit = (int)filter.Limit,
            Offset = (int)filter.Skip,
            Results = paginatedResult.Results.Select(DoMapper.ToBoWithDetails),
        };
    }
    
    /// <summary>
    /// Returns a (filtered) list of concerts.
    /// </summary>
    /// <param name="cancellationToken"></param>
    /// <param name="filter">Filter and sorting</param>
    /// <returns>Details about the concerts matching the filter</returns>
    public IAsyncEnumerable<ConcertDetailsBo> GetConcertsWithDetails(CancellationToken cancellationToken, GetConcertsFilterDto filter)
    {
        logger.LogDebug("Getting concerts with details... Fetching starting with result {offset} and take {limit}", filter.Skip, filter.Limit);
        var paginationParams = new PaginationParams(filter.Skip, filter.Limit);
        var timeFilter = new TimeOnly(12, 0);
        var concertFilter = new ConcertFilter
        {
            CountryCode = filter.CountryCode,
            Country = filter.Country,
            City = filter.City,
            Venue = filter.Venue,
            CustomTitle = filter.CustomTitle,
            Before = filter.Before?.ToDateTime(timeFilter),
            After = filter.After?.ToDateTime(timeFilter),
            StatusIn = filter.StatusIn?.Select(DoMapper.ToDo).ToList(),
        };
        var result = concertRepository
            .GetConcerts(cancellationToken, concertFilter, orderBy: filter.OrderBy.Select(SortDescriptor.FromString), paginationParams);
        return result.Select(DoMapper.ToBoWithDetails);
    }
    
    /// <summary>
    /// Returns concerts that happened on a specific day
    /// </summary>
    /// <param name="cancellationToken"></param>
    /// <param name="month"></param>
    /// <param name="day"></param>
    /// <returns></returns>
    public IAsyncEnumerable<ConcertDetailsBo> GetHistoricConcertsOnDay(int month, int day, CancellationToken cancellationToken)
    {
        logger.LogDebug("Getting concerts that happened on {month}/{day}", month, day);
        return concertRepository.GetOnThisDay(cancellationToken, month, day).Select(DoMapper.ToBoWithDetails);
    }

    /// <summary>
    /// Deletes a concert
    /// </summary>
    /// <param name="concertId"></param>
    /// <param name="removeFromDb">true, if the entry should actually be removed from the DB. The default is "false", which only marks the concert as deleted.</param>
    /// <exception cref="ConcertNotFoundException">if the concert doesn't exist</exception>
    public async Task DeleteConcertAsync(string concertId, bool removeFromDb = false)
    {
        logger.LogInformation("Deleting concert with ID: {concertId}", concertId);
        var concert = await concertRepository.GetByPrimaryKeyWithoutReferencesAsync(concertId) ?? throw new ConcertNotFoundException(concertId);
        logger.LogDebug("Found concert.");
        if (removeFromDb)
        {
            logger.LogWarning("Will actually remove the concert '{concertId}' from the database", concertId);
            concertRepository.Delete(concert);
        }
        else
        {
            concert.DeletedAt = DateTime.UtcNow;
            concertRepository.Update(concert);
            logger.LogDebug("Marked concert as deleted.");
        }
        
        await concertRepository.SaveChangesAsync();

        SendSilentSyncNotification();
    }

    /// <summary>
    /// Returns information about adjacent concerts to the specified concert. Like the one before and after the specified concert.
    /// </summary>
    /// <param name="concertId">ID of the concert to start the search at</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    /// <exception cref="ConcertNotFoundException">if the concert with ID <paramref name="concertId"/> was not found</exception>
    public async Task<AdjacentConcertsBo> GetAdjacentConcerts(string concertId, CancellationToken cancellationToken)
    {
        logger.LogDebug("Load adjacent concerts to: {currentId}", concertId);
        var currentConcert = await concertRepository.GetByPrimaryKeyWithoutReferencesAsync(concertId) ?? throw new ConcertNotFoundException(concertId);
        logger.LogDebug("Found current concert.");
        var pagingPrev = new PaginationParams(0, 2);
        var pagingNext = new PaginationParams(0, 2);
        var getPreviousFilter = new Database.Tours.Filters.ConcertFilter
        {
            Before = currentConcert.PostedStartTime
        };
        var getNextFilter = new Database.Tours.Filters.ConcertFilter
        {
            After = currentConcert.PostedStartTime
        };

        var orderByPrev = new SortDescriptor("date", true);
        var orderByNext = new SortDescriptor("date");
        
        var getPreviousTask = concertRepository
            .GetConcerts(cancellationToken, getPreviousFilter, [orderByPrev], pagingPrev)
            .FirstOrDefaultAsync(c => c.Id != currentConcert.Id, cancellationToken);
        var getNextTask = concertRepository
            .GetConcerts(cancellationToken, getNextFilter, [orderByNext], pagingNext)
            .FirstOrDefaultAsync(c => c.Id != currentConcert.Id, cancellationToken);

        var previousConcert = await getPreviousTask;
        var nextConcert = await getNextTask;
        
        logger.LogDebug("Loaded adjacent concerts. Before: {before}, After: {after}", previousConcert?.Id, nextConcert?.Id);
        
        return new AdjacentConcertsBo
        {
            Previous = previousConcert?.ToBoWithDetails(),
            Next = nextConcert?.ToBoWithDetails()
        };
    }

    /// <summary>
    /// Sets a bookmark for a user at a concert. This can also be used to remove a bookmark.
    /// </summary>
    /// <param name="userId"></param>
    /// <param name="concertId"></param>
    /// <param name="bookmarkStatus"></param>
    /// <param name="cancellationToken"></param>
    public async Task SetBookmarkForUserAtConcertAsync(string userId, string concertId,
        ConcertBookmark.BookmarkStatus bookmarkStatus, CancellationToken cancellationToken = default)
    {
        // check if entry for bookmark already exists
        var bookmark = await userConcertBookmarkRepository.GetByUserIdAndConcertIdAsync(userId, concertId, cancellationToken);
        if (bookmark == null)
        {
            // we need to create a new bookmark
            bookmark = new UserConcertBookmarkDo
            {
                UserId = userId,
                ConcertId = concertId,
                Status = bookmarkStatus.ToDo()
            };
            userConcertBookmarkRepository.Add(bookmark);
        }
        else
        {
            // bookmark exists. Update it
            bookmark.Status = bookmarkStatus.ToDo();
            userConcertBookmarkRepository.Update(bookmark);
        }
        
        // save the changes
        await userConcertBookmarkRepository.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Gets the status of the bookmarks for a concert
    /// </summary>
    /// <param name="concertId"></param>
    /// <returns></returns>
    public async Task<ConcertBookmarkStatusBo> GetBookmarkStatusForConcert(string concertId, string? userId = null, CancellationToken cancellationToken = default)
    {
        logger.LogDebug("Getting bookmark status for concert with ID: {concertId}", concertId);
        ConcertBookmark.BookmarkStatus? userStatus = null;
        if (!string.IsNullOrEmpty(userId))
        {
            logger.LogDebug("Checking bookmark status for user: {userId}", userId);
            var userBookmark = await userConcertBookmarkRepository.GetByUserIdAndConcertIdAsync(userId, concertId, cancellationToken);
            userStatus = userBookmark?.Status.ToBo();
        }
        
        var bookmarkStatusList = await userConcertBookmarkRepository.GetByConcertId(concertId, cancellationToken);
        var countBookmarked = bookmarkStatusList.Count(x => x.Status == UserConcertBookmarkDo.BookmarkStatus.Bookmarked);
        var countAttending = bookmarkStatusList.Count(x => x.Status == UserConcertBookmarkDo.BookmarkStatus.Attending);
        logger.LogDebug("Count of bookmarked: {countBookmarked}, Count of attending: {countAttending}", countBookmarked, countAttending);
        return new ConcertBookmarkStatusBo
        {
            Bookmarked = countBookmarked,
            Attending = countAttending,
            UserStatus = userStatus,
        };
    }

    /// <summary>
    /// Returns upcoming concerts that the user has bookmarked.
    /// </summary>
    /// <param name="userId"></param>
    /// <param name="status"></param>
    /// <param name="limit"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public IAsyncEnumerable<ConcertDetailsBo> GetBookmarkedConcertsForAsync(string userId, ConcertBookmark.BookmarkStatus status, int limit, CancellationToken cancellationToken = default)
    {
        return concertRepository
            .GetUpcomingBookmarkedConcertsForAsync(userId, status.ToDo(), cancellationToken)
            .Take(limit)
            .Select(DoMapper.ToBoWithDetails);
    }
    
    public async Task UpdateConcertStatusAsync(IEnumerable<ConcertDetailsBo> concerts, ConcertDto.ConcertStatusValue status, CancellationToken cancellationToken = default)
    {
        logger.LogDebug("Updating status for multiple concerts to {status}", status);
        using var activity = ActivitySource.StartActivity();
        activity?.SetTag("newStatus", status);
        
        var concertDos = concertRepository.GetByIds(concerts.Select(c => c.Id));
        var newStatus = status.ToDo();
        await foreach (var concertDo in concertDos.WithCancellation(cancellationToken))
        {
            concertDo.Status = newStatus;
            concertRepository.Update(concertDo);
        }
        
        await concertRepository.SaveChangesAsync(cancellationToken);
        
        logger.LogDebug("Successfully saved multiple concerts.");
        
        SendSilentSyncNotification();
        await ClearConcertsCacheAsync(cancellationToken);
    }

    private async Task ClearConcertsCacheAsync(CancellationToken cancellationToken = default)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity();
        await outputCacheStore.EvictByTagAsync(CacheTags.ConcertsAll, cancellationToken);
    }
    
    /// <summary>
    /// Sends a silent push notification to all devices to trigger a sync of the concert data.
    /// This is useful when concert data has changed and we want to ensure that all devices have the latest information.
    /// </summary>
    private void SendSilentSyncNotification()
    {
        using var activity = ActivitySource.StartActivity();
            
        try
        {
            var notification = new ConcertSyncSilentPushNotification();
            pushNotificationQueue.TryEnqueue(notification);
        }
        catch (Exception ex)
        {
            Log.FailedToQueueSilentSyncNotification(logger, ex);
        }
    }
}