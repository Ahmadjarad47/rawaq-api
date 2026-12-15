using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Catalog.Media.Common;
using Rawaq.Domain.Catalog.Media;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Catalog.Media.Commands.UploadProductMedia;

internal sealed class UploadProductMediaCommandHandler(ProductMediaService media) : ICommandHandler<UploadProductMediaCommand, MediaResponse>
{
    public async ValueTask<Result<MediaResponse>> Handle(UploadProductMediaCommand command, CancellationToken cancellationToken)
    {
        var failed = new List<string>();
        if (command.Kind is not { } kind || !Enum.IsDefined(kind))
        {
            failed.Add("kind");
        }

        if (command.Content is null)
        {
            failed.Add("file");
        }

        if (failed.Count > 0)
        {
            return ProductMediaErrors.Invalid(failed);
        }

        return await media.UploadAsync(command, cancellationToken);
    }
}
