using Amazon.CognitoIdentityProvider;
using Amazon.CognitoIdentityProvider.Model;

namespace Service.Users;

/// <summary>
/// Looks up user IDs in a Cognito user pool.
/// </summary>
/// <param name="cognito">Cognito client.</param>
/// <param name="userPoolId">User pool containing the users.</param>
public sealed class CognitoUserDirectory(IAmazonCognitoIdentityProvider cognito, string userPoolId) : IUserDirectory
{
    /// <inheritdoc />
    public async Task<bool> UserExistsAsync(string userId, CancellationToken cancellationToken = default)
    {
        var escapedId = userId.Replace("\\", @"\\").Replace("\"", "\\\"");
        var request = new ListUsersRequest
        {
            UserPoolId = userPoolId,
            Filter = $"sub = \"{escapedId}\""
        };

        do
        {
            var response = await cognito.ListUsersAsync(request, cancellationToken);
            if (response.Users?.Any(user => user.Attributes?.Any(attribute =>
                    attribute.Name == "sub" && attribute.Value == userId) == true) == true)
            {
                return true;
            }

            request.PaginationToken = response.PaginationToken;
        } while (!string.IsNullOrEmpty(request.PaginationToken));

        return false;
    }
}
