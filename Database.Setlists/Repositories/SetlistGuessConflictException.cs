namespace Database.Setlists.Repositories;

/// <summary>Raised when a guess cannot be modified or scored consistently.</summary>
public class SetlistGuessConflictException(string message) : Exception(message);
