using Common.Database.Repositories;
using Database.Tours.DataObjects;

namespace Database.Tours.Repositories;

/// <summary>
/// Repository to manage tours
/// </summary>
public interface ITourRepository : ISingleKeyRepositoryBase<TourDo, string>, IRepositoryBase<TourDo>
{
    /// <summary>
    /// Returns the tour leg with the given ID for the tour with the given ID
    /// </summary>
    /// <param name="tourId">The ID of the tour</param>
    /// <param name="legId">The ID of the tour leg</param>
    /// <param name="cancellationToken">A cancellation token</param>
    /// <returns>The tour leg with the given ID, or null if not found</returns>
    public Task<TourLegDo?> GetTourLegByIdAsync(string tourId, string legId, CancellationToken cancellationToken = default);
}