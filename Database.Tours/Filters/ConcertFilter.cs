using Common.Database.Filter;
using Database.Tours.DataObjects;
using Microsoft.EntityFrameworkCore;

namespace Database.Tours.Filters;

/// <summary>
/// Filter for concerts
/// </summary>
public class ConcertFilter : IQueryFilter<ConcertDo>
{
    /// <summary>
    /// Search for exact tour ID
    /// </summary>
    public string? TourId { get; set; }
    
    /// <summary>
    /// Search for exact tour leg ID. Should be used together with TourId.
    /// </summary>
    public string? TourLegId { get; set; }
    
    /// <summary>
    /// Search for country (in any country-related field)
    /// </summary>
    public string? Country { get; set; }
    
    /// <summary>
    /// Search for exact country code
    /// </summary>
    public string? CountryCode { get; set; }

    /// <summary>
    /// Search for city name
    /// </summary>
    public string? City { get; set; }

    /// <summary>
    /// Search for venue name (including previous names)
    /// </summary>
    public string? Venue { get; set; }

    /// <summary>
    /// Search in the custom title of concerts
    /// </summary>
    public string? CustomTitle { get; set; }
    
    /// <summary>
    /// Filter for concert before a specific date. If null, no filter is applied
    /// </summary>
    public DateTimeOffset? Before { get; set; }
    
    /// <summary>
    /// Filter for concert after a specific date. If null, no filter is applied
    /// </summary>
    public DateTimeOffset? After { get; set; }

    /// <summary>
    /// Filter for concerts with any of the specified statuses. If null, no filter is applied.
    /// </summary>
    public List<ConcertDo.ConcertStatus>? StatusIn { get; set; } = null;
    
    public IQueryable<ConcertDo> ApplyTo(IQueryable<ConcertDo> query)
    {
        // filter for status
        if (StatusIn is not null && StatusIn.Count > 0)
        {
            query = query.Where(c => StatusIn.Contains(c.Status));
        }
        
        // filter for tour
        if (!string.IsNullOrEmpty(TourId))
        {
            query = query.Where(c => c.TourId == TourId);
        }
        if (!string.IsNullOrEmpty(TourLegId))
        {
            query = query.Where(c => c.TourLegId == TourLegId);
        }
        
        // filter for date range
        if (Before.HasValue)
        {
            query = query.Where(c => c.PostedStartTime <= Before.Value);
        }
        if (After.HasValue)
        {
            query = query.Where(c => c.PostedStartTime >= After.Value);
        }
        
        // Filter for country (in any country-related field)
        if (!string.IsNullOrEmpty(Country))
        {
            query = query.Where(c => 
                EF.Functions.Like(c.Venue.Country.Name, $"%{Country}%")
                || EF.Functions.Like(c.Venue.Country.NativeName, $"%{Country}%")
                || EF.Functions.Like(c.Venue.CountryCode, $"%{Country}%")
                );
        }
        
        // filter for exact country code
        if (!string.IsNullOrEmpty(CountryCode))
        {
            query = query.Where(c => c.Venue.CountryCode == CountryCode);
        }
        
        // filter for city name
        if (!string.IsNullOrEmpty(City))
        {
            query = query.Where(c => 
                EF.Functions.Like(c.Venue.City.Name, $"%{City}%")
                || EF.Functions.Like(c.Venue.City.NativeName, $"%{City}%")
                );
        }
        
        // filter for venue name
        if (!string.IsNullOrEmpty(Venue))
        {
            query = query.Where(c => 
                EF.Functions.Like(c.Venue.CurrentName, $"%{Venue}%")
                || c.Venue.PreviousNames.Any(vn => EF.Functions.Like(vn.Name, $"%{Venue}%"))
                );
        }
        
        // filter for custom title
        if (!string.IsNullOrEmpty(CustomTitle))
        {
            query = query.Where(c => EF.Functions.Like(c.CustomTitle, $"%{CustomTitle}%"));
        }
        
        return query;
    }
}