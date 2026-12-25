using System.Globalization;
using System.Net;
using System.Text;
using System.Xml.Linq;
using AdityaHealthcare.Application.Catalog;
using AdityaHealthcare.Application.Common;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace AdityaHealthcare.Api.Web;

[ApiExplorerSettings(IgnoreApi = true)]
public class PagesController(PageRenderer pages, CatalogService catalog, IOptions<SiteOptions> options) : ControllerBase
{
    private static readonly string[] PublicPages = ["", "book", "privacy", "terms", "refunds"];
    private readonly SiteOptions _site = options.Value;

    [HttpGet("/")]
    public async Task<IResult> Home(CancellationToken ct)
    {
        var services = await catalog.ListAsync(false, ct);
        return pages.Page("index", new Dictionary<string, string> { ["services"] = ServiceCards(services) }, new Dictionary<string, object>
        {
            ["@context"] = "https://schema.org",
            ["@type"] = "MedicalBusiness",
            ["name"] = _site.Name,
            ["url"] = _site.BaseUrl,
            ["telephone"] = _site.Phone,
            ["address"] = _site.Address,
            ["areaServed"] = _site.Areas
        }.Where(p => p.Value is not "").ToDictionary());
    }

    [HttpGet("/services/{slug}")]
    public async Task<IResult> Service(string slug, CancellationToken ct)
    {
        var service = await catalog.GetBySlugAsync(slug, ct);
        var others = (await catalog.ListAsync(false, ct)).Where(s => s.Id != service.Id).Take(4);
        var paragraphs = string.Concat(service.Description.ReplaceLineEndings("\n").Split("\n\n", StringSplitOptions.RemoveEmptyEntries)
            .Select(p => $"<p>{WebUtility.HtmlEncode(p)}</p>"));

        return pages.Page("service", new Dictionary<string, string>
        {
            ["path"] = "/services/" + service.Slug,
            ["service.name"] = service.Name,
            ["service.slug"] = service.Slug,
            ["service.summary"] = service.Summary,
            ["service.icon"] = service.Icon,
            ["service.price"] = Price(service),
            ["service.minutes"] = service.DurationMinutes.ToString(CultureInfo.InvariantCulture),
            ["service.place"] = service.RequiresAddress ? "At your address" : "No home visit needed",
            ["service.description"] = paragraphs,
            ["others"] = ServiceCards(others)
        }, new Dictionary<string, object>
        {
            ["@context"] = "https://schema.org",
            ["@type"] = "Service",
            ["name"] = service.Name,
            ["description"] = service.Summary,
            ["provider"] = new Dictionary<string, object> { ["@type"] = "MedicalBusiness", ["name"] = _site.Name, ["url"] = _site.BaseUrl }
        });
    }

    [HttpGet("/book"), HttpGet("/login"), HttpGet("/register"), HttpGet("/forgot-password"), HttpGet("/reset-password"),
     HttpGet("/account"), HttpGet("/admin"), HttpGet("/privacy"), HttpGet("/terms"), HttpGet("/refunds")]
    public IResult Simple() => pages.Page(Request.Path.Value!.Trim('/').ToLowerInvariant());

    [HttpGet("/robots.txt")]
    public IResult Robots() => Results.Text(
        $"User-agent: *\nDisallow: /admin\nDisallow: /account\nDisallow: /api/\n\nSitemap: {_site.BaseUrl}/sitemap.xml\n");

    [HttpGet("/sitemap.xml")]
    public async Task<IResult> Sitemap(CancellationToken ct)
    {
        XNamespace ns = "http://www.sitemaps.org/schemas/sitemap/0.9";
        var paths = PublicPages.Concat((await catalog.ListAsync(false, ct)).Select(s => "services/" + s.Slug));
        var xml = new XElement(ns + "urlset", paths.Select(p => new XElement(ns + "url", new XElement(ns + "loc", $"{_site.BaseUrl}/{p}"))));
        return Results.Content("<?xml version=\"1.0\" encoding=\"utf-8\"?>\n" + xml, "application/xml", Encoding.UTF8);
    }

    private static string Price(ServiceDto service) => service.Price is { } price
        ? "₹" + price.ToString("#,##0.##", CultureInfo.GetCultureInfo("en-IN"))
        : "Price on request";

    private static string ServiceCards(IEnumerable<ServiceDto> services) => string.Concat(services.Select(s =>
        $"""
        <div class="col-sm-6 col-xl-3">
          <a class="service-card" href="/services/{WebUtility.HtmlEncode(s.Slug)}">
            <i class="bi bi-{WebUtility.HtmlEncode(s.Icon)}" aria-hidden="true"></i>
            <h3>{WebUtility.HtmlEncode(s.Name)}</h3>
            <p>{WebUtility.HtmlEncode(s.Summary)}</p>
            <span class="price">{WebUtility.HtmlEncode(Price(s))}</span>
          </a>
        </div>
        """));
}
