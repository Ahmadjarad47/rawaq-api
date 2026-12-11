using System.Globalization;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Insights.Common;
using Rawaq.Application.Features.Insights.Quotes.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Insights.Quotes.Queries.GetQuoteWinLoss;

/// <summary>Four statements (totals, reasons, sources, months), each one <c>GROUP BY</c> in the database; the shares and the empty months are filled here.</summary>
internal sealed class GetQuoteWinLossQueryHandler(IRawSql sql) : IQueryHandler<GetQuoteWinLossQuery, WinLossResponse>
{
    public async ValueTask<Result<WinLossResponse>> Handle(GetQuoteWinLossQuery query, CancellationToken cancellationToken)
    {
        if (!DateRanges.IsValid(query.From, query.To))
        {
            return InsightsErrors.InvalidRange;
        }

        var range = new object?[] { query.From, query.To };
        var totals = (await sql.QueryAsync<WinLossTotalsRow>(WinLossSql.Totals, [query.From, query.To, query.Today], cancellationToken)).Single();
        var reasons = await sql.QueryAsync<WinLossReasonRow>(WinLossSql.ByReason, range, cancellationToken);
        var sources = await sql.QueryAsync<WinLossGroupRow>(WinLossSql.BySource, range, cancellationToken);
        var months = (await sql.QueryAsync<WinLossGroupRow>(WinLossSql.ByMonth, range, cancellationToken)).ToDictionary(m => m.Key, StringComparer.Ordinal);

        var lostTotal = reasons.Sum(r => r.Count);
        var byMonth = new List<WinLossMonthResponse>();
        for (var month = new DateOnly(query.From.Year, query.From.Month, 1); month <= query.To; month = month.AddMonths(1))
        {
            var key = month.ToString("yyyy-MM", CultureInfo.InvariantCulture);
            var row = months.GetValueOrDefault(key);
            byMonth.Add(new WinLossMonthResponse(key, row?.Created ?? 0, row?.Converted ?? 0, row?.Lost ?? 0, Money.Percent(row?.Converted ?? 0, (row?.Converted ?? 0) + (row?.Lost ?? 0))));
        }

        return new WinLossResponse(
            query.From,
            query.To,
            new WinLossTotalsResponse(
                totals.Created,
                totals.Converted,
                totals.Lost,
                totals.Open,
                totals.Expired,
                Money.Percent(totals.Converted, totals.Converted + totals.Lost),
                Money.Round(totals.ConvertedValue),
                Money.Round(totals.LostValue),
                totals.AvgDays is { } days ? Math.Round(days, 1, MidpointRounding.AwayFromZero) : 0m),
            [.. reasons.Select(r => new WinLossReasonResponse(r.Code, r.Ar, r.En, r.Count, Money.Round(r.Value), Money.Percent(r.Count, lostTotal)))],
            [.. sources.Select(s => new WinLossSourceResponse(s.Key, s.Created, s.Converted, s.Lost, Money.Percent(s.Converted, s.Converted + s.Lost)))],
            byMonth);
    }
}
