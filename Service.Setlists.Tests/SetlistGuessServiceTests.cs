using Database.Setlists.DataObjects;
using Database.Setlists.Repositories;
using NSubstitute;
using LPCalendar.DataStructure.Setlists;
using Service.Setlists.Exceptions;

namespace Service.Setlists.Tests;

public class SetlistGuessServiceTests
{
    private readonly ISetlistGuessRepository _repository = Substitute.For<ISetlistGuessRepository>();

    [Fact]
    public async Task Replace_MapsOrderedTypesAndAllowsSameIdAcrossTypes()
    {
        _repository.CatalogItemsExistAsync(Arg.Any<IReadOnlyCollection<SetlistGuessEntryDo>>(), Arg.Any<CancellationToken>())
            .Returns(true);
        _repository.ReplaceAsync(Arg.Any<string>(), Arg.Any<string>(),
                Arg.Any<IReadOnlyList<SetlistGuessEntryDo>>(), Arg.Any<CancellationToken>())
            .Returns((SavedGuess(), true));
        var service = new SetlistGuessService(_repository);
        SetlistGuessEntryBo[] items =
        [
            new(SetlistGuessEntryType.Song, 1),
            new(SetlistGuessEntryType.Variant, 1),
            new(SetlistGuessEntryType.Mashup, 2)
        ];

        var (guess, created) = await service.ReplaceAsync("concert", "user", items, CancellationToken.None);

        Assert.True(created);
        AssertSavedGuess(guess);
        await _repository.Received(1).ReplaceAsync("concert", "user",
            Arg.Is<IReadOnlyList<SetlistGuessEntryDo>>(entries =>
                entries.Count == 3 && entries[0].Position == 0 && entries[0].SongId == 1 &&
                entries[1].Position == 1 && entries[1].SongVariantId == 1 &&
                entries[2].Position == 2 && entries[2].SongMashupId == 2),
            CancellationToken.None);
    }

    [Fact]
    public async Task Get_MapsSavedGuessAndPreservesMissingResult()
    {
        _repository.GetAsync("concert", "user", CancellationToken.None).Returns(SavedGuess());
        var service = new SetlistGuessService(_repository);

        AssertSavedGuess((await service.GetAsync("concert", "user", CancellationToken.None))!);
        Assert.Null(await service.GetAsync("concert", "other", CancellationToken.None));
    }

    [Fact]
    public async Task Get_RejectsInvalidSavedEntry()
    {
        var guess = SavedGuess();
        guess.Entries.Add(new SetlistGuessEntryDo { ConcertId = "concert", UserId = "user", Position = 3 });
        _repository.GetAsync("concert", "user", CancellationToken.None).Returns(guess);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new SetlistGuessService(_repository).GetAsync("concert", "user", CancellationToken.None));
    }

    [Fact]
    public async Task Replace_RejectsEmptyDuplicateInvalidAndUnknownItems()
    {
        var service = new SetlistGuessService(_repository);
        await Assert.ThrowsAsync<InvalidSetlistGuessException>(() => service.ReplaceAsync("c", "u", [], CancellationToken.None));
        await Assert.ThrowsAsync<InvalidSetlistGuessException>(() => service.ReplaceAsync("c", "u",
            [new(SetlistGuessEntryType.Song, 1), new(SetlistGuessEntryType.Song, 1)], CancellationToken.None));
        await Assert.ThrowsAsync<InvalidSetlistGuessException>(() => service.ReplaceAsync("c", "u",
            [new((SetlistGuessEntryType)999, 1)], CancellationToken.None));
        await Assert.ThrowsAsync<InvalidSetlistGuessException>(() => service.ReplaceAsync("c", "u",
            [new(SetlistGuessEntryType.Song, 0)], CancellationToken.None));
        await Assert.ThrowsAsync<InvalidSetlistGuessException>(() => service.ReplaceAsync("c", "u",
            [new(SetlistGuessEntryType.Song, 999)], CancellationToken.None));
        await _repository.DidNotReceive().ReplaceAsync(Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<IReadOnlyList<SetlistGuessEntryDo>>(), Arg.Any<CancellationToken>());
    }

    private static SetlistGuessDo SavedGuess() => new()
    {
        ConcertId = "concert",
        UserId = "user",
        CreatedAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
        UpdatedAt = new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero),
        Entries =
        [
            new SetlistGuessEntryDo { ConcertId = "concert", UserId = "user", Position = 2, SongMashupId = 3 },
            new SetlistGuessEntryDo { ConcertId = "concert", UserId = "user", Position = 0, SongId = 1 },
            new SetlistGuessEntryDo { ConcertId = "concert", UserId = "user", Position = 1, SongVariantId = 2 }
        ]
    };

    private static void AssertSavedGuess(SetlistGuessBo guess)
    {
        Assert.Equal("concert", guess.ConcertId);
        Assert.Equal("user", guess.UserId);
        Assert.Equal(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), guess.CreatedAt);
        Assert.Equal(new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero), guess.UpdatedAt);
        Assert.Equal([new SetlistGuessEntryBo(SetlistGuessEntryType.Song, 1),
            new SetlistGuessEntryBo(SetlistGuessEntryType.Variant, 2),
            new SetlistGuessEntryBo(SetlistGuessEntryType.Mashup, 3)], guess.Entries);
    }
}
