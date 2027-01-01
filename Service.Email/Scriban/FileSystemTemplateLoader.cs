using Common.Telemetry;
using Scriban;
using Scriban.Parsing;
using Scriban.Runtime;

namespace Service.Email.Scriban;

/// <summary>
/// Implements a Scriban template loader that loads templates from the file system.
/// </summary>
/// <param name="rootDirectory">the root directory containing the templates</param>
public sealed class FileSystemTemplateLoader(string rootDirectory)
    : ITemplateLoader
{
    public string GetPath(TemplateContext context, SourceSpan callerSpan, string templateName)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity();
        activity?.SetTag("templateName", templateName);
        
        return Path.GetFullPath(
            Path.Combine(rootDirectory, templateName));
    }

    public string Load(TemplateContext context, SourceSpan callerSpan, string templatePath)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity();
        activity?.SetTag("templatePath", templatePath);
        
        return File.ReadAllText(templatePath);
    }

    public async ValueTask<string?> LoadAsync(
        TemplateContext context,
        SourceSpan callerSpan,
        string templatePath)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity();
        activity?.SetTag("templatePath", templatePath);
        
        return await File.ReadAllTextAsync(templatePath);
    }
}