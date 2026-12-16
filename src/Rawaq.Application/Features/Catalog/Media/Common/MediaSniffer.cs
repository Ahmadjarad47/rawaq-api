using System.Buffers.Binary;
using Rawaq.Application.Features.Files.Common;
using Rawaq.Domain.Catalog.Media;
using Rawaq.Domain.Files;

namespace Rawaq.Application.Features.Catalog.Media.Common;

/// <summary>
/// R2: the type of an uploaded product file from its first bytes (never from the name or what the browser said): the image types of part 15 (<see cref="FileSniffer"/>) and a binary
/// glTF (the <c>glTF</c> magic and version 2). A text glTF, SVG, HEIC or anything else is no accepted type.
/// </summary>
internal static class MediaSniffer
{
    private static readonly string[] Photos = [AttachmentLimits.Jpeg, AttachmentLimits.Png, AttachmentLimits.Webp];
    private static readonly string[] Models = [MediaVariants.Glb];

    /// <summary>The types a kind accepts (the <c>allowed</c> of <c>Media.TypeNotAllowed</c>).</summary>
    public static IReadOnlyList<string> AcceptedFor(MediaKind kind) => kind == MediaKind.Model ? Models : Photos;

    /// <summary>The detected type, or null when the bytes are no known type.</summary>
    public static string? Detect(ReadOnlySpan<byte> b) =>
        b.Length >= 8 && b[..4].SequenceEqual("glTF"u8) && BinaryPrimitives.ReadUInt32LittleEndian(b[4..8]) == 2 ? MediaVariants.Glb : FileSniffer.Detect(b);

    /// <summary>The file name extension of an accepted type (the cleaned original name carries the type that was really uploaded).</summary>
    public static string ExtensionOf(string type) => type switch
    {
        MediaVariants.Glb => "glb",
        AttachmentLimits.Png => "png",
        AttachmentLimits.Webp => "webp",
        _ => "jpg",
    };
}
