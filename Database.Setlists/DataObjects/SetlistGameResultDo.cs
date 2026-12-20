using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Common.Database.DataObjects;
using Microsoft.EntityFrameworkCore;

namespace Database.Setlists.DataObjects;

/// <summary>
/// Result of the setlist game for a specific user and concert. This contains the overall score and the detailed scores for each rule that was applied to the guess.
/// </summary>
[Table("SetlistGameResult")]
[Index(nameof(UserId))]
[Index(nameof(ConcertId))]
public class SetlistGameResultDo : BaseDo, ITimestampedDataObject, IDeletableDataObject
{
    /// <summary>
    /// The unique identifier of the result
    /// </summary>
    [Key]
    [MaxLength(DataConstants.SetlistGameResultIdLength)]
    [Column("Id")]
    public required string Id { get; set; }
    
    /// <summary>
    /// The user who submitted the guess
    /// </summary>
    [MaxLength(DataConstants.UserIdLength)]
    [Column("UserId")]
    public required string UserId { get; set; }
    
    /// <summary>
    /// The concert for which the guess was submitted
    /// </summary>
    [MaxLength(DataConstants.ConcertIdLength)]
    [Column("ConcertId")]
    public required string ConcertId { get; set; }
    
    /// <summary>
    /// The detailed scores for the result, one per rule that was applied to the guess
    /// </summary>
    public virtual ICollection<SetlistGameResultDetailDo> Details { get; set; } = new List<SetlistGameResultDetailDo>();
    
    [NotMapped]
    public int TotalScore => Details.Sum(d => d.Score);
    
    /// <summary>When the result was created</summary>
    [Column("CreatedAt")]
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>When the result was last updated</summary>
    [Column("UpdatedAt")]
    public DateTimeOffset? UpdatedAt { get; set; }

    /// <summary>When the result was deleted</summary>
    [Column("DeletedAt")]
    public DateTimeOffset? DeletedAt { get; set; }
}

[Table("SetlistGameResultDetail")]
[PrimaryKey(nameof(ResultId), nameof(RuleId))]
public class SetlistGameResultDetailDo : BaseDo, ITimestampedDataObject
{
    [MaxLength(DataConstants.SetlistGameResultIdLength)]
    [Column("ResultId")]
    public required string ResultId { get; set; }
    
    /// <summary>
    /// ID of the rule that was used to calculate this result
    /// </summary>
    [Column("RuleId")]
    [MaxLength(DataConstants.SetlistGameRuleIdLength)]
    public required string RuleId { get; set; }

    /// <summary>
    /// Whether the rule was successful
    /// </summary>
    [Column("WasSuccessful")]
    public bool WasSuccessful { get; set; }

    /// <summary>
    /// The score awarded for this rule. This can be negative if the rule penalizes the user for incorrect guesses.
    /// </summary>
    [Column("Score")]
    public int Score { get; set; }
    
    /// <summary>When the result was created</summary>
    [Column("CreatedAt")]
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>When the result was last updated</summary>
    [Column("UpdatedAt")]
    public DateTimeOffset? UpdatedAt { get; set; }
}