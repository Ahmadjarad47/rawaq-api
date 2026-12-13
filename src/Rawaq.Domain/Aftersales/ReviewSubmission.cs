namespace Rawaq.Domain.Aftersales;

/// <summary>What the customer sends from the public page (R5). <c>DisplayName</c> null takes the first name of the customer.</summary>
public sealed record ReviewSubmission(int Rating, string? Comment, string? DisplayName, bool ConsentPublish);
