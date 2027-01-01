namespace Service.Setlists.Data;

/// <summary>
/// Parameters for the <see cref="SetlistGameSendResultNotificationsJob"/> job.
/// </summary>
/// <param name="ConcertId">ID of the concert for which the result was calculated</param>
public record SendSetlistGameResultJobParams(string ConcertId);