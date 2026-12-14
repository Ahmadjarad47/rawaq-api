namespace Rawaq.Application.Features.Files.Public.Common;

/// <summary>What a public page needs before it offers a photo picker: how many photos (0 is off), the largest file and the accepted types.</summary>
public sealed record PublicFileLimitsResponse(int PhotoLimit, long MaxPhotoBytes, IReadOnlyList<string> Accept);
