using Common.Database.Repositories;
using Database.Users.DataObjects;

namespace Database.Users.Repositories;

/// <summary>Persists push device registrations.</summary>
public interface IDeviceTokenRepository : IRepositoryBase<DeviceTokenDo>, ISingleKeyRepositoryBase<DeviceTokenDo, string>
{
    /// <summary>Finds the registration for an exact token and platform, regardless of its user.</summary>
    Task<DeviceTokenDo?> FindByTokenAsync(string platform, string token, CancellationToken cancellationToken = default);

    /// <summary>Streams registrations for a platform, optionally restricted to one user.</summary>
    IAsyncEnumerable<DeviceTokenDo> FindRecipientsAsync(string platform, string? userId = null, CancellationToken cancellationToken = default);

    /// <summary>Creates a registration, returning false if another request registered the same token first.</summary>
    Task<bool> TryAddAsync(DeviceTokenDo deviceToken, CancellationToken cancellationToken = default);
}
