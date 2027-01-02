using Database.Users.DataObjects;
using Database.Users.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Database.Users.Tests.Repositories;

/// <summary>MySQL integration tests for push-to-start tokens.</summary>
public class SqlLiveActivityStartTokenRepositoryTests : UsersDbIntegrationTestsBase
{
    /// <summary>Tokens are stored as the primary key and compared exactly.</summary>
    [Fact]
    public async Task GetByPrimaryKey_MatchesTokenExactly()
    {
        var repository = new SqlLiveActivityStartTokenRepository(DbContext);
        repository.Add(new LiveActivityStartTokenDo { Token = "abc", UserId = "owner" });
        repository.Add(new LiveActivityStartTokenDo { Token = "ABC" });
        await repository.SaveChangesAsync();
        DbContext.ChangeTracker.Clear();

        var found = await repository.GetByPrimaryKeyAsync("abc");

        Assert.NotNull(found);
        Assert.Equal("owner", found.UserId);
        Assert.NotEqual(default, found.CreatedAt);
        Assert.Null(await repository.GetByPrimaryKeyAsync("abc "));
        Assert.Equal(2, await DbContext.LiveActivityStartTokens.CountAsync());
    }
}
