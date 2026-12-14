using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Domain.Files;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Files.Common;

/// <summary>R2: the permission of an attachment is the permission of its owner (spec 15 section 3). No new permission module (the bit budget).</summary>
internal sealed class OwnerAccess(IUserContext user, IPermissionResolver permissions)
{
    /// <summary>The module whose keys guard the owner's attachments.</summary>
    public static string ModuleOf(AttachmentOwnerType type) => type switch
    {
        AttachmentOwnerType.Order or AttachmentOwnerType.ContractProject => "orders",
        AttachmentOwnerType.Job => "delivery",
        AttachmentOwnerType.ServiceTicket or AttachmentOwnerType.DoorUnit or AttachmentOwnerType.Review => "aftersales",
        AttachmentOwnerType.Survey or AttachmentOwnerType.SurveyOpening or AttachmentOwnerType.Quote => "quotes",
        _ => "customers",
    };

    public static string PermissionFor(AttachmentOwnerType type, OwnerAction action) => Permissions.Key(ModuleOf(type), action switch
    {
        OwnerAction.Read => "view",
        OwnerAction.Write => "edit",
        _ => "delete",
    });

    public async Task<bool> AllowsAsync(AttachmentOwnerType type, OwnerAction action, CancellationToken cancellationToken) =>
        user.UserId is { } id && await permissions.HasPermissionAsync(id, PermissionFor(type, action), cancellationToken);
}
