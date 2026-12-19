namespace Service.Users;

/// <summary>
/// Checks whether a user exists in the identity provider.
/// </summary>
public interface IUserDirectory
{
    /// <summary>
    /// Checks for a user with the exact identity-provider subject ID.
    /// </summary>
    Task<bool> UserExistsAsync(string userId, CancellationToken cancellationToken = default);
}
