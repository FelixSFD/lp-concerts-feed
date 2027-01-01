using Common.Telemetry;
using Scriban;
using Scriban.Runtime;

namespace Service.Email;

using Scriban;

/// <summary>
/// Renders email templates using Scriban templating engine
/// </summary>
/// <param name="templateDirectory">directory containing the email templates</param>
/// <param name="frontendBaseUrl">base URL of the frontend application. This is used for links inside the templates</param>
public class EmailTemplateRenderer(string templateDirectory, string frontendBaseUrl)
{
    /// <summary>
    /// Renders an email template with the given model and returns the rendered HTML content
    /// </summary>
    /// <param name="templateName"></param>
    /// <param name="model"></param>
    /// <param name="cancellationToken"></param>
    /// <typeparam name="T"></typeparam>
    /// <returns></returns>
    public async Task<string> RenderAsync<T>(
        string templateName,
        T model,
        CancellationToken cancellationToken = default)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity();
        activity?.SetTag("templateName", templateName);
        
        var contentTemplate = Template.Parse(
            await File.ReadAllTextAsync(
                Path.Combine(templateDirectory, templateName, "index.html"), cancellationToken));

        var content = await contentTemplate.RenderAsync(
            model,
            member => member.Name);

        var layoutTemplate = Template.Parse(
            await File.ReadAllTextAsync(
                Path.Combine(templateDirectory, "partials", "layout.scriban"), cancellationToken));

        var context = new TemplateContext
        {
            TemplateLoader = new FileSystemTemplateLoader(templateDirectory)
        };
        
        var scriptObject = new ScriptObject
        {
            ["content"] = content,
            ["root_url"] = frontendBaseUrl,
            ["logo_url"] = $"{frontendBaseUrl}/apple-touch-icon.png",
            ["campaign"] = "email"
        };
        
        context.PushGlobal(scriptObject);

        return await layoutTemplate.RenderAsync(context);
    }
}