using Microsoft.Extensions.DependencyInjection;
using Rawaq.Application.Abstractions.Files;
using Rawaq.Infrastructure.Messaging;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Operations;
using Rawaq.IntegrationTests.Sales;

namespace Rawaq.IntegrationTests.Files;

/// <summary>S15.19: the daily clean-up soft-deletes the attachments of a deleted owner and removes for good (file and row) the ones deleted more than 30 days ago.</summary>
[Collection(ApiCollection.Name)]
public sealed class FilesCleanupTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => FilesApi.ResetAsync(factory);

    public Task DisposeAsync() => FilesApi.ResetAsync(factory);

    [Fact]
    public async Task S15_19_an_orphan_is_soft_deleted_an_old_delete_is_purged_with_its_file_and_a_recent_one_stays()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var (orderId, _) = await OperationsApi.OrderAtStageAsync(owner, products, 3);
        var job = await OperationsApi.CreateJobOkAsync(owner, OperationsApi.JobBody(orderId, await OperationsApi.TeamAsync(factory, "delivery"), OperationsApi.WorkDay(1)));
        var onJob = await FilesApi.UploadOkAsync(owner, "job", OperationsApi.IdOf(job), FilesApi.Jpeg(20, 20));
        var old = await FilesApi.UploadOkAsync(owner, "order", orderId, FilesApi.Jpeg(20, 20));
        var recent = await FilesApi.UploadOkAsync(owner, "order", orderId, FilesApi.Jpeg(20, 20));
        await FilesApi.DeleteAsync(owner, old);
        await FilesApi.DeleteAsync(owner, recent);
        await factory.ExecuteAsync($"UPDATE files.attachments SET deleted_at = now() - interval '31 days' WHERE id = '{FilesApi.IdOf(old)}'; UPDATE files.attachments SET deleted_at = now() - interval '10 days' WHERE id = '{FilesApi.IdOf(recent)}';");
        var oldKey = await factory.ScalarAsync($"SELECT storage_key FROM files.attachments WHERE id = '{FilesApi.IdOf(old)}'");
        Assert.Equal(System.Net.HttpStatusCode.NoContent, (await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"/api/v1/jobs/{OperationsApi.IdOf(job)}", OperationsApi.Etag(job))).StatusCode);

        var result = await factory.Services.GetRequiredService<DailyTaskRunner>().RunNowAsync("files-cleanup", CancellationToken.None);
        var store = factory.Services.GetRequiredService<IFileStore>();

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Code : string.Empty);
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM files.attachments WHERE id = '{FilesApi.IdOf(onJob)}' AND deleted_at IS NOT NULL"));
        Assert.Equal(0, await factory.CountAsync($"SELECT count(*) FROM files.attachments WHERE id = '{FilesApi.IdOf(old)}'"));
        Assert.Null(await store.OpenReadAsync(oldKey, CancellationToken.None));
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM files.attachments WHERE id = '{FilesApi.IdOf(recent)}'"));
    }
}
