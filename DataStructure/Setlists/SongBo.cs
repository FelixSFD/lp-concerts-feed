using System.Text.Json.Serialization;

namespace LPCalendar.DataStructure.Setlists;

/// <summary>
/// Information about a song
/// </summary>
public class SongBo
{
    /// <summary>
    /// ID of the song
    /// </summary>
    [JsonPropertyName("id")]
    public uint Id { get; set; }
    
    /// <summary>
    /// Title of the song
    /// </summary>
    [JsonPropertyName("title")]
    public string? Title { get; set; }
    
    /// <summary>
    /// Acronym of the song. Automatically generated from the title for now. Might not be unique.
    /// </summary>
    [JsonPropertyName("acronym")]
    public string? Acronym => Title is not null ? string.Concat(Title.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(word => word[0])).ToUpperInvariant() : null;
    
    /// <summary>
    /// Album that contains this song
    /// </summary>
    [JsonPropertyName("album")]
    public AlbumBo? Album { get; set; }
    
    /// <summary>
    /// ISRC of the song
    /// </summary>
    [JsonPropertyName("isrc")]
    public string? Isrc { get; set; }
    
    /// <summary>
    /// Unique ID for the Song on Apple Music
    /// </summary>
    [JsonPropertyName("appleMusicId")]
    public string? AppleMusicId { get; set; }
    
    /// <summary>
    /// Link to the wiki page on Linkinpedia
    /// </summary>
    [JsonPropertyName("linkinpediaUrl")]
    public string? LinkinpediaUrl { get; set; }
}