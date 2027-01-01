using System.Security.Cryptography;
using Database.Tours.DataObjects;
using Database.Tours.Repositories;
using NSubstitute;
using Xunit;

namespace Service.PushNotifications.Tests;

public class ConcertLiveActivityRegistrationServiceTests
{
    private const string Id = "20e28af7-bf05-4d24-a8a8-88f4cd54d329";
    private static readonly string Secret = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    private readonly IConcertLiveActivityRegistrationRepository _registrations = Substitute.For<IConcertLiveActivityRegistrationRepository>();
    private readonly IConcertRepository _concerts = Substitute.For<IConcertRepository>();

    [Fact]
    public async Task Register_CreatesAnonymousRegistrationWithHashedSecret()
    {
        _concerts.GetByPrimaryKeyWithoutReferencesAsync("concert", Arg.Any<CancellationToken>())
            .Returns(new ConcertDo { Id = "concert" });
        var service = new ConcertLiveActivityRegistrationService(_registrations, _concerts, TimeProvider.System);

        await service.RegisterAsync(Id, Secret, "concert", "aabb", true);

        _registrations.Received(1).Add(Arg.Is<ConcertLiveActivityRegistrationDo>(r =>
            r.Id == Id && r.ConcertId == "concert" && r.Token == "AABB" && r.Sandbox && r.Version == 1 &&
            r.SecretHash.SequenceEqual(SHA256.HashData(Convert.FromHexString(Secret))) &&
            r.ExpiresAt == r.CreatedAt.AddHours(8)));
        await _registrations.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Register_RotatesOnlyWithTheSameSecretAndConcert()
    {
        var registration = Existing();
        _registrations.FindAsync(Id, Arg.Any<CancellationToken>()).Returns(registration);
        var service = new ConcertLiveActivityRegistrationService(_registrations, _concerts, TimeProvider.System);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.RegisterAsync(Id, new string('A', 64), "concert", "ccdd", true));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.RegisterAsync(Id, Secret, "other", "ccdd", true));
        Assert.Equal("AABB", registration.Token);
        await service.RegisterAsync(Id, Secret, "concert", "ccdd", true);
        Assert.Equal("CCDD", registration.Token);
        Assert.Equal(0, registration.LastDeliveredRevision);
        Assert.Equal(2, registration.Version);
        await _registrations.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Unregister_RequiresSecretAndIsIdempotentForMissingId()
    {
        var registration = Existing();
        _registrations.FindAsync(Id, Arg.Any<CancellationToken>()).Returns(registration);
        var service = new ConcertLiveActivityRegistrationService(_registrations, _concerts, TimeProvider.System);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.UnregisterAsync(Id, new string('A', 64), "concert"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.UnregisterAsync(Id, Secret, "other"));
        _registrations.DidNotReceive().Remove(Arg.Any<ConcertLiveActivityRegistrationDo>());
        await service.UnregisterAsync(Id, Secret, "concert");
        _registrations.Received(1).Remove(registration);
        _registrations.FindAsync(Id, Arg.Any<CancellationToken>()).Returns((ConcertLiveActivityRegistrationDo?)null);
        await service.UnregisterAsync(Id, Secret, "concert");
        await _registrations.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Register_RejectsInvalidInputAndDeletedConcerts()
    {
        var service = new ConcertLiveActivityRegistrationService(_registrations, _concerts, TimeProvider.System);
        await Assert.ThrowsAsync<ArgumentException>(() => service.RegisterAsync(Id, "short", "concert", "aabb", false));
        await Assert.ThrowsAsync<ArgumentException>(() => service.RegisterAsync(Id, Secret, "concert", "bad/token", false));
        _concerts.GetByPrimaryKeyWithoutReferencesAsync("concert", Arg.Any<CancellationToken>())
            .Returns(new ConcertDo { Id = "concert", DeletedAt = DateTimeOffset.UtcNow });
        await Assert.ThrowsAsync<ArgumentException>(() => service.RegisterAsync(Id, Secret, "concert", "aabb", false));
        _registrations.DidNotReceive().Add(Arg.Any<ConcertLiveActivityRegistrationDo>());
    }

    private static ConcertLiveActivityRegistrationDo Existing() => new()
    {
        Id = Id, ConcertId = "concert", Token = "AABB", Sandbox = true,
        SecretHash = SHA256.HashData(Convert.FromHexString(Secret)),
        CreatedAt = DateTimeOffset.UtcNow, ExpiresAt = DateTimeOffset.UtcNow.AddHours(8),
        Version = 1, LastDeliveredRevision = 3
    };
}

