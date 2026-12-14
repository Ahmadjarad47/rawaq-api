using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Files;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Files.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Files;

namespace Rawaq.Application.Features.Files.Attachments.Commands.CaptureSignature;

internal sealed class CaptureSignatureCommandHandler(IApplicationDbContext db, IAttachments attachments, OwnerAccess access, IClock clock)
    : ICommandHandler<CaptureSignatureCommand, AttachmentResponse>
{
    private const string DataUrlPrefix = "data:image/png;base64,";

    public async ValueTask<Result<AttachmentResponse>> Handle(CaptureSignatureCommand command, CancellationToken cancellationToken)
    {
        if (command.OwnerType is not { } type || command.OwnerId == Guid.Empty || !AttachmentLimits.CanBeSigned(type))
        {
            return AttachmentErrors.Invalid(["ownerType"]);
        }

        if (command.SignerRole is not { } role)
        {
            return AttachmentErrors.Invalid(["signerRole"]);
        }

        if (Decode(command.Image) is not { } png)
        {
            return AttachmentErrors.Invalid(["image"]);
        }

        if (!await access.AllowsAsync(type, OwnerAction.Write, cancellationToken))
        {
            return AttachmentErrors.Forbidden;
        }

        using var content = new MemoryStream(png, writable: false);
        var attached = await attachments.AttachAsync(
            new AttachmentUpload(
                new AttachmentOwner(type, command.OwnerId), AttachmentKind.Signature, AttachmentSource.Staff, "signature.png", null, content, png.Length,
                new Signer(command.SignerName ?? string.Empty, role, clock.UtcNow)),
            cancellationToken);
        if (attached.IsFailure)
        {
            return attached.Error;
        }

        return await AttachmentReader.LoadAsync(db, attached.Value.Id, cancellationToken) ?? throw new InvalidOperationException("The signature that was just saved is missing.");
    }

    /// <summary>The PNG bytes of a data URL or of plain base64; null when the text is missing or is not base64. The size is the store's check (R5).</summary>
    private static byte[]? Decode(string? image)
    {
        if (string.IsNullOrWhiteSpace(image))
        {
            return null;
        }

        var text = image.Trim();
        if (text.StartsWith(DataUrlPrefix, StringComparison.OrdinalIgnoreCase))
        {
            text = text[DataUrlPrefix.Length..];
        }
        else if (text.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var buffer = new byte[text.Length * 3 / 4 + 3];
        return Convert.TryFromBase64String(text, buffer, out var written) ? buffer[..written] : null;
    }
}
