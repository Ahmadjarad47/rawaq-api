using Rawaq.Domain.Common;

namespace Rawaq.Domain.Operations;

/// <summary>Technician app errors (spec 17 section 4).</summary>
public static class TechErrors
{
    /// <summary>R6.</summary>
    public static readonly Error KeyInvalid = Error.Validation("Tech.KeyInvalid", "ترويسة Idempotency-Key لازم تكون معرّف uuid.");

    /// <summary>R6.</summary>
    public static readonly Error KeyReused = Error.Conflict("Tech.KeyReused", "مفتاح الإعادة هذا مستعمل لعملية أخرى. ولّد مفتاحاً جديداً لكل عملية.");

    /// <summary>R11, R12.</summary>
    public static readonly Error TeamNotYours = Error.Failure("Tech.TeamNotYours", "الفريق ليس من فرقك.");
}
