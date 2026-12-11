using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Surveys;

/// <summary>
/// Writes the sample survey sheets the owner looks at (docs/modules/samples) from the real API. It does nothing unless <c>RAWAQ_SAMPLES_DIR</c> names a folder:
/// <c>RAWAQ_SAMPLES_DIR=docs/modules/samples dotnet test --filter SurveySampleTests</c>.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class SurveySampleTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => SurveysApi.ResetAsync(factory);

    public Task DisposeAsync() => SurveysApi.ResetAsync(factory);

    [Fact]
    public async Task Write_the_sample_survey_sheets_when_asked()
    {
        if (Environment.GetEnvironmentVariable("RAWAQ_SAMPLES_DIR") is not { Length: > 0 } folder)
        {
            return;
        }

        Directory.CreateDirectory(folder);
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var (plain, modern, glass) = await SurveysApi.ProductsAsync(owner);
        var team = Guid.Parse(await factory.ScalarAsync("SELECT id FROM operations.teams ORDER BY name LIMIT 1"));
        object[] openings =
        [
            SurveysApi.Opening("المدخل الرئيسي", 110, 240, "double", glass, "white", 1, 25, "باب رئيسي بزجاج"),
            SurveysApi.Opening("غرفة نوم 1", 90, 210, "left-in", plain, "oak"),
            SurveysApi.Opening("غرفة نوم 2", 90, 210, "right-in", plain, "oak"),
            SurveysApi.Opening("غرفة نوم 3", 90, 210, "left-out", plain, "oak", 2, 20, "بحاجة لتركيب فريم جديد"),
            SurveysApi.Opening("المطبخ", 100, 220, "sliding", modern, "black", 1, 15),
            SurveysApi.Opening("حمام الماستر", 80, 200, "right-out", plain, "white"),
            SurveysApi.Opening("المخزن", 301, 305, "right-in", null, null, 1, null, "المقاس خارج حدود الإعدادات، يحتاج مراجعة"),
        ];
        var draft = await SurveysApi.CreateOkAsync(owner, SurveysApi.Body(openings, name: "عبدالله الصباح", address: "قطعة 4، شارع 12، منزل 7 — القرين", city: "مبارك الكبير", teamId: team, notes: "العميل يفضّل التركيب بعد الظهر."));
        await Save(folder, "survey-draft-ar.pdf", await SurveysApi.PdfAsync(owner, SurveysApi.IdOf(draft)));
        await Save(folder, "survey-draft-en.pdf", await SurveysApi.PdfAsync(owner, SurveysApi.IdOf(draft), "en"));

        var fixedOpenings = openings.Take(6).ToArray();
        var survey = await SurveysApi.UpdateAsync(owner, draft, SurveysApi.Body(fixedOpenings, name: "عبدالله الصباح", address: "قطعة 4، شارع 12، منزل 7 — القرين", city: "مبارك الكبير", teamId: team));
        var current = await SurveysApi.GetAsync(owner, SurveysApi.IdOf(draft));
        Assert.True(survey.IsSuccessStatusCode);
        var submitted = await SurveysApi.SubmitAsync(owner, current);
        await Save(folder, "survey-submitted-ar.pdf", await SurveysApi.PdfAsync(owner, SurveysApi.IdOf(submitted)));
        var (_, _) = await SurveysApi.ConvertAsync(owner, submitted);
        await Save(folder, "survey-converted-ar.pdf", await SurveysApi.PdfAsync(owner, SurveysApi.IdOf(submitted)));
    }

    private static async Task Save(string folder, string name, HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, name);
        await File.WriteAllBytesAsync(Path.Combine(folder, name), await response.Content.ReadAsByteArrayAsync());
    }
}
