using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using AdityaHealthcare.Application.Common;
using Microsoft.Extensions.Options;

namespace AdityaHealthcare.Api.Web;

/// <summary>
/// Builds pages from the HTML files in the Pages folder. Each file starts with a comment holding its title,
/// description and script, and is placed inside _layout.html. Building pages on the server puts the real
/// titles and service text in the HTML, which search engines need.
///
/// {{name}} inserts an encoded value, {{{name}}} inserts trusted HTML, and {{#name}}...{{/name}} is kept only when name has a value.
/// </summary>
public partial class PageRenderer(IWebHostEnvironment environment, IOptions<SiteOptions> options, IOptions<BookingOptions> booking)
{
    private readonly SiteOptions _site = options.Value;

    public IResult Page(string name, IReadOnlyDictionary<string, string>? values = null, object? structuredData = null, int status = 200)
    {
        var source = Read(name);
        var header = HeaderPattern().Match(source);
        var all = new Dictionary<string, string>
        {
            ["site.name"] = _site.Name,
            ["site.baseUrl"] = _site.BaseUrl,
            ["site.phone"] = _site.Phone,
            ["site.whatsapp"] = new string([.. _site.WhatsApp.Where(char.IsAsciiDigit)]),
            ["site.email"] = _site.Email,
            ["site.address"] = _site.Address,
            ["site.areas"] = _site.Areas,
            ["year"] = DateTime.UtcNow.Year.ToString(),
            ["changeHours"] = booking.Value.ChangeCutoffHours.ToString(),
            ["path"] = name == "index" ? "/" : "/" + name,
            ["indexed"] = "",
            ["script"] = "",
            ["structuredData"] = structuredData is null ? "" : JsonSerializer.Serialize(structuredData)
        };
        foreach (var (key, value) in values ?? new Dictionary<string, string>()) all[key] = value;
        foreach (Match line in HeaderLinePattern().Matches(header.Groups[1].Value))
            all[line.Groups[1].Value] = Fill(line.Groups[2].Value.Trim(), all, encode: false);

        all["body"] = Fill(source[header.Length..], all, encode: true);
        return Results.Content(Fill(Read("_layout"), all, encode: true), "text/html", Encoding.UTF8, status);
    }

    public IResult NotFound() => Page("404", status: 404);

    public IResult Error(int status) => Page("error", status: status);

    private string Read(string name) => File.ReadAllText(Path.Combine(environment.ContentRootPath, "Pages", name + ".html"));

    private static string Fill(string template, Dictionary<string, string> values, bool encode)
    {
        template = SectionPattern().Replace(template, m =>
            values.GetValueOrDefault(m.Groups[1].Value) is { Length: > 0 } ? m.Groups[2].Value : "");
        return TokenPattern().Replace(template, m =>
        {
            var raw = m.Groups[1].Success;
            var key = raw ? m.Groups[1].Value : m.Groups[2].Value;
            if (!values.TryGetValue(key, out var value)) throw new InvalidOperationException($"The page uses an unknown value: {key}");
            return raw || !encode ? value : WebUtility.HtmlEncode(value);
        });
    }

    [GeneratedRegex(@"\A\s*<!--(.*?)-->\s*", RegexOptions.Singleline)]
    private static partial Regex HeaderPattern();

    [GeneratedRegex(@"^\s*(title|description|script|indexed):(.*)$", RegexOptions.Multiline)]
    private static partial Regex HeaderLinePattern();

    [GeneratedRegex(@"\{\{#([\w.]+)\}\}(.*?)\{\{/\1\}\}", RegexOptions.Singleline)]
    private static partial Regex SectionPattern();

    [GeneratedRegex(@"\{\{\{([\w.]+)\}\}\}|\{\{([\w.]+)\}\}")]
    private static partial Regex TokenPattern();
}
