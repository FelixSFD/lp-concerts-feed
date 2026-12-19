using Common.Database;
using Common.Database.DataObjects;
using Common.Database.Repositories;
using Database.Setlists.Repositories;
using Database.Users.DataObjects;
using Database.Users.Filters;
using Database.Users.Repositories;
using LPCalendar.DataStructure;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Service.Users.Exceptions;

namespace Service.Users.Tests;

public class UserServiceTest
{
    private readonly IUserRepository _userRepository;
    private readonly IUserDirectory _userDirectory;
    private readonly UserService _service;

    public UserServiceTest()
    {
        _userRepository = Substitute.For<IUserRepository>();
        var albumRepository = Substitute.For<IAlbumRepository>();
        _userDirectory = Substitute.For<IUserDirectory>();
        var logger = Substitute.For<ILogger<UserService>>();
        _service = new UserService(_userRepository, albumRepository, _userDirectory, logger);
    }

    [Fact]
    public async Task UpdateUserAsync_ExistingProfile_DoesNotCheckCognito()
    {
        var user = new UserDo { Id = "1234", Username = "old" };
        _userRepository.GetByPrimaryKeyAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);

        await _service.UpdateUserAsync(user.Id, "new", "DEU");

        Assert.Equal("new", user.Username);
        Assert.Equal("DEU", user.OriginCountryCode);
        _userRepository.Received(1).Update(user);
        await _userRepository.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _userDirectory.DidNotReceive().UserExistsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateUserAsync_MissingProfile_ExistingCognitoUser_CreatesProfile()
    {
        using var cts = new CancellationTokenSource();
        UserDo? savedUser = null;
        _userRepository.When(r => r.Add(Arg.Any<UserDo>())).Do(call => savedUser = call.Arg<UserDo>());
        _userRepository.GetByPrimaryKeyAsync("1234", cts.Token).Returns(_ => savedUser);
        _userDirectory.UserExistsAsync("1234", cts.Token).Returns(true);

        await _service.UpdateUserAsync("1234", "new", "DEU", cts.Token);

        Assert.NotNull(savedUser);
        Assert.Equal("1234", savedUser.Id);
        Assert.Equal("new", savedUser.Username);
        Assert.Equal("DEU", savedUser.OriginCountryCode);
        await _userDirectory.Received(1).UserExistsAsync("1234", cts.Token);
        await _userRepository.Received(1).SaveChangesAsync(cts.Token);
    }

    [Fact]
    public async Task UpdateUserAsync_MissingCognitoUser_DoesNotCreateProfile()
    {
        _userDirectory.UserExistsAsync("missing", Arg.Any<CancellationToken>()).Returns(false);

        await Assert.ThrowsAsync<UserNotFoundException>(() => _service.UpdateUserAsync("missing", "new", null));

        _userRepository.DidNotReceive().Add(Arg.Any<UserDo>());
        await _userRepository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateUserAsync_CognitoFailure_PropagatesWithoutCreatingProfile()
    {
        var error = new InvalidOperationException("Cognito unavailable");
        _userDirectory.UserExistsAsync("1234", Arg.Any<CancellationToken>()).ThrowsAsync(error);

        var result = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.UpdateUserAsync("1234", "new", null));

        Assert.Same(error, result);
        _userRepository.DidNotReceive().Add(Arg.Any<UserDo>());
        await _userRepository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateUserAsync_CognitoCancellation_PropagatesWithoutCreatingProfile()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        _userDirectory.UserExistsAsync("1234", cts.Token).ThrowsAsync(new OperationCanceledException(cts.Token));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _service.UpdateUserAsync("1234", "new", null, cts.Token));

        _userRepository.DidNotReceive().Add(Arg.Any<UserDo>());
        await _userRepository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("FelixSFD", "1234")]
    [InlineData("test_user", "6352342")]
    public async Task CreateUserAsync_NoId(string mockUsername, string mockId)
    {
        // setup mocks
        UserDo? savedUser = null;
        _userRepository.When(r => r.Add(Arg.Is<UserDo>(u => u.Username == mockUsername)))
            .Do(cb =>
            {
                savedUser = cb.Arg<UserDo>();
                savedUser.Id = mockId;
            });
        _userRepository
            .GetByPrimaryKeyAsync(Arg.Is(mockId))
            .Returns(_ => Task.FromResult(savedUser));

        // run the test
        await _service.CreateUserAsync(mockUsername, null);

        // check result
        Assert.NotNull(savedUser);
        Assert.Equal(mockUsername, savedUser.Username);
        Assert.Equal(mockId, savedUser.Id);

        await _userRepository
            .Received(1)
            .SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("FelixSFD", "1234")]
    [InlineData("test_user", "6352342")]
    public async Task CreateUserAsync_PredefinedId(string mockUsername, string mockId)
    {
        // setup mocks
        UserDo? savedUser = null;
        _userRepository.When(r => r.Add(Arg.Is<UserDo>(u => u.Username == mockUsername)))
            .Do(cb => { savedUser = cb.Arg<UserDo>(); });
        _userRepository
            .GetByPrimaryKeyAsync(Arg.Is(mockId))
            .Returns(_ => Task.FromResult(savedUser));

        // run the test
        await _service.CreateUserAsync(mockUsername, null, mockId);

        // check result
        Assert.NotNull(savedUser);
        Assert.Equal(mockUsername, savedUser.Username);
        Assert.Equal(mockId, savedUser.Id);

        await _userRepository
            .Received(1)
            .SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetUserByIdAsync_ExistingUser()
    {
        var mockUser = new UserDo
        {
            Id = Guid.NewGuid().ToString(),
            Username = "FelixSFD",
        };
        
        _userRepository
            .GetByPrimaryKeyAsync(Arg.Is(mockUser.Id), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult<UserDo?>(mockUser));
        
        var result = await _service.GetUserById(mockUser.Id);

        Assert.NotNull(result);
        Assert.Equal(mockUser.Id, result.Id);
        Assert.Equal(mockUser.Username, result.Username);
    }

    [Fact]
    public async Task GetUsersPaginatedAsync()
    {
        var mockUser1 = new UserDo
        {
            Id = Guid.NewGuid().ToString(),
            Username = "FelixSFD",
        };
        
        var mockUsers = new List<UserDo> { mockUser1 };
        var mockResult = new PaginatedQueryResult<UserDo>
        {
            Results = mockUsers.ToAsyncEnumerable(),
            TotalCount = mockUsers.Count,
        };
        
        // setup mocks
        _userRepository
            .FindPaginatedAsync(Arg.Is<UserFilter>(f => f.Username == "Felix"), Arg.Any<IEnumerable<SortDescriptor>>(), Arg.Any<IPaginationParams?>(), Arg.Is(false), Arg.Any<CancellationToken>())
            .Returns(mockResult);
        
        // call the service
        var filter =  new GetUsersFilterDto
        {
            Username = "Felix"
        };
        var result = await _service.GetUsersPaginatedAsync(filter);

        Assert.NotNull(result);
        Assert.Equal(mockResult.TotalCount, result.TotalResults);
        Assert.Equal(mockUsers.Count, await result.Results.CountAsync());
    }
}