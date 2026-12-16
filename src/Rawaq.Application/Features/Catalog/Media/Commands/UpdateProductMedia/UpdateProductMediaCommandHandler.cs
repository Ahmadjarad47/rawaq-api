using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Files;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Catalog.Media.Common;
using Rawaq.Application.Features.Files.Common;
using Rawaq.Domain.Catalog;
using Rawaq.Domain.Catalog.Media;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Catalog.Media.Commands.UpdateProductMedia;

/// <summary>
/// The order is: the product (R1), the live row and its version (R11), a model cannot be the cover, a colour that changes must be on the product (R6), the shape of the row
/// (section 2.1), a tint material that changes must be a material of the stored GLB (R9); then the old cover is released and saved before this row takes it (R7, <see cref="CoverSave"/>).
/// </summary>
internal sealed class UpdateProductMediaCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IFileStore store, IClock clock, IUserContext user)
    : ICommandHandler<UpdateProductMediaCommand, MediaResponse>
{
    public async ValueTask<Result<MediaResponse>> Handle(UpdateProductMediaCommand command, CancellationToken cancellationToken)
    {
        var product = await db.Products.AsNoTracking().Include(p => p.Colors).FirstOrDefaultAsync(p => p.Id == command.ProductId, cancellationToken);
        if (product is null)
        {
            return ProductErrors.NotFound;
        }

        var media = await db.ProductMedia.FirstOrDefaultAsync(
            m => m.Id == command.MediaId && m.ProductId == command.ProductId && m.DeletedAt == null, cancellationToken);
        if (media is null)
        {
            return ProductMediaErrors.NotFound;
        }

        if (!media.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        if (command.IsCover == true && media.Kind != MediaKind.Photo)
        {
            return ProductMediaErrors.Invalid(["isCover"]);
        }

        var colors = product.ColorCodes;
        var color = command.ColorSet ? Clean(command.Color) : media.Color;
        if (media.Kind == MediaKind.Photo && color is not null && color != media.Color && !colors.Contains(color, StringComparer.Ordinal))
        {
            return ProductMediaErrors.ColorNotOnProduct;
        }

        // The tint material is kept exactly as given (it must match a name in the file); blank clears it.
        var tint = command.TintMaterialSet ? (string.IsNullOrWhiteSpace(command.TintMaterial) ? null : command.TintMaterial) : media.TintMaterial;
        var tintChanged = tint is not null && tint != media.TintMaterial;
        var now = clock.UtcNow;
        var edited = media.Edit(color, command.AltArSet ? command.AltAr : media.AltAr, command.AltEnSet ? command.AltEn : media.AltEn, tint, now, user.UserId);
        if (edited.IsFailure)
        {
            return edited.Error;
        }

        if (tintChanged && await CheckTintAsync(media, cancellationToken) is { IsFailure: true } missing)
        {
            return missing.Error;
        }

        if (command.IsCover == true && !media.IsCover)
        {
            var old = await db.ProductMedia.FirstOrDefaultAsync(
                m => m.ProductId == command.ProductId && m.IsCover && m.DeletedAt == null && m.Id != media.Id, cancellationToken);
            if (old is not null)
            {
                old.SetCover(false, now, user.UserId);
                if (await unitOfWork.SaveCoverChangeAsync(media, cancellationToken) is { IsFailure: true } lost)
                {
                    return lost.Error;
                }
            }
        }

        if (command.IsCover is { } isCover)
        {
            media.SetCover(isCover, now, user.UserId);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await db.ToResponseAsync(media, colors, cancellationToken);
    }

    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    /// <summary>R9: the new tint material must name a material of the model as it is stored (the same check as the upload).</summary>
    private async Task<Result> CheckTintAsync(ProductMedia model, CancellationToken cancellationToken)
    {
        var key = ProductMediaKeys.For(model.ProductId, model.Id, MediaVariant.Model);
        await using var stream = await store.OpenReadAsync(key, cancellationToken)
            ?? throw new InvalidOperationException($"The stored model of media {model.Id} is missing.");
        var bytes = await UploadReader.ReadAsync(stream, ProductMediaLimits.MaxModelBytes, cancellationToken)
            ?? throw new InvalidOperationException($"The stored model of media {model.Id} is above the model limit.");
        var inspected = GlbInspector.Inspect(bytes, model.TintMaterial);
        return inspected.IsFailure ? inspected.Error : Result.Success();
    }
}
