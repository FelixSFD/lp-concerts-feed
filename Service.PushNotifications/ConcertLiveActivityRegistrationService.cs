using System.Security.Cryptography;
using Common.Database.DataObjects;
using Database.Tours.DataObjects;
using Database.Tours.Repositories;

namespace Service.PushNotifications;

/// <summary>Registers anonymous ActivityKit update tokens without using ordinary device registrations.</summary>
public sealed class ConcertLiveActivityRegistrationService(
    IConcertLiveActivityRegistrationRepository registrations, IConcertRepository concerts, TimeProvider timeProvider)
{
    /// <summary>
    /// Creates or updates a registration. The client must generate and retain a random UUID and
    /// a cryptographically random 32-byte secret encoded as 64 hexadecimal characters.
    /// The secret is required for subsequent updates and deletion.
    /// </summary>
    public async Task RegisterAsync(string id, string secret, string concertId, string token, bool sandbox,
        CancellationToken cancellationToken = default)
    {
        var (normalizedId, secretHash) = ValidateCredentials(id, secret);
        if (string.IsNullOrWhiteSpace(concertId) || concertId.Length > DataConstants.ConcertIdLength)
            throw new ArgumentException("Invalid concert ID.", nameof(concertId));
        if (string.IsNullOrEmpty(token) || token.Length > 512 || token.Length % 2 != 0 || !token.All(Uri.IsHexDigit))
            throw new ArgumentException("Invalid ActivityKit token.", nameof(token));
        token = token.ToUpperInvariant();

        var registration = await registrations.FindAsync(normalizedId, cancellationToken);
        if (registration is not null)
        {
            Authorize(registration, secretHash);
            if (!string.Equals(registration.ConcertId, concertId, StringComparison.Ordinal))
                throw new InvalidOperationException("A registration cannot be moved to another concert.");
            if (registration.ExpiresAt <= timeProvider.GetUtcNow())
                throw new InvalidOperationException("The activity registration has expired.");

            if (registration.Token != token || registration.Sandbox != sandbox)
            {
                registration.Token = token;
                registration.Sandbox = sandbox;
                registration.LastDeliveredRevision = 0;
                registration.NextAttemptAt = null;
                registration.FailedAttempts = 0;
                registration.Version = checked(registration.Version + 1);
                await registrations.SaveChangesAsync(cancellationToken);
            }
            return;
        }

        var concert = await concerts.GetByPrimaryKeyWithoutReferencesAsync(concertId, cancellationToken);
        if (concert is null || concert.DeletedAt is not null)
            throw new ArgumentException("Concert not found.", nameof(concertId));
        var now = timeProvider.GetUtcNow();
        registrations.Add(new ConcertLiveActivityRegistrationDo
        {
            Id = normalizedId, ConcertId = concertId, Token = token, Sandbox = sandbox, SecretHash = secretHash,
            CreatedAt = now, ExpiresAt = now.AddHours(8), Version = 1
        });
        await registrations.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Removes a registration after validating its client-held secret.</summary>
    public async Task UnregisterAsync(string id, string secret, string concertId, CancellationToken cancellationToken = default)
    {
        var (normalizedId, secretHash) = ValidateCredentials(id, secret);
        var registration = await registrations.FindAsync(normalizedId, cancellationToken);
        if (registration is null)
            return;
        Authorize(registration, secretHash);
        if (!string.Equals(registration.ConcertId, concertId, StringComparison.Ordinal))
            throw new UnauthorizedAccessException("Invalid activity registration credentials.");
        registrations.Remove(registration);
        await registrations.SaveChangesAsync(cancellationToken);
    }

    private static (string Id, byte[] Hash) ValidateCredentials(string id, string secret)
    {
        if (!Guid.TryParseExact(id, "D", out var parsed) || parsed == Guid.Empty)
            throw new ArgumentException("Invalid activity registration ID.", nameof(id));
        if (secret is not { Length: 64 } || !secret.All(Uri.IsHexDigit))
            throw new ArgumentException("The registration secret must be 32 random bytes encoded as hexadecimal.", nameof(secret));
        return (parsed.ToString("D"), SHA256.HashData(Convert.FromHexString(secret)));
    }

    private static void Authorize(ConcertLiveActivityRegistrationDo registration, byte[] secretHash)
    {
        if (!CryptographicOperations.FixedTimeEquals(registration.SecretHash, secretHash))
            throw new UnauthorizedAccessException("Invalid activity registration credentials.");
    }
}


