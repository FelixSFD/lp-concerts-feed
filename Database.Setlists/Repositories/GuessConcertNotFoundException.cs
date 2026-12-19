namespace Database.Setlists.Repositories;

/// <summary>Raised when a concert does not exist or is deleted.</summary>
public class GuessConcertNotFoundException(string concertId) : Exception($"Concert '{concertId}' was not found.");
