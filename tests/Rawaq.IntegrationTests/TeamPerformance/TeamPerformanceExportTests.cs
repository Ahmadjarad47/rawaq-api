using System.Net;
using System.Text;
using ClosedXML.Excel;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.Application.Abstractions.Aftersales;
using Rawaq.IntegrationTests.Aftersales;
using Rawaq.IntegrationTests.Documents;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Operations;

namespace Rawaq.IntegrationTests.TeamPerformance;

/// <summary>S24.7 and S24.15: the designed Excel of the team performance (two sheets, right to left, merged title, frozen header, the percentage as a number, SUBTOTAL rows, the commission column only with accounting.view) and its CSV.</summary>
[Collection(ApiCollection.Name)]
public sealed class TeamPerformanceExportTests(ApiFactory factory) : IAsyncLifetime
{
    private const string Query = "from=2026-02-01&to=2026-02-28";

    public Task InitializeAsync() => TeamPerformanceApi.ResetAsync(factory);

    public async Task DisposeAsync()
    {
        await TeamPerformanceApi.ResetAsync(factory);
        await factory.ReseedOperationsAsync();
    }

    private async Task<(Guid Delivery, Guid Installation)> SeedAsync(HttpClient owner)
    {
        var delivery = await TeamPerformanceApi.NewTeamAsync(owner, "delivery", "فريق التوصيل ألف");
        var installation = await TeamPerformanceApi.NewTeamAsync(owner, "installation", "فريق التركيب باء");
        await TeamPerformanceApi.InsertJobAsync(factory, delivery, "delivery", 0, "2026-02-03", "done", "2026-02-03 10:00:00+03");
        await TeamPerformanceApi.InsertJobAsync(factory, delivery, "delivery", 1, "2026-02-03", "done", "2026-02-02 10:00:00+03");
        await TeamPerformanceApi.InsertJobAsync(factory, delivery, "delivery", 2, "2026-02-03", "done", "2026-02-05 10:00:00+03", rescheduled: 1);
        await TeamPerformanceApi.InsertJobAsync(factory, installation, "installation", 3, "2026-02-04", "done", "2026-02-04 11:00:00+03");
        await TeamPerformanceApi.InsertJobAsync(factory, installation, "installation", 4, "2026-02-05", "failed", failed: 1);
        await factory.ExecuteAsync("UPDATE masterdata.settings SET commission_delivery_per_job = 2, commission_installation_per_job = 5");
        await TeamPerformanceApi.EvictAsync(factory);
        return (delivery, installation);
    }

