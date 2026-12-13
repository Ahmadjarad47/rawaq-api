using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Files.Public.Common;

namespace Rawaq.Application.Features.Files.Public.Commands.UploadReviewPhoto;

/// <summary>
/// R16 (spec 15): a customer's photo with the review (anonymous, by the review token). Only on a review that was submitted less than 24 hours ago and not moderated yet; up to the public limit of the
/// settings. An unknown token, or a review whose link was not sent, answers 404 like the review page.
/// </summary>
public sealed record UploadReviewPhotoCommand(string Token, string? FileName, Stream Content, long? Length) : ICommand<PublicPhotoResponse>;
