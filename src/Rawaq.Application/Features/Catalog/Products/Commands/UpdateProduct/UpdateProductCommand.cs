using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Catalog.Products.Common;
using Rawaq.Domain.Catalog;

namespace Rawaq.Application.Features.Catalog.Products.Commands.UpdateProduct;

/// <summary>R1 to R5, R8: edits a product (also switches it on or off). Only a new type, family or colour has to be active.</summary>
public sealed record UpdateProductCommand(Guid Id, ProductDraft Draft, uint ExpectedVersion) : ICommand<ProductResponse>, ITransactionalCommand;
