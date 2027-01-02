using Common.Database.Repositories;
using Database.Users.DataObjects;

namespace Database.Users.Repositories;

/// <summary>Persists Live Activity push-to-start tokens, keyed by the token itself.</summary>
public interface ILiveActivityStartTokenRepository
    : IRepositoryBase<LiveActivityStartTokenDo>, ISingleKeyRepositoryBase<LiveActivityStartTokenDo, string>;
