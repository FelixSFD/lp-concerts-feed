using Common.Utils.Exceptions;
using Database.Setlists;
using Database.Setlists.Repositories;
using Database.Setlists.DataObjects;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MySql.Data.MySqlClient;
using Service.Setlists.Exceptions;
using Service.Setlists.Importer.Exceptions;
using TimeZoneNotFoundException = Service.TimeZones.Exceptions.TimeZoneNotFoundException;

namespace Server.Api.ExceptionHandling;

/// <summary>
/// Handles unhandled exceptions globally to get the <see cref="ProblemDetails"/> object.
/// </summary>
/// <param name="logger"></param>
/// <param name="problemDetailsService"></param>
public sealed class GlobalExceptionHandler(
    ILogger<GlobalExceptionHandler> logger,
    IProblemDetailsService problemDetailsService) : IExceptionHandler
{
    /// <inheritdoc />
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        logger.LogError(exception, "Unhandled exception occured. TraceId: {TraceId}",
            httpContext.TraceIdentifier);

        var (statusCode, title) = MapException(exception);

        httpContext.Response.StatusCode = statusCode;
        httpContext.Response.ContentType = "application/problem+json";

        var problemDetails = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Type = GetProblemType(statusCode),
            Instance = httpContext.Request.Path,
            Detail = GetSafeErrorMessage(exception, httpContext),
            Extensions =
            {
                ["traceId"] = httpContext.TraceIdentifier,
                ["timestamp"] = DateTime.UtcNow
            }
        };

        var success = await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problemDetails,
        });

        if (!success)
        {
            logger.LogWarning("Failed to process problem details. TraceID: {traceId}", httpContext.TraceIdentifier);
        }

        return success;
    }

    // Map the exceptions to HTTP responses
    private static (int StatusCode, string Title) MapException(Exception exception) => exception switch
    {
        ArgumentNullException => (StatusCodes.Status400BadRequest, "Invalid argument provided"),
        ArgumentException => (StatusCodes.Status400BadRequest, "Invalid argument provided"),
        BadRequestException => (StatusCodes.Status400BadRequest, "Invalid argument provided"),
        InvalidMashupException => (StatusCodes.Status400BadRequest, "Invalid argument provided"),
        InvalidEntryOrderException => (StatusCodes.Status400BadRequest, "Invalid argument provided"),
        InvalidSetlistGuessException => (StatusCodes.Status400BadRequest, "Invalid setlist guess"),
        InvalidWikiContentException => (StatusCodes.Status400BadRequest, "Invalid argument provided"),
        LinkinpediaImportServiceException => (StatusCodes.Status400BadRequest, "Invalid argument provided"),

        GuessConcertNotFoundException => (StatusCodes.Status404NotFound, "Resource not found"),
        EvaluationSetlistNotFoundException => (StatusCodes.Status404NotFound, "Resource not found"),
        NotFoundExceptionBase => (StatusCodes.Status404NotFound, "Resource not found"),
        SetlistNotFoundException => (StatusCodes.Status404NotFound, "Resource not found"),
        SetlistGuessNotFoundException => (StatusCodes.Status404NotFound, "Resource not found"),
        SongNotFoundException => (StatusCodes.Status404NotFound, "Resource not found"),
        SongVariantNotFoundException => (StatusCodes.Status404NotFound, "Resource not found"),
        SongMashupNotFoundException => (StatusCodes.Status404NotFound, "Resource not found"),
        AlbumNotFoundException => (StatusCodes.Status404NotFound, "Resource not found"),
        SetlistEntryNotFoundException => (StatusCodes.Status404NotFound, "Resource not found"),
        SetlistActNotFoundException => (StatusCodes.Status404NotFound, "Resource not found"),
        Service.Setlists.Exceptions.ConcertNotFoundException => (StatusCodes.Status404NotFound, "Resource not found"),
        TimeZoneNotFoundException => (StatusCodes.Status404NotFound, "Resource not found"),

        GuessingClosedException => (StatusCodes.Status409Conflict, "Guessing is closed"),
        SetlistGuessConflictException => (StatusCodes.Status409Conflict, "Setlist guess conflict"),
        EvaluationSetlistInUseException => (StatusCodes.Status409Conflict, "Evaluation setlist is in use"),
        DbUpdateConcurrencyException concurrency when concurrency.Entries.Any(e => e.Entity is SetlistDo)
            => (StatusCodes.Status409Conflict, "Setlist changed concurrently"),
        DbUpdateException { InnerException: MySqlException mysql } when IsGuessReferenceConflict(mysql)
            => (StatusCodes.Status409Conflict, "Resource is referenced by a setlist guess or designation"),
        MySqlException mysql when IsGuessReferenceConflict(mysql)
            => (StatusCodes.Status409Conflict, "Resource is referenced by a setlist guess or designation"),
        // AppException appException => ((int)appException.StatusCode, "Application Error"),

        _ => (StatusCodes.Status500InternalServerError, "Internal Server Error")
    };

    private static bool IsGuessReferenceConflict(MySqlException exception) =>
        (exception.Number is 1451 or 1452 &&
         (exception.Message.Contains("FK_SetlistGuessEntry_", StringComparison.Ordinal) ||
          exception.Message.Contains("FK_SetlistGuess_Concert_ConcertId", StringComparison.Ordinal))) ||
        (exception.Number == 1062 &&
         exception.Message.Contains("IX_Setlist_EvaluationConcertId", StringComparison.Ordinal));


    // Function to map the HTTP Status codes to the Problem Type URL
    private static string GetProblemType(int statusCode) => statusCode switch
    {
        400 => "https://tools.ietf.org/html/rfc9110#section-15.5.1",
        404 => "https://tools.ietf.org/html/rfc9110#section-15.5.5",
        409 => "https://tools.ietf.org/html/rfc9110#section-15.5.10",
        _ => "https://tools.ietf.org/html/rfc9110#section-15.6.1"
    };

    // Function to get safe error message in production and explicit error message in development
    private static string? GetSafeErrorMessage(Exception exception, HttpContext context)
    {
        //only expose details in development
        var env = context.RequestServices.GetRequiredService<IHostEnvironment>();
        if (env.IsDevelopment())
        {
            return exception.Message;
        }

        //In production, only expose message from custom safe exceptions
        return exception is NotFoundExceptionBase
            or SetlistNotFoundException
            or SetlistGuessNotFoundException
            or EvaluationSetlistNotFoundException
            or SongNotFoundException
            or SongVariantNotFoundException
            or SongMashupNotFoundException
            or AlbumNotFoundException
            or SetlistEntryNotFoundException
            or SetlistActNotFoundException
            or Service.Setlists.Exceptions.ConcertNotFoundException
            or GuessConcertNotFoundException
            or GuessingClosedException
            or SetlistGuessConflictException
            or EvaluationSetlistInUseException
            or InvalidMashupException
            or InvalidEntryOrderException
            or InvalidSetlistGuessException
            or InvalidWikiContentException
            or LinkinpediaImportServiceException
            or TimeZoneNotFoundException
            or BadRequestException
            ? exception.Message
            : null;
    }
}