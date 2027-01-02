using Database.Users.DataObjects;
using Database.Users.Repositories;
using NSubstitute;
using Service.PushNotifications.DataStructure;
using Xunit;

namespace Service.PushNotifications.Tests;

public class LiveActivityStartTokenServiceTests
{
    private readonly ILiveActivityStartTokenRepository _repository = Substitute.For<ILiveActivityStartTokenRepository>();

    [Fact]
    public async Task Register_AddsUnknownToken()
    {
        await new LiveActivityStartTokenService(_repository).RegisterAsync(
            new LiveActivityStartTokenBo { Token = "token", UserId = "user" }, CancellationToken.None);

        _repository.Received(1).Add(Arg.Is<LiveActivityStartTokenDo>(d => d.Token == "token" && d.UserId == "user"));
        await _repository.Received(1).SaveChangesAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Register_RenewsKnownTokenAndReplacesOwner()
    {
        var existing = new LiveActivityStartTokenDo { Token = "token", UserId = "old", ExpiresAt = DateTimeOffset.UtcNow };
        _repository.GetByPrimaryKeyAsync("token", CancellationToken.None).Returns(existing);

        await new LiveActivityStartTokenService(_repository).RegisterAsync(
            new LiveActivityStartTokenBo { Token = "token" }, CancellationToken.None);

        Assert.Null(existing.UserId);
        Assert.Null(existing.ExpiresAt);
        Assert.NotNull(existing.UpdatedAt);
        _repository.DidNotReceive().Add(Arg.Any<LiveActivityStartTokenDo>());
        await _repository.Received(1).SaveChangesAsync(CancellationToken.None);
    }
}
