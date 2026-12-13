using System.Globalization;
using System.Text;

namespace Rawaq.Domain.Files;

/// <summary>The storage keys (spec 15 section 2.1): <c>{owner-type}/{yyyy}/{MM}/{id}.{ext}</c> and the thumbnail beside it (<c>….thumb.jpg</c>). Only the server makes them.</summary>
public static class AttachmentKeys
{
    public static string For(AttachmentOwnerType owner, Guid id, DateTimeOffset at, string extension) =>
        string.Create(CultureInfo.InvariantCulture, $"{Kebab(owner)}/{at.UtcDateTime:yyyy}/{at.UtcDateTime:MM}/{id:N}.{extension}");

    public static string ThumbnailOf(string key) => key[..key.LastIndexOf('.')] + ".thumb.jpg";

    /// <summary>The file extension of a stored type.</summary>
    public static string ExtensionOf(string contentType) => contentType switch
    {
        AttachmentLimits.Png => "png",
        AttachmentLimits.Pdf => "pdf",
        _ => "jpg",
    };

    /// <summary><c>ServiceTicket</c> to <c>service-ticket</c> (the same text the database and the API use).</summary>
    public static string Kebab(AttachmentOwnerType owner)
    {
        var name = owner.ToString();
        var text = new StringBuilder(name.Length + 4);
        for (var i = 0; i < name.Length; i++)
        {
            if (char.IsUpper(name[i]) && i > 0)
            {
                text.Append('-');
            }

            text.Append(char.ToLowerInvariant(name[i]));
        }

        return text.ToString();
    }
}
