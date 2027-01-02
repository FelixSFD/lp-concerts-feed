using Common.Database.MySql.Repositories;
using Database.Users.DataObjects;

namespace Database.Users.Repositories;

/// <summary>MySQL implementation of the push-to-start token repository.</summary>
public class SqlLiveActivityStartTokenRepository(UsersDbContext dbContext)
    : SingleKeySqlRepositoryBase<LiveActivityStartTokenDo, string>(dbContext, dbContext.LiveActivityStartTokens),
        ILiveActivityStartTokenRepository
{
    /// <inheritdoc />
    /// <remarks>Skips the base implementation, which would write the secret token to the telemetry traces.</remarks>
    public override async Task<LiveActivityStartTokenDo?> GetByPrimaryKeyAsync(string primaryKey, CancellationToken cancellationToken = default) =>
        await DbSet.FindAsync([primaryKey], cancellationToken);

    /// <inheritdoc />
    protected override Task<LiveActivityStartTokenDo> LoadReferences(LiveActivityStartTokenDo dataObject) => Task.FromResult(dataObject);
}
