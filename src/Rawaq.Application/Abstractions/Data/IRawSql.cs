namespace Rawaq.Application.Abstractions.Data;

/// <summary>
/// Read-only SQL for the aggregate reports (part 09): <c>GROUP BY</c> in the database, never a loop over rows. The text uses positional
/// placeholders <c>{0}</c>, <c>{1}</c>… that become real command parameters (never concatenate values). Columns are mapped to the properties of
/// the result type by name, so alias them as the property names (<c>AS "Sales"</c>). The SQL goes through the EF Core command pipeline,
/// so the test <c>SqlCounter</c> sees it.
/// </summary>
public interface IRawSql
{
    Task<List<T>> QueryAsync<T>(string sql, object?[] parameters, CancellationToken cancellationToken);
}
