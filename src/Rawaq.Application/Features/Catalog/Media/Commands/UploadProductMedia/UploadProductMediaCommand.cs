using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Catalog.Media.Common;
using Rawaq.Domain.Catalog.Media;

namespace Rawaq.Application.Features.Catalog.Media.Commands.UploadProductMedia;

/// <summary>
/// R1 to R7, R9, R10 (spec 28): a photo (optionally of one of the product's colours) or the 3D model of a product, from a member of staff with <c>catalog.edit</c> (checked on the endpoint,
/// like the product edit). The content is read up to the limit of the kind; the type comes from its first bytes; a photo becomes four re-encoded variants, a model is checked and kept as it is.
/// The product row itself is never changed (section 2.1).
/// </summary>
public sealed record UploadProductMediaCommand(
    Guid ProductId,
    MediaKind? Kind,
    string? Color,
    string? AltAr,
    string? AltEn,
    string? TintMaterial,
    bool? IsCover,
    string? FileName,
    Stream? Content,
    long? Length) : ICommand<MediaResponse>;
