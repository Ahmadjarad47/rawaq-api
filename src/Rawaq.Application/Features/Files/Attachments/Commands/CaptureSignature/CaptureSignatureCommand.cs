using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Files.Common;
using Rawaq.Domain.Files;

namespace Rawaq.Application.Features.Files.Attachments.Commands.CaptureSignature;

/// <summary>
/// R12 (spec 15): a signature drawn on a pad, sent as a PNG (a <c>data:image/png;base64,</c> URL or plain base64), with the signer's name (2 to 80) and role. Only on a job, a service ticket, an order
/// or a survey, with the owner's <c>edit</c> permission. The time is the server's. A blank pad is <c>Attachment.SignatureEmpty</c>.
/// </summary>
public sealed record CaptureSignatureCommand(AttachmentOwnerType? OwnerType, Guid OwnerId, string? SignerName, SignerRole? SignerRole, string? Image) : ICommand<AttachmentResponse>;
