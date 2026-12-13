namespace Rawaq.Api.Endpoints.MasterData.Settings.UpdateFiles;

/// <summary>Attachment settings (part 15): the customer signature on a done delivery or installation job, and the photos a customer may add from a public page (0 to 10).</summary>
public sealed record UpdateFilesRequest(bool RequireDeliverySignature, bool RequireInstallationSignature, int PublicPhotoLimit);
