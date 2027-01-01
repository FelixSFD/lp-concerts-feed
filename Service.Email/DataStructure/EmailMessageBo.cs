namespace Service.Email.DataStructure;

/// <summary>
/// Represents an email message to be sent
/// </summary>
public class EmailMessageBo
{
    /// <summary>
    /// The email address of the sender
    /// </summary>
    public required string FromAddress { get; set; }
    
    /// <summary>
    /// The label/alias of the sender (optional)
    /// </summary>
    public string? FromLabel { get; set; }
    
    /// <summary>
    /// The full "From" field, combining the label and address if the label is provided
    /// </summary>
    public string From => string.IsNullOrEmpty(FromLabel) ? FromAddress : $"{FromLabel} <{FromAddress}>";
    
    /// <summary>
    /// The list of recipients, each represented as a tuple of (email address, label/alias)
    /// </summary>
    public required List<(string address, string? label)> To { get; set; }
    
    /// <summary>
    /// The subject of the email
    /// </summary>
    public required string Subject { get; set; }
    
    /// <summary>
    /// The plain text body of the email
    /// </summary>
    public required string BodyText { get; set; }
    
    /// <summary>
    /// The HTML body of the email
    /// </summary>
    public required string BodyHtml { get; set; }
}