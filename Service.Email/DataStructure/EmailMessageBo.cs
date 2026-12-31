namespace Service.Email.DataStructure;

public class EmailMessageBo
{
    public string FromAddress { get; set; }
    public string FromLabel { get; set; }
    public List<(string address, string? label)> To { get; set; }
    public string Subject { get; set; }
    public string BodyText { get; set; }
    public string BodyHtml { get; set; }
}