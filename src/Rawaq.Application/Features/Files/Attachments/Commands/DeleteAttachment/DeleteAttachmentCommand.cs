using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.Files.Attachments.Commands.DeleteAttachment;

/// <summary>R11 (spec 15): a soft delete with If-Match. A photo or document needs the owner's <c>edit</c> permission, a signature the owner's <c>delete</c> permission. The file stays in the store until the clean-up.</summary>
public sealed record DeleteAttachmentCommand(Guid Id, uint ExpectedVersion) : ICommand;
