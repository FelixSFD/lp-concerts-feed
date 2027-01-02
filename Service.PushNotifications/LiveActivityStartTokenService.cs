using Database.Users.DataObjects;
using Database.Users.Repositories;
using Service.PushNotifications.DataStructure;

namespace Service.PushNotifications;

/// <summary>Registers the tokens used to start Live Activities remotely.</summary>
public class LiveActivityStartTokenService(ILiveActivityStartTokenRepository repository)
{
    /// <summary>Registers or renews a token, replacing its previous user association.</summary>
    public async Task RegisterAsync(LiveActivityStartTokenBo startToken, CancellationToken cancellationToken)
    {
        var existing = await repository.GetByPrimaryKeyAsync(startToken.Token, cancellationToken);
        if (existing is null)
        {
            repository.Add(new LiveActivityStartTokenDo { Token = startToken.Token, UserId = startToken.UserId });
        }
        else
        {
            existing.UserId = startToken.UserId;
            existing.UpdatedAt = DateTimeOffset.UtcNow;
            // The device still uses this token, so it is valid again.
            existing.ExpiresAt = null;
        }

        await repository.SaveChangesAsync(cancellationToken);
    }
}
