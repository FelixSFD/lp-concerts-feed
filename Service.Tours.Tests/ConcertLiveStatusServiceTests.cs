using Database.Tours.DataObjects;
using Database.Tours.Repositories;
using NSubstitute;
using Service.Tours.Exceptions;

namespace Service.Tours.Tests;

public class ConcertLiveStatusServiceTests
{
    private readonly IConcertRepository _concerts = Substitute.For<IConcertRepository>();
    private readonly IConcertLiveStatusRepository _statuses = Substitute.For<IConcertLiveStatusRepository>();

    [Fact]
    public async Task Get_HidesMissingAndDeletedConcerts()
    {
        var service = new ConcertLiveStatusService(_concerts, _statuses);
        Assert.Null(await service.GetAsync("concert"));
        _concerts.GetByPrimaryKeyWithoutReferencesAsync("concert", Arg.Any<CancellationToken>())
            .Returns(new ConcertDo { Id = "concert", DeletedAt = DateTimeOffset.UtcNow });
        Assert.Null(await service.GetAsync("concert"));
        await _statuses.DidNotReceive().FindAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Update_ForwardsValidStatus_EvenWhenEstimateIsExceeded()
    {
        var status = new ConcertLiveStatusDo
        {
            ConcertId = "concert", Status = ConcertLivePhase.Running, CurrentSongCount = 3, ExpectedSongCount = 2
        };
        _concerts.GetByPrimaryKeyWithoutReferencesAsync("concert", Arg.Any<CancellationToken>())
            .Returns(new ConcertDo { Id = "concert" });
        _statuses.SaveAsync(status, Arg.Any<CancellationToken>()).Returns(status);
        var service = new ConcertLiveStatusService(_concerts, _statuses);

        Assert.Same(status, await service.UpdateAsync(status));
        await _statuses.Received(1).SaveAsync(status, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Update_RejectsMissingOrDeletedConcert()
    {
        var service = new ConcertLiveStatusService(_concerts, _statuses);
        var status = new ConcertLiveStatusDo { ConcertId = "concert" };
        await Assert.ThrowsAsync<ConcertNotFoundException>(() => service.UpdateAsync(status));
        _concerts.GetByPrimaryKeyWithoutReferencesAsync("concert", Arg.Any<CancellationToken>())
            .Returns(new ConcertDo { Id = "concert", DeletedAt = DateTimeOffset.UtcNow });
        await Assert.ThrowsAsync<ConcertNotFoundException>(() => service.UpdateAsync(status));
        await _statuses.DidNotReceive().SaveAsync(Arg.Any<ConcertLiveStatusDo>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Update_RejectsInvalidInputs()
    {
        var service = new ConcertLiveStatusService(_concerts, _statuses);
        await Assert.ThrowsAsync<ArgumentException>(() => service.UpdateAsync(new ConcertLiveStatusDo { ConcertId = " " }));
        await Assert.ThrowsAsync<ArgumentException>(() => service.UpdateAsync(new ConcertLiveStatusDo { ConcertId = "concert", Revision = -1 }));
        await Assert.ThrowsAsync<ArgumentException>(() => service.UpdateAsync(new ConcertLiveStatusDo { ConcertId = "concert", Status = (ConcertLivePhase)999 }));
        await Assert.ThrowsAsync<ArgumentException>(() => service.UpdateAsync(new ConcertLiveStatusDo { ConcertId = "concert", CurrentSongTitle = " " }));
        await _statuses.DidNotReceive().SaveAsync(Arg.Any<ConcertLiveStatusDo>(), Arg.Any<CancellationToken>());
    }
}

