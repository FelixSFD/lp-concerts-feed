using Amazon.CognitoIdentityProvider;
using Amazon.SimpleEmailV2;
using Amazon.SimpleEmailV2.Model;
using Common.Telemetry;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Service.Email.DataStructure;

namespace Service.Email;

public class EmailService(IAmazonSimpleEmailServiceV2 ses, IAmazonCognitoIdentityProvider cognitoIdentityProvider, IConfiguration config, ILogger<EmailService> logger)
{
    public async Task SendMailToUser(string subject, string bodyHtml, string bodyText, string userId, string username,
        CancellationToken cancellationToken = default)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity();
        activity?.SetTag("recipientUserId", userId);
        activity?.SetTag("subject", subject);
        
        var userEmail = await GetUserEmailAsync(userId, cancellationToken);
        if (!string.IsNullOrEmpty(userEmail))
        {
            var fromAddress = config["Email:SenderAddress"] ?? throw new InvalidOperationException("Email:SenderAddress configuration is missing");
            var emailMessage = new EmailMessageBo
            {
                FromAddress = $"LPShows.live <{fromAddress}>",
                Subject = subject,
                BodyHtml = bodyHtml,
                BodyText = bodyText,
                To = [(userEmail, username)]
            };
            
            await SendMail(emailMessage, cancellationToken);
        }
    }
    
    
    public async Task SendMail(EmailMessageBo messageBo, CancellationToken cancellationToken = default)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity();
        activity?.SetTag("fromAddress", messageBo.FromAddress);
        activity?.SetTag("recipients", messageBo.To.Select(t => t.address).ToList());
        activity?.SetTag("subject", messageBo.Subject);
        
        var request = new SendEmailRequest
        {
            FromEmailAddress = messageBo.FromAddress
        };

        if (messageBo.To.Count != 0)
        {
            request.Destination = new Destination { ToAddresses = [.. messageBo.To.Select(t => t.address)] };
        }

        request.Content = new EmailContent
        {
            Simple = new Message
            {
                Subject = new Content { Data = messageBo.Subject },
                Body = new Body
                {
                    Html = new Content { Data = messageBo.BodyHtml },
                    Text = new Content { Data = messageBo.BodyText }
                }
            }
        };

        try
        {
            await ses.SendEmailAsync(request, cancellationToken);
        }
        catch (AccountSuspendedException ex)
        {
            Console.WriteLine("The account's ability to send email has been permanently restricted.");
            Console.WriteLine(ex.Message);
        }
        catch (MailFromDomainNotVerifiedException ex)
        {
            Console.WriteLine("The sending domain is not verified.");
            Console.WriteLine(ex.Message);
        }
        catch (MessageRejectedException ex)
        {
            Console.WriteLine("The message content is invalid.");
            Console.WriteLine(ex.Message);
        }
        catch (SendingPausedException ex)
        {
            Console.WriteLine("The account's ability to send email is currently paused.");
            Console.WriteLine(ex.Message);
        }
        catch (TooManyRequestsException ex)
        {
            Console.WriteLine("Too many requests were made. Please try again later.");
            Console.WriteLine(ex.Message);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"An error occurred while sending the email: {ex.Message}");
        }
    }
    
    /// <summary>
    /// Returns the email address for a user
    /// </summary>
    /// <param name="userId"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    private async Task<string> GetUserEmailAsync(string userId, CancellationToken cancellationToken)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity();
        activity?.SetTag("userId", userId);
        
        try
        {
            var response = await cognitoIdentityProvider.AdminGetUserAsync(new Amazon.CognitoIdentityProvider.Model.AdminGetUserRequest
            {
                UserPoolId = config["Cognito:UserPoolId"],
                Username = userId
            }, cancellationToken);

            var emailAttribute = response.UserAttributes.FirstOrDefault(attr => attr.Name == "email");
            return emailAttribute?.Value ?? string.Empty;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, $"Failed to retrieve email for user {userId}");
            return string.Empty;
        }
    }
}