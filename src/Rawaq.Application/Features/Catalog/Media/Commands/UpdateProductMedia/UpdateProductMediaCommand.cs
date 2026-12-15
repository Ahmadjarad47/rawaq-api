using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Catalog.Media.Common;

namespace Rawaq.Application.Features.Catalog.Media.Commands.UpdateProductMedia;

/// <summary>
/// R6, R7, R9, R11 (spec 28): a partial edit of one live photo or model, with <c>If-Match</c> on the media's own version. A field whose <c>…Set</c> is false was absent from the body and
/// stays as it is; a field that came as null (or blank) is cleared. <see cref="IsCover"/> null means unchanged; true takes the cover from the old one in the same transaction, false gives it up.
/// The product row is never changed (section 2.1).
/// </summary>
public sealed record UpdateProductMediaCommand(
    Guid ProductId,
    Guid MediaId,
    bool ColorSet,
    string? Color,
    bool AltArSet,
    string? AltAr,
    bool AltEnSet,
    string? AltEn,
    bool? IsCover,
    bool TintMaterialSet,
    string? TintMaterial,
    uint ExpectedVersion) : ICommand<MediaResponse>, ITransactionalCommand;
