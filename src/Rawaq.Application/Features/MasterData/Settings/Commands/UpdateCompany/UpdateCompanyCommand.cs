using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.MasterData.Settings.Common;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.MasterData.Settings.Commands.UpdateCompany;

/// <summary>Sets the company details printed on invoices, receipts and exports (spec 13 R10, permission setup.edit).</summary>
public sealed record UpdateCompanyCommand(CompanyInfo Company, uint ExpectedVersion) : ICommand<SettingsResponse>, ITransactionalCommand;
