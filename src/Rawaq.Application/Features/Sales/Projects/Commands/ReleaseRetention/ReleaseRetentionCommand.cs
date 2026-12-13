using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Sales.Projects.Common;

namespace Rawaq.Application.Features.Sales.Projects.Commands.ReleaseRetention;

/// <summary>
/// Spec 20 R12: releases the retention of a handed over project, once, on a date that is not after today (If-Match, accounting.create). Before the due date it needs
/// <c>Early</c>. Fixes the date and the amount held at that moment.
/// </summary>
public sealed record ReleaseRetentionCommand(Guid Id, DateOnly? On, bool? Early, uint ExpectedVersion) : ICommand<ProjectResponse>, ITransactionalCommand;
