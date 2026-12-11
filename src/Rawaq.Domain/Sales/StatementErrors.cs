using Rawaq.Domain.Common;

namespace Rawaq.Domain.Sales;

/// <summary>Account statement errors (spec 20 R21).</summary>
public static class StatementErrors
{
    public static readonly Error RangeInvalid = Error.Validation(
        "Statement.RangeInvalid", "الفترة من تاريخ إلى تاريخ، والبداية لا تتجاوز النهاية، والفترة لا تزيد على 5 سنين.");

    public static readonly Error ProjectMismatch = Error.Failure("Statement.ProjectMismatch", "المشروع غير موجود أو ليس لهذا العميل.");
}
