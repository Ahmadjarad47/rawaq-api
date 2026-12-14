namespace Rawaq.Application.Features.Files.Public.Common;

/// <summary>R18: what a public upload answers: how many of the customer's photos the record has now and the limit of the settings. No id, no URL.</summary>
public sealed record PublicPhotoResponse(int Count, int Limit);
