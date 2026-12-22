namespace Database.Setlists.Repositories;

/// <summary>Raised when a concert no longer accepts guesses.</summary>
public class GuessingClosedException() : Exception("Guessing is only allowed while the concert is planned.");
