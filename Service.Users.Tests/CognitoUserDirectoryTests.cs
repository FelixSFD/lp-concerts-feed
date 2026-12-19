using Amazon.CognitoIdentityProvider;
using Amazon.CognitoIdentityProvider.Model;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Service.Users.Tests;

public class CognitoUserDirectoryTests
{
    private readonly IAmazonCognitoIdentityProvider _cognito = Substitute.For<IAmazonCognitoIdentityProvider>();

    [Fact]
    public async Task UserExistsAsync_FollowsPaginationAndRequiresExactSub()
    {
        using var cts = new CancellationTokenSource();
        var requests = new List<(string Pool, string Filter, string? Token)>();
        _cognito.ListUsersAsync(Arg.Any<ListUsersRequest>(), cts.Token).Returns(call =>
        {
            var request = call.Arg<ListUsersRequest>();
            requests.Add((request.UserPoolId, request.Filter, request.PaginationToken));
            return request.PaginationToken == null
                ? new ListUsersResponse
                {
                    Users = [new UserType { Attributes = [new AttributeType { Name = "sub", Value = "other" }] }],
                    PaginationToken = "next"
                }
                : new ListUsersResponse
                {
                    Users = [new UserType { Attributes = [new AttributeType { Name = "sub", Value = "target" }] }]
                };
        });
        var directory = new CognitoUserDirectory(_cognito, "pool");

        Assert.True(await directory.UserExistsAsync("target", cts.Token));
        Assert.Equal(2, requests.Count);
        Assert.Equal(("pool", "sub = \"target\"", (string?)null), requests[0]);
        Assert.Equal(("pool", "sub = \"target\"", "next"), requests[1]);
        await _cognito.Received(2).ListUsersAsync(Arg.Any<ListUsersRequest>(), cts.Token);
    }

    [Fact]
    public async Task UserExistsAsync_NoExactMatch_ReturnsFalseAndEscapesFilter()
    {
        string? filter = null;
        _cognito.ListUsersAsync(Arg.Any<ListUsersRequest>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            filter = call.Arg<ListUsersRequest>().Filter;
            return new ListUsersResponse
            {
                Users = [new UserType { Attributes = [new AttributeType { Name = "sub", Value = "other" }] }]
            };
        });
        var directory = new CognitoUserDirectory(_cognito, "pool");

        Assert.False(await directory.UserExistsAsync("a\\b\"c"));
        Assert.Equal("sub = \"a\\\\b\\\"c\"", filter);
    }

    [Fact]
    public async Task UserExistsAsync_ProviderFailure_Propagates()
    {
        var error = new InvalidOperationException("Cognito unavailable");
        _cognito.ListUsersAsync(Arg.Any<ListUsersRequest>(), Arg.Any<CancellationToken>()).ThrowsAsync(error);
        var directory = new CognitoUserDirectory(_cognito, "pool");

        var result = await Assert.ThrowsAsync<InvalidOperationException>(() => directory.UserExistsAsync("target"));

        Assert.Same(error, result);
    }

    [Fact]
    public async Task UserExistsAsync_Cancellation_Propagates()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        _cognito.ListUsersAsync(Arg.Any<ListUsersRequest>(), cts.Token)
            .ThrowsAsync(new OperationCanceledException(cts.Token));
        var directory = new CognitoUserDirectory(_cognito, "pool");

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => directory.UserExistsAsync("target", cts.Token));
    }
}
