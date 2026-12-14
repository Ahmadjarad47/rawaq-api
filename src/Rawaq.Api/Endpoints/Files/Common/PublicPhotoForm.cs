using Rawaq.Api.Infrastructure;

namespace Rawaq.Api.Endpoints.Files.Common;

/// <summary>A customer's photo from a public page (multipart): the file, and <c>website</c>, the bot trap that a human leaves empty.</summary>
public sealed class PublicPhotoForm : IHoneypotRequest
{
    public IFormFile? File { get; set; }

    public string? Website { get; set; }
}
