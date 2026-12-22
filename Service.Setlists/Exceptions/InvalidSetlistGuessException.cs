namespace Service.Setlists.Exceptions;

/// <summary>Raised when a submitted guess has invalid entries.</summary>
public class InvalidSetlistGuessException(string message) : SetlistServiceException(message);
