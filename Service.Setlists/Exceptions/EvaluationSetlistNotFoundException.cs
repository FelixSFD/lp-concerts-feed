namespace Service.Setlists.Exceptions;

/// <summary>Raised when a concert has no designated evaluation setlist.</summary>
public class EvaluationSetlistNotFoundException(string concertId)
    : SetlistServiceException($"No evaluation setlist has been designated for concert '{concertId}'.")
{
    /// <summary>The concert whose evaluation setlist was not found.</summary>
    public string ConcertId { get; } = concertId;
}