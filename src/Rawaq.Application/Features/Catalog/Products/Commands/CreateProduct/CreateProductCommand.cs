using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Catalog.Products.Common;
using Rawaq.Domain.Catalog;

namespace Rawaq.Application.Features.Catalog.Products.Commands.CreateProduct;

/// <summary>R1 to R5: adds a product with its colours. Without a slug one is made from the English name.</summary>
public sealed record CreateProductCommand(ProductDraft Draft) : ICommand<ProductResponse>, ITransactionalCommand;
