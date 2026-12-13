using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Rawaq.IntegrationTests.Aftersales;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Operations;
using Rawaq.IntegrationTests.Sales;
using Rawaq.IntegrationTests.Surveys;
using SkiaSharp;

namespace Rawaq.IntegrationTests.Files;

/// <summary>S15.1 to S15.10, S15.14, S15.20 and S15.21: uploads from the office (the processing, the types and limits, the permission of the owner, serving, the soft delete, the usage counter, the survey list).</summary>
[Collection(ApiCollection.Name)]
public sealed class AttachmentTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => FilesApi.ResetAsync(factory);

    public Task DisposeAsync() => FilesApi.ResetAsync(factory);

    [Fact]
    public async Task S15_1_a_jpeg_with_exif_is_stored_upright_without_exif_or_gps_and_gets_a_small_thumbnail()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var order = await FilesApi.OrderAsync(owner);

        var uploaded = await FilesApi.UploadOkAsync(owner, "order", order, FilesApi.Jpeg(400, 300, orientation: 6), "C:\\fakepath\\IMG_0042.jpeg");
        var stored = await FilesApi.ContentAsync(owner, FilesApi.IdOf(uploaded));
        var thumbnail = await FilesApi.ContentAsync(owner, FilesApi.IdOf(uploaded), thumbnail: true);
        var described = FilesApi.Describe(stored);

        Assert.Equal("IMG_0042.jpg", uploaded.GetProperty("originalName").GetString());
        Assert.Equal("image/jpeg", uploaded.GetProperty("contentType").GetString());
        Assert.Equal("staff", uploaded.GetProperty("source").GetString());
        Assert.True(uploaded.GetProperty("hasThumbnail").GetBoolean());
        Assert.False(FilesApi.Contains(stored, "Exif"u8));
        Assert.Equal((300, 400, SKEncodedOrigin.TopLeft), (described.Width, described.Height, described.Origin));
        Assert.Equal(300, uploaded.GetProperty("width").GetInt32());
        Assert.True(FilesApi.ColorAt(stored, 150, 40).Red > 200, "the red (left) half is on top after a 90 degree turn");
        Assert.True(FilesApi.ColorAt(stored, 150, 360).Blue > 200, "the blue (right) half is at the bottom");
        var thumb = FilesApi.Describe(thumbnail);
        Assert.True(Math.Max(thumb.Width, thumb.Height) <= 320);
        Assert.Equal(SKEncodedImageFormat.Jpeg, thumb.Format);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(stored)), await factory.ScalarAsync($"SELECT sha256 FROM files.attachments WHERE id = '{FilesApi.IdOf(uploaded)}'"));
    }

    [Fact]
    public async Task S15_2_a_large_photo_is_scaled_to_2560_on_its_longest_side()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var order = await FilesApi.OrderAsync(owner);

        var uploaded = await FilesApi.UploadOkAsync(owner, "order", order, FilesApi.Jpeg(4000, 3000));
        var described = FilesApi.Describe(await FilesApi.ContentAsync(owner, FilesApi.IdOf(uploaded)));

        Assert.Equal((2560, 1920), (described.Width, described.Height));
        Assert.Equal(2560, uploaded.GetProperty("width").GetInt32());
    }

    [Fact]
    public async Task S15_3_a_pdf_document_is_kept_byte_for_byte_and_has_no_thumbnail()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var order = await FilesApi.OrderAsync(owner);
        var pdf = FilesApi.Pdf();

        var uploaded = await FilesApi.UploadOkAsync(owner, "order", order, pdf, "عقد التوريد.PDF", kind: "document");
        var stored = await FilesApi.ContentAsync(owner, FilesApi.IdOf(uploaded));
        var thumbnail = await owner.GetAsync($"{FilesApi.Files}/{FilesApi.IdOf(uploaded)}/thumbnail");

        Assert.Equal(pdf, stored);
        Assert.Equal("application/pdf", uploaded.GetProperty("contentType").GetString());
        Assert.Equal("عقد التوريد.pdf", uploaded.GetProperty("originalName").GetString());
        Assert.False(uploaded.GetProperty("hasThumbnail").GetBoolean());
        Assert.Equal(HttpStatusCode.NotFound, thumbnail.StatusCode);
        Assert.Equal("Attachment.NoThumbnail", await FilesApi.CodeOf(thumbnail));
    }

    [Fact]
    public async Task S15_4_the_type_comes_from_the_bytes_text_heic_and_a_pdf_photo_are_refused()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var order = await FilesApi.OrderAsync(owner);

        var text = await FilesApi.UploadAsync(owner, "order", order, "hello, not an image"u8.ToArray(), "x.jpg");
        var heic = await FilesApi.UploadAsync(owner, "order", order, FilesApi.Heic(), "IMG_1.HEIC", mediaType: "image/heic");
        var pdfPhoto = await FilesApi.UploadAsync(owner, "order", order, FilesApi.Pdf(), "a.pdf", kind: "photo", mediaType: "application/pdf");
        var problem = await IdentityApi.JsonAsync(text);

        Assert.All([text, heic, pdfPhoto], r => Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode));
        Assert.Equal("Attachment.TypeNotAllowed", problem.GetProperty("code").GetString());
        Assert.Equal(["image/jpeg", "image/png", "image/webp"], problem.GetProperty("allowed").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal("Attachment.TypeNotAllowed", await FilesApi.CodeOf(heic));
        Assert.Equal("Attachment.TypeNotAllowed", await FilesApi.CodeOf(pdfPhoto));
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM files.attachments"));
    }

    [Fact]
    public async Task S15_5_a_photo_above_15_mb_is_too_large_and_an_empty_file_is_refused()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var order = await FilesApi.OrderAsync(owner);
        var big = new byte[(15 * 1024 * 1024) + 1];
        FilesApi.Jpeg(10, 10).CopyTo(big, 0);

        var tooLarge = await FilesApi.UploadAsync(owner, "order", order, big);
        var empty = await FilesApi.UploadAsync(owner, "order", order, []);

        Assert.Equal(HttpStatusCode.BadRequest, tooLarge.StatusCode);
        var problem = await IdentityApi.JsonAsync(tooLarge);
        Assert.Equal("Attachment.TooLarge", problem.GetProperty("code").GetString());
        Assert.Equal(15L * 1024 * 1024, problem.GetProperty("maxBytes").GetInt64());
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.Equal("Attachment.Empty", await FilesApi.CodeOf(empty));
    }

    [Fact]
    public async Task S15_6_the_41st_live_photo_is_refused_and_accepted_again_after_a_delete()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var order = await FilesApi.OrderAsync(owner);
        var photo = FilesApi.Jpeg(16, 12);
        JsonElement first = default;
        for (var i = 0; i < 40; i++)
        {
            var uploaded = await FilesApi.UploadOkAsync(owner, "order", order, photo);
            first = i == 0 ? uploaded : first;
        }

        var refused = await FilesApi.UploadAsync(owner, "order", order, photo);
        var document = await FilesApi.UploadAsync(owner, "order", order, FilesApi.Pdf(), "a.pdf", kind: "document");
        Assert.Equal(HttpStatusCode.NoContent, (await FilesApi.DeleteAsync(owner, first)).StatusCode);
        var again = await FilesApi.UploadAsync(owner, "order", order, photo);

        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        var problem = await IdentityApi.JsonAsync(refused);
        Assert.Equal("Attachment.LimitReached", problem.GetProperty("code").GetString());
        Assert.Equal(40, problem.GetProperty("limit").GetInt32());
        Assert.Equal(HttpStatusCode.Created, document.StatusCode);
        Assert.Equal(HttpStatusCode.Created, again.StatusCode);
    }

    [Fact]
    public async Task S15_7_the_permission_is_the_owners_delivery_edit_may_attach_to_a_job_but_not_to_an_order()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var (orderId, _) = await OperationsApi.OrderAtStageAsync(owner, products, 3);
        var team = await OperationsApi.TeamAsync(factory, "delivery");
        var job = await OperationsApi.CreateJobOkAsync(owner, OperationsApi.JobBody(orderId, team, OperationsApi.WorkDay(1)));
        var orderPhoto = await FilesApi.UploadOkAsync(owner, "order", orderId, FilesApi.Jpeg(20, 20));
        using var driver = AftersalesApi.ClientWith(factory, "delivery.view", "delivery.edit");

        var onJob = await FilesApi.UploadAsync(driver, "job", OperationsApi.IdOf(job), FilesApi.Jpeg(20, 20));
        var onOrder = await FilesApi.UploadAsync(driver, "order", orderId, FilesApi.Jpeg(20, 20));
        var readOrder = await driver.GetAsync($"{FilesApi.Files}/{FilesApi.IdOf(orderPhoto)}/content");
        var listOrder = await driver.GetAsync($"{FilesApi.Files}?ownerType=order&ownerId={orderId}");
        var listJob = await FilesApi.ListAsync(driver, "job", OperationsApi.IdOf(job));

        Assert.Equal(HttpStatusCode.Created, onJob.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, onOrder.StatusCode);
        Assert.Equal("Attachment.Forbidden", await FilesApi.CodeOf(onOrder));
        Assert.Equal(HttpStatusCode.Forbidden, readOrder.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, listOrder.StatusCode);
        Assert.Equal(1, listJob.GetArrayLength());
        Assert.Equal("Test User", listJob[0].GetProperty("uploadedByName").GetString());
    }

    [Fact]
    public async Task S15_8_an_unknown_owner_is_404_and_an_unknown_owner_type_is_400()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var missing = await FilesApi.UploadAsync(owner, "order", Guid.NewGuid(), FilesApi.Jpeg(20, 20));
        var unknown = await FilesApi.UploadAsync(owner, "x", Guid.NewGuid(), FilesApi.Jpeg(20, 20));
        var missingList = await owner.GetAsync($"{FilesApi.Files}?ownerType=customer&ownerId={Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal("Attachment.OwnerNotFound", await FilesApi.CodeOf(missing));
        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missingList.StatusCode);
    }

    [Fact]
    public async Task S15_9_the_content_has_a_strong_etag_private_cache_and_304_and_a_download_disposition()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var order = await FilesApi.OrderAsync(owner);
        var uploaded = await FilesApi.UploadOkAsync(owner, "order", order, FilesApi.Jpeg(50, 40), "باب.jpg");
        var url = $"{FilesApi.Files}/{FilesApi.IdOf(uploaded)}/content";

        var first = await owner.GetAsync(url);
        var bytes = await first.Content.ReadAsByteArrayAsync();
        var etag = first.Headers.ETag!;
        using var again = new HttpRequestMessage(HttpMethod.Get, url);
        again.Headers.IfNoneMatch.Add(etag);
        var second = await owner.SendAsync(again);
        var download = await owner.GetAsync(url + "?download=true");

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal("image/jpeg", first.Content.Headers.ContentType!.MediaType);
        Assert.Equal($"\"{Convert.ToHexStringLower(SHA256.HashData(bytes))[..32]}\"", etag.Tag);
        Assert.False(etag.IsWeak);
        Assert.True(first.Headers.CacheControl!.Private);
        Assert.Equal(TimeSpan.FromHours(1), first.Headers.CacheControl.MaxAge);
        Assert.Equal("nosniff", first.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Contains("sandbox", first.Headers.GetValues("Content-Security-Policy").Single(), StringComparison.Ordinal);
        Assert.Equal("inline", first.Content.Headers.ContentDisposition!.DispositionType);
        Assert.Equal(HttpStatusCode.NotModified, second.StatusCode);
        Assert.Equal("attachment", download.Content.Headers.ContentDisposition!.DispositionType);
        Assert.Equal("باب.jpg", download.Content.Headers.ContentDisposition.FileNameStar);
    }

    [Fact]
    public async Task S15_10_a_delete_needs_if_match_is_soft_and_the_file_is_gone_from_the_api()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var order = await FilesApi.OrderAsync(owner);
        var uploaded = await FilesApi.UploadOkAsync(owner, "order", order, FilesApi.Jpeg(30, 30));
        var id = FilesApi.IdOf(uploaded);

        var noIfMatch = await owner.DeleteAsync($"{FilesApi.Files}/{id}");
        var deleted = await FilesApi.DeleteAsync(owner, uploaded);
        var content = await owner.GetAsync($"{FilesApi.Files}/{id}/content");
        var list = await FilesApi.ListAsync(owner, "order", order);

        Assert.Equal((HttpStatusCode)428, noIfMatch.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, content.StatusCode);
        Assert.Equal(0, list.GetArrayLength());
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM files.attachments WHERE id = '{id}' AND deleted_at IS NOT NULL AND deleted_by IS NOT NULL"));
    }

    [Fact]
    public async Task S15_14_an_order_with_a_live_attachment_is_in_use_and_can_go_once_the_attachment_is_deleted()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var order = await FilesApi.OrderAsync(owner);
        var uploaded = await FilesApi.UploadOkAsync(owner, "order", order, FilesApi.Jpeg(30, 30));

        var refused = await OrdersApi.DeleteAsync(owner, order, OrdersApi.Etag(await OrdersApi.GetAsync(owner, order)));
        var problem = await IdentityApi.JsonAsync(refused);
        Assert.Equal(HttpStatusCode.NoContent, (await FilesApi.DeleteAsync(owner, uploaded)).StatusCode);
        var deleted = await OrdersApi.DeleteAsync(owner, order, OrdersApi.Etag(await OrdersApi.GetAsync(owner, order)));

        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Equal("Order.InUse", problem.GetProperty("code").GetString());
        Assert.Contains(problem.GetProperty("usage").EnumerateArray(), u => u.GetProperty("source").GetString() == "attachments" && u.GetProperty("n").GetInt32() == 1);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
    }

    [Fact]
    public async Task S15_20_the_list_of_a_survey_has_its_own_photos_and_those_of_its_openings()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var survey = await SurveysApi.CreateOkAsync(owner, SurveysApi.Body(openings: [SurveysApi.Opening("صالة"), SurveysApi.Opening("غرفة نوم")]));
        var surveyId = SurveysApi.IdOf(survey);
        var opening = survey.GetProperty("openings")[1].GetProperty("id").GetGuid();
        await FilesApi.UploadOkAsync(owner, "survey", surveyId, FilesApi.Jpeg(20, 20));
        await FilesApi.UploadOkAsync(owner, "survey-opening", opening, FilesApi.Jpeg(20, 20));
        await FilesApi.UploadOkAsync(owner, "survey-opening", opening, FilesApi.Pdf(), "مخطط.pdf", kind: "document");

        var all = await FilesApi.ListAsync(owner, "survey", surveyId);
        var photos = await FilesApi.ListAsync(owner, "survey", surveyId, kind: "photo");
        var ofOpening = await FilesApi.ListAsync(owner, "survey-opening", opening);

        Assert.Equal(3, all.GetArrayLength());
        Assert.Equal(["survey", "survey-opening", "survey-opening"], all.EnumerateArray().Select(a => a.GetProperty("ownerType").GetString()));
        Assert.Equal(2, photos.GetArrayLength());
        Assert.Equal(2, ofOpening.GetArrayLength());
        Assert.All(ofOpening.EnumerateArray(), a => Assert.Equal(opening, a.GetProperty("ownerId").GetGuid()));
    }

    [Fact]
    public async Task S15_21_anonymous_is_401_the_settings_need_setup_edit_and_a_limit_of_11_is_refused()
    {
        using var anonymous = factory.CreateBareClient();
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var viewer = AftersalesApi.ClientWith(factory, "setup.view");
        var etag = await IdentityApi.EtagAsync(owner, "/api/v1/settings");

        var list = await anonymous.GetAsync($"{FilesApi.Files}?ownerType=order&ownerId={Guid.NewGuid()}");
        var upload = await FilesApi.UploadAsync(anonymous, "order", Guid.NewGuid(), FilesApi.Jpeg(10, 10));
        var forbidden = await IdentityApi.SendAsync(viewer, HttpMethod.Put, "/api/v1/settings/files", etag, new { requireDeliverySignature = true, requireInstallationSignature = false, publicPhotoLimit = 3 });
        var invalid = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/files", etag, new { requireDeliverySignature = true, requireInstallationSignature = false, publicPhotoLimit = 11 });
        var saved = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/files", etag, new { requireDeliverySignature = true, requireInstallationSignature = false, publicPhotoLimit = 3 });
        var body = await IdentityApi.JsonAsync(saved);

        Assert.Equal(HttpStatusCode.Unauthorized, list.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, upload.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal("Settings.FilesInvalid", await FilesApi.CodeOf(invalid));
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.True(body.GetProperty("files").GetProperty("requireDeliverySignature").GetBoolean());
        Assert.Equal(3, body.GetProperty("files").GetProperty("publicPhotoLimit").GetInt32());
    }
}
