using Common.Database.MySql.Repositories;
using Common.Utils.Diagnostics;
using Database.Tours.DataObjects;

namespace Database.Tours.Repositories;

public class SqlTourRepository(ToursDbContext dbContext)
    : SingleKeySqlRepositoryBase<TourDo, string>(dbContext, dbContext.Tours), ITourRepository
{
    protected override Task<TourDo> LoadReferences(TourDo dataObject)
    {
        return Task.FromResult(dataObject);
    }

    public async Task<TourLegDo?> GetTourLegByIdAsync(string tourId, string legId, CancellationToken cancellationToken = default)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity();
        activity?.SetTag("repository", nameof(SqlTourRepository));
        activity?.SetTag("tourId", tourId);
        activity?.SetTag("tourLegId", legId);
        
        return await dbContext.FindAsync<TourLegDo>([tourId, legId], cancellationToken);
    }
}