namespace Service.Setlists.Data;

/// <summary>
/// Parameters for the <see cref="ConcertId"/> job.
/// </summary>
/// <param name="TriggeredByUserId">ID of the concert for which the result is calculated</param>
/// <param name="TriggeredByUsername">ID of the user who triggered the job</param>
/// <param name="TriggeredByUsername">Username of the user who triggered the job</param>
public record CalculateSetlistGameResultJobParams(string ConcertId, string TriggeredByUserId, string TriggeredByUsername);