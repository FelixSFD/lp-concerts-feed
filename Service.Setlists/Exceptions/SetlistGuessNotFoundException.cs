namespace Service.Setlists.Exceptions;

/// <summary>Raised when a user has not submitted a guess for a concert.</summary>
public class SetlistGuessNotFoundException(string concertId)
    : SetlistServiceException($"No setlist guess has been submitted for concert '{concertId}'.")
{
    /// <summary>The concert whose guess was not found.</summary>
    public string ConcertId { get; } = concertId;
}