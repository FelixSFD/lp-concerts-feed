namespace Database.Setlists;

/// <summary>Raised when a designated evaluation setlist is deleted or moved.</summary>
public class EvaluationSetlistInUseException()
    : Exception("The evaluation setlist must be cleared or changed before it can be deleted or moved.");
