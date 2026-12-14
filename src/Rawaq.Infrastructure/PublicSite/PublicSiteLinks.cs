using Rawaq.Application.Abstractions.PublicSite;

namespace Rawaq.Infrastructure.PublicSite;

/// <summary><see cref="IPublicSiteLinks"/> over the configuration key <c>PublicSite:BaseUrl</c> (default <c>https://rawaqkw.com</c>).</summary>
internal sealed class PublicSiteLinks(string baseUrl) : IPublicSiteLinks
{
    public const string DefaultBaseUrl = "https://rawaqkw.com";

    public string BaseUrl { get; } = (string.IsNullOrWhiteSpace(baseUrl) ? DefaultBaseUrl : baseUrl.Trim()).TrimEnd('/');

    public string Door(string token) => $"{BaseUrl}/d/{token}";

    public string Review(string token) => $"{BaseUrl}/review/{token}";

    public string Track(string token) => $"{BaseUrl}/track/{token}";
    public string TechJob(Guid jobId) => $"{BaseUrl}/tech/jobs/{jobId}";
}
