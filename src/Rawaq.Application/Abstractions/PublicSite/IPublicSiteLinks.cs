namespace Rawaq.Application.Abstractions.PublicSite;

/// <summary>
/// The links to the public site (the setting <c>PublicSite:BaseUrl</c>, no trailing slash). Parts 18 and 25 and the after-sales part build the links they put in messages, QR codes and notifications here,
/// so the address of the site is configured in one place.
/// </summary>
public interface IPublicSiteLinks
{
    /// <summary>The site address, for example <c>https://rawaqkw.com</c>.</summary>
    string BaseUrl { get; }

    /// <summary>The public page of a door: <c>{BaseUrl}/d/{token}</c> (part 19; the QR sticker carries exactly this).</summary>
    string Door(string token);

    /// <summary>The public review page: <c>{BaseUrl}/review/{token}</c> (part 25).</summary>
    string Review(string token);

    /// <summary>The public order tracking page: <c>{BaseUrl}/track/{token}</c> (part 27).</summary>
    string Track(string token);
    /// <summary>A job in the technician app: <c>{BaseUrl}/tech/jobs/{jobId}</c> (part 16 job card QR; part 17 serves the route, behind sign-in).</summary>
    string TechJob(Guid jobId);
}
