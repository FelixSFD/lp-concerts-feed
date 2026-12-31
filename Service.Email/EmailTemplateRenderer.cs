using Common.Telemetry;
using Scriban;
using Scriban.Runtime;

namespace Service.Email;

using Scriban;

public class EmailTemplateRenderer(string templateDirectory)
{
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
            ["root_url"] = "https://lpshows.live", // TODO: dynamic URL!
            ["logo_url"] = "https://lpshows.live/apple-touch-icon.png",
            ["campaign"] = "email"
        };
        
        context.PushGlobal(scriptObject);

        return await layoutTemplate.RenderAsync(context);
    }
}