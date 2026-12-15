using System.Text.Json;
using Rawaq.Application.Common.Exceptions;
using Rawaq.Domain.Catalog.Media;
using Rawaq.Domain.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Rawaq.Api.Infrastructure;

/// <summary>
/// Last line of defense: validation errors become 400 with an Arabic message per field (camelCase keys),
/// a lost concurrency race becomes 412, anything unexpected becomes a 500 without leaking internals.
/// Arabic titles and traceId are added centrally by <see cref="ProblemDetailsSetup"/>.
/// </summary>
public sealed partial class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    /// <summary>The partial unique index of one live cover per product (<c>ProductMediaConfiguration</c>).</summary>
    private const string ProductMediaCoverIndex = "ux_product_media_cover";

    /// <summary>The partial unique index of one live model per product (<c>ProductMediaConfiguration</c>).</summary>
    private const string ProductMediaModelIndex = "ux_product_media_model";

    /// <summary>Spec 28 R4: what a second model racing the first for an empty slot gets (the one-live-model index refused it).</summary>
    private static readonly Error ModelLimit = ProductMediaErrors.LimitReached(1);

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        ProblemDetails problem = exception switch
        {
            ValidationException validation => new HttpValidationProblemDetails(
                validation.Errors.ToDictionary(e => CamelCasePath(e.Key), e => e.Value))
            {
                Status = StatusCodes.Status400BadRequest,
                Detail = "بعض الحقول غير صحيحة.",
                Extensions = { ["code"] = "Validation" },
            },

            // Someone saved the same row between this request's read and its write (xmin changed).
            DbUpdateConcurrencyException => new ProblemDetails
            {
                Status = StatusCodes.Status412PreconditionFailed,
                Detail = Error.StaleVersion.Description,
                Extensions = { ["code"] = Error.StaleVersion.Code },
            },

            // Spec 28 R7: two requests made different photos of one product the cover at the same moment (the one-live-cover index refused the second).
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: ProductMediaCoverIndex } } => new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Detail = ProductMediaErrors.CoverConflict.Description,
                Extensions = { ["code"] = ProductMediaErrors.CoverConflict.Code },
            },

            // Spec 28 R4: two models uploaded to one product at the same moment, neither seeing the other (the one-live-model index refused the second): the limit of one.
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: ProductMediaModelIndex } } => new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Detail = ModelLimit.Description,
                Extensions = { ["code"] = ModelLimit.Code, ["limit"] = 1 },
            },

            // Handlers check uniqueness first; this only catches two requests racing for the same code.
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } } => new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Detail = "توجد قيمة مكررة لحقل يجب أن يكون فريداً (مثل الرمز). حدّث البيانات وأعد المحاولة.",
                Extensions = { ["code"] = "Conflict.Duplicate" },
            },

            // A parent was deleted (or a child added) between the handler's check and the write: the foreign key refused it.
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation } } => new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Detail = "السجل مرتبط بسجلات أخرى أو يشير إلى سجل لم يعد موجوداً. حدّث البيانات وأعد المحاولة.",
                Extensions = { ["code"] = "Conflict.Reference" },
            },

            BadHttpRequestException bad => new ProblemDetails
            {
                Status = bad.StatusCode,
                Detail = "تعذّرت قراءة الطلب. تأكد من صيغة البيانات المرسلة.",
                Extensions = { ["code"] = "Request.Malformed" },
            },

            _ => new ProblemDetails
            {
                Status = StatusCodes.Status500InternalServerError,
                Detail = "حدث خطأ غير متوقع. حاول مرة أخرى.",
                Extensions = { ["code"] = "General.Unexpected" },
            },
        };

        if (problem.Status == StatusCodes.Status500InternalServerError)
        {
            LogUnhandled(logger, exception);
        }

        httpContext.Response.StatusCode = problem.Status!.Value;
        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception,
        });
    }

    /// <summary>Camel-cases every segment of a property path: <c>Lines[0].Width</c> becomes <c>lines[0].width</c>.</summary>
    private static string CamelCasePath(string path) =>
        string.Join('.', path.Split('.').Select(segment => JsonNamingPolicy.CamelCase.ConvertName(segment)));

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled exception")]
    private static partial void LogUnhandled(ILogger logger, Exception exception);
}
