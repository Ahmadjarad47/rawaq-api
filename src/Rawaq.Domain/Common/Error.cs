namespace Rawaq.Domain.Common;

/// <summary>Category of a business error; the API maps it to an HTTP status code.</summary>
public enum ErrorType
{
    Failure = 0,
    Validation = 1,
    NotFound = 2,
    Conflict = 3,
    Forbidden = 4,
    PreconditionFailed = 5,
    Unauthorized = 6,
    PreconditionRequired = 7,
    Unavailable = 8,
    TooManyRequests = 9,
    Gone = 10,
}

/// <summary>
/// An expected business error (not an exception). Code is stable and machine readable,
/// Description is the human readable (Arabic) message shown to the user.
/// </summary>
public sealed record Error(string Code, string Description, ErrorType Type, IReadOnlyDictionary<string, object?>? Extensions = null)
{
    public static readonly Error None = new(string.Empty, string.Empty, ErrorType.Failure);

    /// <summary>The same error with one more problem+json member (for example <c>failedRules</c>).</summary>
    public Error WithExtension(string name, object? value) =>
        this with { Extensions = new Dictionary<string, object?>(Extensions ?? new Dictionary<string, object?>()) { [name] = value } };

    public static Error Failure(string code, string description) => new(code, description, ErrorType.Failure);

    public static Error Validation(string code, string description) => new(code, description, ErrorType.Validation);

    public static Error NotFound(string code, string description) => new(code, description, ErrorType.NotFound);

    public static Error Conflict(string code, string description) => new(code, description, ErrorType.Conflict);

    public static Error Forbidden(string code, string description) => new(code, description, ErrorType.Forbidden);

    public static Error PreconditionFailed(string code, string description) => new(code, description, ErrorType.PreconditionFailed);

    public static Error Unauthorized(string code, string description) => new(code, description, ErrorType.Unauthorized);

    public static Error PreconditionRequired(string code, string description) => new(code, description, ErrorType.PreconditionRequired);

    /// <summary>The feature is switched off or an outside service is down (503).</summary>
    public static Error Unavailable(string code, string description) => new(code, description, ErrorType.Unavailable);

    /// <summary>A quota of the caller is used up (429).</summary>
    public static Error TooManyRequests(string code, string description) => new(code, description, ErrorType.TooManyRequests);

    /// <summary>The thing existed but is gone for good, for example an expired link (410).</summary>
    public static Error Gone(string code, string description) => new(code, description, ErrorType.Gone);

    /// <summary>The record was saved by someone else since the caller read it (stale ETag / version).</summary>
    public static readonly Error StaleVersion = PreconditionFailed(
        "Concurrency.Stale",
        "تم تعديل هذا السجل من مستخدم آخر. حدّث البيانات وأعد المحاولة.");

    /// <summary>An update that needs <c>If-Match</c> came without one (428), for upserts where the endpoint cannot tell in advance.</summary>
    public static readonly Error MissingVersion = PreconditionRequired(
        "Concurrency.PreconditionRequired",
        "أرسل رقم نسخة السجل في الترويسة If-Match (قيمة ETag التي وصلتك عند قراءة السجل).");
}
