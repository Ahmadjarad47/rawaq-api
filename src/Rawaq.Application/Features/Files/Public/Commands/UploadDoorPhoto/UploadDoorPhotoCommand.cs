using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Files.Public.Common;

namespace Rawaq.Application.Features.Files.Public.Commands.UploadDoorPhoto;

/// <summary>
/// R15 (spec 15): a customer's photo from the public door page (anonymous, by the door token). It goes on the door's live service request (open or scheduled), as a public photo, up to the public
/// limit of the settings. An unknown token answers like the door page (404); no live request is <c>Attachment.NoOpenRequest</c>.
/// </summary>
public sealed record UploadDoorPhotoCommand(string Token, string? FileName, Stream Content, long? Length) : ICommand<PublicPhotoResponse>;
