using Database.Tours.DataObjects;
using Database.Tours.Repositories;
using LPCalendar.DataStructure.Tours;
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
        var status = new UpdateConcertLiveStatusBo
        {
            ConcertId = "concert", Status = ConcertLivePhaseBo.Running, CurrentSongCount = 3, ExpectedSongCount = 2
        };
        var savedStatus = new ConcertLiveStatusDo
        {
            ConcertId = "concert", Status = ConcertLivePhase.Running, CurrentSongCount = 3,
            ExpectedSongCount = 2, Revision = 1, UpdatedAt = DateTimeOffset.UtcNow
        };
        _concerts.GetByPrimaryKeyWithoutReferencesAsync("concert", Arg.Any<CancellationToken>())
            .Returns(new ConcertDo { Id = "concert" });
        _statuses.SaveAsync(Arg.Any<ConcertLiveStatusDo>(), Arg.Any<CancellationToken>()).Returns(savedStatus);
        var service = new ConcertLiveStatusService(_concerts, _statuses);

        var result = await service.UpdateAsync(status);
        Assert.Equal(status.ConcertId, result.ConcertId);
        Assert.Equal(ConcertLivePhaseBo.Running, result.Status);
        Assert.Equal(savedStatus.Revision, result.Revision);
        await _statuses.Received(1).SaveAsync(Arg.Is<ConcertLiveStatusDo>(saved =>
            saved.ConcertId == status.ConcertId && saved.Status == ConcertLivePhase.Running &&
            saved.CurrentSongCount == 3 && saved.ExpectedSongCount == 2), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Update_RejectsMissingOrDeletedConcert()
    {
        var service = new ConcertLiveStatusService(_concerts, _statuses);
        var status = new UpdateConcertLiveStatusBo { ConcertId = "concert" };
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
        await Assert.ThrowsAsync<ArgumentException>(() => service.UpdateAsync(new UpdateConcertLiveStatusBo { ConcertId = " " }));
        await Assert.ThrowsAsync<ArgumentException>(() => service.UpdateAsync(new UpdateConcertLiveStatusBo { ConcertId = "concert", Revision = -1 }));
        await Assert.ThrowsAsync<ArgumentException>(() => service.UpdateAsync(new UpdateConcertLiveStatusBo { ConcertId = "concert", Status = (ConcertLivePhaseBo)999 }));
        await Assert.ThrowsAsync<ArgumentException>(() => service.UpdateAsync(new UpdateConcertLiveStatusBo { ConcertId = "concert", CurrentSongTitle = " " }));
        await _statuses.DidNotReceive().SaveAsync(Arg.Any<ConcertLiveStatusDo>(), Arg.Any<CancellationToken>());
    }
}

