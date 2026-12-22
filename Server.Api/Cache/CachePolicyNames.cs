namespace Server.Api.Cache;

/// <summary>
/// Contains the names of the cache policies used in the API
/// </summary>
public static class CachePolicyNames
{
    public const string Default = Short;
    public const string Short = "Short";
    public const string Medium = "Medium";
    public const string Long = "Long";
    public const string VeryLong = "VeryLong";
    public const string BasicallyForever = "BasicallyForever";
    
    public const string UserStatsDynamic = "UserStatsDynamic";
    
    /// <summary>
    /// Cache policy for the results of the setlist guessing game for a concert
    /// </summary>
    public const string SetlistGameResultForConcertDynamic = "SetlistGameResultForConcertDynamic";
}