using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Rawaq.IntegrationTests.Aftersales;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Operations;
using Rawaq.IntegrationTests.Sales;

namespace Rawaq.IntegrationTests.Files;

/// <summary>S15.11 to S15.13: signatures (who, when, a blank pad, where they can go), deleting one needs the owner's delete permission, and the setting that makes a done job need the customer's signature.</summary>
[Collection(ApiCollection.Name)]
public sealed class SignatureTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => FilesApi.ResetAsync(factory);

    public Task DisposeAsync() => FilesApi.ResetAsync(factory);

    private async Task<(HttpClient Owner, JsonElement Job)> JobAsync(string kind)
    {
        var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var (orderId, _) = await OperationsApi.OrderAtStageAsync(owner, products, kind == "installation" ? 4 : 3);
        var team = await OperationsApi.TeamAsync(factory, kind);
        return (owner, await OperationsApi.CreateJobOkAsync(owner, OperationsApi.JobBody(orderId, team, OperationsApi.WorkDay(1))));
    }

    [Fact]
    public async Task S15_11_a_customer_signature_keeps_the_signer_and_the_server_time_and_a_blank_pad_a_jpeg_or_a_customer_owner_are_refused()
    {
        var (owner, job) = await JobAsync("delivery");
        using var _ = owner;
        var jobId = OperationsApi.IdOf(job);
        var before = DateTimeOffset.UtcNow.AddSeconds(-5);

        var signed = await FilesApi.SignAsync(owner, "job", jobId, FilesApi.Pad(), " منى الحربي ");
        var body = await IdentityApi.JsonAsync(signed);
        var blank = await FilesApi.SignAsync(owner, "job", jobId, FilesApi.Pad(blank: true));
        var jpeg = await FilesApi.SignAsync(owner, "job", jobId, FilesApi.Jpeg(300, 100));
        var onCustomer = await FilesApi.SignAsync(owner, "customer", Rawaq.Infrastructure.Seeding.CrmSeedCatalog.CustomerId(1), FilesApi.Pad());
        var noName = await FilesApi.SignAsync(owner, "job", jobId, FilesApi.Pad(), "م");

        Assert.Equal(HttpStatusCode.Created, signed.StatusCode);
        Assert.Equal("signature", body.GetProperty("kind").GetString());
        Assert.Equal("image/png", body.GetProperty("contentType").GetString());
        Assert.Equal("منى الحربي", body.GetProperty("signer").GetProperty("name").GetString());
        Assert.Equal("customer", body.GetProperty("signer").GetProperty("role").GetString());
        Assert.InRange(body.GetProperty("signer").GetProperty("signedAt").GetDateTimeOffset(), before, DateTimeOffset.UtcNow.AddSeconds(5));
        Assert.Equal((HttpStatusCode.BadRequest, "Attachment.SignatureEmpty"), (blank.StatusCode, await FilesApi.CodeOf(blank)));
        Assert.Equal((HttpStatusCode.BadRequest, "Attachment.TypeNotAllowed"), (jpeg.StatusCode, await FilesApi.CodeOf(jpeg)));
        Assert.Equal((HttpStatusCode.BadRequest, "Attachment.Invalid"), (onCustomer.StatusCode, await FilesApi.CodeOf(onCustomer)));
        Assert.Equal((HttpStatusCode.BadRequest, "Attachment.Invalid"), (noName.StatusCode, await FilesApi.CodeOf(noName)));
        Assert.Equal(1, (await FilesApi.ListAsync(owner, "job", jobId, "signature")).GetArrayLength());
    }

    [Fact]
    public async Task S15_12_deleting_a_signature_needs_the_owners_delete_permission()
    {
        var (owner, job) = await JobAsync("delivery");
        using var _ = owner;
        var jobId = OperationsApi.IdOf(job);
        var signature = await IdentityApi.JsonAsync(await FilesApi.SignAsync(owner, "job", jobId, FilesApi.Pad()));
        var photo = await FilesApi.UploadOkAsync(owner, "job", jobId, FilesApi.Jpeg(20, 20));
        using var editor = AftersalesApi.ClientWith(factory, "delivery.view", "delivery.edit");
        using var manager = AftersalesApi.ClientWith(factory, "delivery.view", "delivery.edit", "delivery.delete");

        var refused = await FilesApi.DeleteAsync(editor, signature);
        var photoDeleted = await FilesApi.DeleteAsync(editor, photo);
        var deleted = await FilesApi.DeleteAsync(manager, signature);

        Assert.Equal((HttpStatusCode.Forbidden, "Attachment.Forbidden"), (refused.StatusCode, await FilesApi.CodeOf(refused)));
        Assert.Equal(HttpStatusCode.NoContent, photoDeleted.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
    }

    [Fact]
    public async Task S15_13_with_the_setting_on_an_installation_job_is_done_only_after_a_customer_signature_and_a_delivery_job_is_not_affected()
    {
        await FilesApi.SetAsync(factory, "require_installation_signature = true");
        var (owner, installation) = await JobAsync("installation");
        using var _ = owner;
        var (otherOwner, delivery) = await JobAsync("delivery");
        using var __ = otherOwner;

        var refused = await OperationsApi.StatusAsync(owner, installation, "done");
        var technician = await FilesApi.SignAsync(owner, "job", OperationsApi.IdOf(installation), FilesApi.Pad(), "سامي الفني", "technician");
        var stillRefused = await OperationsApi.StatusAsync(owner, installation, "done");
        var customer = await FilesApi.SignAsync(owner, "job", OperationsApi.IdOf(installation), FilesApi.Pad());
        var done = await OperationsApi.StatusAsync(owner, installation, "done");
        var deliveryDone = await OperationsApi.StatusAsync(owner, delivery, "done");

        Assert.Equal((HttpStatusCode.Conflict, "Job.SignatureRequired"), (refused.StatusCode, await FilesApi.CodeOf(refused)));
        Assert.Equal(HttpStatusCode.Created, technician.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, stillRefused.StatusCode);
        Assert.Equal(HttpStatusCode.Created, customer.StatusCode);
        Assert.True(done.IsSuccessStatusCode, await done.Content.ReadAsStringAsync());
        Assert.True(deliveryDone.IsSuccessStatusCode, await deliveryDone.Content.ReadAsStringAsync());
        Assert.Equal("done", (await OperationsApi.JobAsync(owner, OperationsApi.IdOf(installation))).GetProperty("status").GetString());
    }
}