    private static async Task<byte[]> DownloadAsync(HttpClient client, string query, string format = "xlsx")
    {
        var response = await client.GetAsync($"{TeamPerformanceApi.Report}/export?{query}&format={format}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadAsByteArrayAsync();
    }

    private static int RowOfText(IXLWorksheet sheet, string text, int column = 1) =>
        sheet.RowsUsed().First(r => r.Cell(column).GetString().StartsWith(text, StringComparison.Ordinal)).RowNumber();

    [Fact]
    public async Task S24_15_the_excel_has_two_sheets_right_to_left_a_merged_title_a_frozen_header_a_numeric_percentage_and_subtotal_rows()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        await SeedAsync(owner);

        var response = await owner.GetAsync($"{TeamPerformanceApi.Report}/export?{Query}&format=xlsx");
        var bytes = await response.Content.ReadAsByteArrayAsync();
        using var workbook = DocumentsApi.OpenWorkbook(bytes);

        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal("team-performance-2026-02-01-2026-02-28.xlsx", response.Content.Headers.ContentDisposition!.FileName);
        Assert.Equal(2, workbook.Worksheets.Count);
        var summary = workbook.Worksheet(1);
        var jobs = workbook.Worksheet(2);
        Assert.Equal("الملخّص", summary.Name);
        Assert.Equal("المهمات", jobs.Name);
        Assert.All(new[] { summary, jobs }, sheet =>
        {
            Assert.True(sheet.RightToLeft);
            Assert.Equal(3, sheet.SheetView.SplitRow);
            Assert.True(sheet.AutoFilter.IsEnabled);
            Assert.True(sheet.Cell(1, 1).IsMerged());
            Assert.Equal(XLPageOrientation.Landscape, sheet.PageSetup.PageOrientation);
            Assert.Equal(1, sheet.PageSetup.PagesWide);
        });
        Assert.Contains("أداء الفرق", summary.Cell(1, 1).GetString(), StringComparison.Ordinal);
        Assert.Contains("الفترة: 2026/02/01 - 2026/02/28", summary.Cell(2, 1).GetString(), StringComparison.Ordinal);

        // The header, then the delivery block, its subtotal, the installation block, its subtotal and the grand total.
        Assert.Equal(["الفريق", "النوع", "الأعضاء", "المنجزة", "بالموعد", "نسبة الالتزام", "فشل", "تأجيل", "معدّل/يوم", "التذاكر", "منها بالضمان", "التقييم", "العمولة"],
            Enumerable.Range(1, 13).Select(c => summary.Cell(3, c).GetString()).ToArray());
        var team = RowOfText(summary, "فريق التوصيل ألف");
        Assert.Equal(3, summary.Cell(team, 4).GetDouble());
        Assert.Equal(2, summary.Cell(team, 5).GetDouble());
        Assert.Equal(XLDataType.Number, summary.Cell(team, 6).DataType);
        Assert.Equal(0.667, summary.Cell(team, 6).GetDouble(), 3);
        Assert.Equal("0.0%", summary.Cell(team, 6).Style.NumberFormat.Format);
        Assert.Equal(1, summary.Cell(team, 8).GetDouble());
        Assert.Equal(6.000, summary.Cell(team, 13).GetDouble(), 3);
        Assert.Equal("#,##0.000", summary.Cell(team, 13).Style.NumberFormat.Format);
        Assert.Equal("—", summary.Cell(team, 10).GetString());

        var deliverySubtotal = RowOfText(summary, "إجمالي توصيل");
        var installSubtotal = RowOfText(summary, "إجمالي تركيب");
        var grand = RowOfText(summary, "الإجمالي");
        Assert.StartsWith("SUBTOTAL(9,D", summary.Cell(deliverySubtotal, 4).FormulaA1, StringComparison.Ordinal);
        Assert.StartsWith("SUBTOTAL(9,D", summary.Cell(installSubtotal, 4).FormulaA1, StringComparison.Ordinal);
        Assert.Equal($"SUBTOTAL(9,D4:D{grand - 1})", summary.Cell(grand, 4).FormulaA1);
        Assert.Contains("SUBTOTAL", summary.Cell(grand, 13).FormulaA1, StringComparison.Ordinal);
        Assert.True(deliverySubtotal < installSubtotal && installSubtotal < grand);

        // The jobs sheet lists every job of the period with the on-time mark.
        Assert.Equal(["رقم الطلب", "العميل", "الفريق", "أول موعد", "الموعد الحالي", "تاريخ الإنجاز", "الحالة", "بالموعد", "تأجيل", "فشل"],
            Enumerable.Range(1, 10).Select(c => jobs.Cell(3, c).GetString()).ToArray());
        var listed = jobs.RowsUsed().Where(r => r.RowNumber() > 3 && r.Cell(7).GetString() is "منجزة" or "فاشلة" or "مخطّطة" or "في الطريق").ToList();
        Assert.Equal(5, listed.Count);
        Assert.Equal(3, listed.Count(r => r.Cell(8).GetString() == "✓"));
        Assert.Equal(1, listed.Count(r => r.Cell(8).GetString() == "✗"));
        Assert.Equal(XLDataType.DateTime, listed[0].Cell(4).DataType);
        Assert.Contains("SUBTOTAL", jobs.Cell(listed[^1].RowNumber() + 1, 9).FormulaA1, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_rating_is_a_number_with_a_star_format_and_a_dash_for_a_team_without_reviews()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var (_, installation) = await SeedAsync(owner);
        using var host = factory.CreateHost(configure: builder => builder.ConfigureTestServices(services =>
            services.AddScoped<IReviewStats>(_ => new FakeReviewStats(new TeamReviewStats(installation, 3, 4.5m)))));
        using var client = await factory.SignedInClientAsync(IdentityApi.OwnerEmail, host: host);

        using var workbook = DocumentsApi.OpenWorkbook(await DownloadAsync(client, Query));

        var summary = workbook.Worksheet(1);
        var rated = RowOfText(summary, "فريق التركيب باء");
        var unrated = RowOfText(summary, "فريق التوصيل ألف");
        Assert.Equal(4.5, summary.Cell(rated, 12).GetDouble(), 1);
        Assert.Contains("★", summary.Cell(rated, 12).Style.NumberFormat.Format, StringComparison.Ordinal);
        Assert.Equal("—", summary.Cell(unrated, 12).GetString());
        Assert.Equal(5, summary.Cell(rated, 13).GetDouble(), 3);
    }

    [Fact]
    public async Task S24_7_without_accounting_view_the_excel_and_the_csv_have_no_commission_column()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        await SeedAsync(owner);
        using var plain = AftersalesApi.ClientWith(factory, "delivery.view");

        using var workbook = DocumentsApi.OpenWorkbook(await DownloadAsync(plain, Query));
        var csv = Encoding.UTF8.GetString(await DownloadAsync(plain, Query, "csv"));
        var ownerCsv = Encoding.UTF8.GetString(await DownloadAsync(owner, Query, "csv"));

        var header = Enumerable.Range(1, 14).Select(c => workbook.Worksheet(1).Cell(3, c).GetString()).ToArray();
        Assert.DoesNotContain("العمولة", header);
        Assert.Contains("التقييم", header);
        Assert.DoesNotContain("commission", csv.Split("\r\n")[0], StringComparison.Ordinal);
        Assert.Contains("commission", ownerCsv.Split("\r\n")[0], StringComparison.Ordinal);
        Assert.DoesNotContain("العمولة", workbook.Worksheet(1).Cell(3, 13).GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_csv_has_a_header_and_one_row_per_team_and_the_kind_filter_narrows_the_excel()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        await SeedAsync(owner);

        var csv = Encoding.UTF8.GetString(await DownloadAsync(owner, Query, "csv")).TrimStart('﻿').Split("\r\n");
        using var workbook = DocumentsApi.OpenWorkbook(await DownloadAsync(owner, Query + "&kind=installation"));

        Assert.StartsWith("\"team\",\"kind\"", csv[0], StringComparison.Ordinal);
        Assert.Equal(await factory.CountAsync("SELECT count(*) FROM operations.teams") + 1, csv.Length);
        var summary = workbook.Worksheet(1);
        Assert.Contains("النوع: تركيب", summary.Cell(2, 1).GetString(), StringComparison.Ordinal);
        Assert.DoesNotContain(summary.RowsUsed(), r => r.Cell(2).GetString() == "توصيل");
        Assert.Contains(summary.RowsUsed(), r => r.Cell(1).GetString() == "إجمالي تركيب");
        Assert.DoesNotContain(summary.RowsUsed(), r => r.Cell(1).GetString() == "إجمالي توصيل");
    }

    [Theory]
    [InlineData("from=2026-03-01&to=2026-02-01", "Report.RangeInvalid")]
    [InlineData("from=2026-02-01&to=2026-02-28&format=pdf", "Export.InvalidFormat")]
    public async Task A_bad_period_or_format_is_a_400(string query, string code)
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var response = await owner.GetAsync($"{TeamPerformanceApi.Report}/export?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(code, await OperationsApi.CodeOf(response));
    }
}
