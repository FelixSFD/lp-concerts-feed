using Microsoft.Extensions.Logging;

namespace Service.Setlists;

internal static partial class Log
{
    [LoggerMessage(EventId = 12000, Level = LogLevel.Debug, Message = "Read setlist guess for concert {concertId}; Found: {found}")]
    public static partial void SetlistGuessRead(ILogger logger, string concertId, bool found);

    [LoggerMessage(EventId = 12001, Level = LogLevel.Debug, Message = "Saved setlist guess for concert {concertId}; Entries: {entryCount}; Created: {created}")]
    public static partial void SetlistGuessSaved(ILogger logger, string concertId, int entryCount, bool created);

    [LoggerMessage(EventId = 12002, Level = LogLevel.Debug, Message = "Rejected setlist guess for concert {concertId}; Reason: {reason}")]
    public static partial void SetlistGuessRejected(ILogger logger, string concertId, string reason);

    [LoggerMessage(EventId = 12003, Level = LogLevel.Debug, Message = "Deleted setlist guess for concert {concertId}; Found: {deleted}")]
    public static partial void SetlistGuessDeleted(ILogger logger, string concertId, bool deleted);

    [LoggerMessage(EventId = 12004, Level = LogLevel.Debug, Message = "Read evaluation setlist for concert {concertId}; Setlist: {setlistId}")]
    public static partial void EvaluationSetlistRead(ILogger logger, string concertId, uint? setlistId);

    [LoggerMessage(EventId = 12005, Level = LogLevel.Information, Message = "Set evaluation setlist {setlistId} for concert {concertId}; Updated: {updated}")]
    public static partial void EvaluationSetlistSet(ILogger logger, string concertId, uint setlistId, bool updated);

    [LoggerMessage(EventId = 12006, Level = LogLevel.Information, Message = "Cleared evaluation setlist for concert {concertId}; Found: {deleted}")]
    public static partial void EvaluationSetlistCleared(ILogger logger, string concertId, bool deleted);

    [LoggerMessage(EventId = 12007, Level = LogLevel.Debug, Message = "Scored setlist guess for concert {concertId}; Guessed entries: {guessCount}; Actual entries: {actualCount}; Total points: {totalPoints}")]
    public static partial void SetlistGuessScored(ILogger logger, string concertId, int guessCount, int actualCount, int totalPoints);
    
    [LoggerMessage(EventId = 90014, Level = LogLevel.Information,
        Message = "Started calculation of setlist game result for concert '{concertId}' triggered by user '{triggeredByUsername}' (ID: {triggeredByUserId}).")]
    public static partial void CalculateSetlistGameResultJobStarted(ILogger logger, string concertId, string triggeredByUserId, string triggeredByUsername);
    
    [LoggerMessage(EventId = 90015, Level = LogLevel.Information,
        Message = "Completed calculation of setlist game result for concert '{concertId}'. Number of results: {resultCount}; Highscore: {highscore} points; Winner user ID: {winnerUserId}.")]
    public static partial void CalculateSetlistGameResultJobCompleted(ILogger logger, string concertId, int resultCount, int highscore, string? winnerUserId = null);
    
    [LoggerMessage(EventId = 90016, Level = LogLevel.Information,
        Message = "There are already existing results for concert '{concertId}'. The results will be overwritten. No new notifications will be sent.")]
    public static partial void CalculateSetlistGameResultJobResultsAlreadyExist(ILogger logger, string concertId);
}
