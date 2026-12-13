using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Rawaq.IntegrationTests.Documents;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Sales;

namespace Rawaq.IntegrationTests.Projects;

/// <summary>S20.1 to S20.10 and S20.20: the contract projects, their phases, the retention and the events.</summary>
[Collection(ApiCollection.Name)]
public sealed class ProjectTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => ProjectsApi.ResetAsync(factory);

    public Task DisposeAsync() => ProjectsApi.ResetAsync(factory);

    private Task<HttpClient> OwnerAsync() => factory.SignedInClientAsync(IdentityApi.OwnerEmail);

    private static string Year() => OrdersApi.Today()[..4];

    [Fact]
    public async Task S20_1_a_project_takes_the_default_retention_of_the_contractor_and_the_first_number()
    {
        using var owner = await OwnerAsync();
        var terms = await owner.PutAsJsonAsync($"/api/v1/customers/{ProjectsApi.Customer()}/contractor/terms", new { discountPercent = 8, defaultRetentionPercent = 10, paymentTermsDays = 30 });

        var project = await ProjectsApi.CreateOkAsync(owner, ProjectsApi.Body(ProjectsApi.Customer()));

        Assert.Equal(HttpStatusCode.Created, terms.StatusCode);
        Assert.Equal(10m, project.GetProperty("retention").GetProperty("percent").GetDecimal());
        Assert.Equal(12, project.GetProperty("retention").GetProperty("months").GetInt32());
        Assert.Equal($"PRJ-{Year()}-001", project.GetProperty("no").GetString());
        Assert.Equal("active", project.GetProperty("status").GetString());
    }

    [Fact]
    public async Task S20_2_an_unknown_customer_is_422_and_a_retention_of_25_is_400()
    {
        using var owner = await OwnerAsync();

        var unknown = await ProjectsApi.CreateAsync(owner, ProjectsApi.Body(Guid.NewGuid()));
        var tooHigh = await ProjectsApi.CreateAsync(owner, ProjectsApi.Body(ProjectsApi.Customer(), retentionPercent: 25));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, unknown.StatusCode);
        Assert.Equal("Project.CustomerNotFound", await IdentityApi.CodeAsync(unknown));
        Assert.Equal(HttpStatusCode.BadRequest, tooHigh.StatusCode);
        var problem = await IdentityApi.JsonAsync(tooHigh);
        Assert.Equal("Project.Invalid", problem.GetProperty("code").GetString());
        Assert.Contains("retentionPercent", problem.GetProperty("failedRules").EnumerateArray().Select(r => r.GetString()));
    }

    [Fact]
    public async Task S20_3_an_order_of_another_customer_is_422_and_a_phase_without_a_project_is_400()
    {
        using var owner = await OwnerAsync();
        var products = await OrdersApi.ProductsAsync(owner);
        var project = await ProjectsApi.CreateOkAsync(owner, ProjectsApi.Body(ProjectsApi.Customer()));

        var other = OrdersApi.Draft(ProjectsApi.Customer(2), [OrdersApi.Item(products.Plain, 1, 50m)]);
        other["projectId"] = ProjectsApi.IdOf(project);
        var mismatch = await OrdersApi.CreateAsync(owner, other);
        var phaseOnly = OrdersApi.Draft(ProjectsApi.Customer(), [OrdersApi.Item(products.Plain, 1, 50m)]);
        phaseOnly["phase"] = "الطابق 3";
        var noProject = await OrdersApi.CreateAsync(owner, phaseOnly);
        var ok = await ProjectsApi.OrderAsync(owner, products, ProjectsApi.Customer(), ProjectsApi.IdOf(project), 50m, "الطابق 1");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, mismatch.StatusCode);
        Assert.Equal("Order.ProjectCustomerMismatch", await IdentityApi.CodeAsync(mismatch));
        Assert.Equal(HttpStatusCode.BadRequest, noProject.StatusCode);
        Assert.Equal("Order.PhaseWithoutProject", await IdentityApi.CodeAsync(noProject));
        Assert.Equal("الطابق 1", ok.GetProperty("phase").GetString());
        Assert.Equal(ProjectsApi.IdOf(project), ok.GetProperty("project").GetProperty("id").GetGuid());
        var list = await OrdersApi.ListAsync(owner, $"pageSize=200&projectId={ProjectsApi.IdOf(project)}");
        Assert.Single(list.GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task S20_4_an_order_for_a_closed_project_is_409()
    {
        using var owner = await OwnerAsync();
        var products = await OrdersApi.ProductsAsync(owner);
        var project = await ProjectsApi.CreateOkAsync(owner, ProjectsApi.Body(ProjectsApi.Customer()));
        await factory.ExecuteAsync($"UPDATE sales.contract_projects SET status = 'closed', handed_over_on = current_date WHERE id = '{ProjectsApi.IdOf(project)}'");
        var body = OrdersApi.Draft(ProjectsApi.Customer(), [OrdersApi.Item(products.Plain, 1, 50m)]);
        body["projectId"] = ProjectsApi.IdOf(project);

        var response = await OrdersApi.CreateAsync(owner, body);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Project.Closed", await IdentityApi.CodeAsync(response));
    }

    private async Task<(HttpClient Owner, JsonElement Project)> ThreeOrdersAsync()
    {
        var owner = await OwnerAsync();
        var products = await OrdersApi.ProductsAsync(owner);
        var project = await ProjectsApi.CreateOkAsync(owner, ProjectsApi.Body(ProjectsApi.Customer(), retentionPercent: 10));
        var id = ProjectsApi.IdOf(project);
        await ProjectsApi.InvoiceAsync(owner, await ProjectsApi.OrderAsync(owner, products, ProjectsApi.Customer(), id, 1000m, "الطابق 1"));
        await ProjectsApi.InvoiceAsync(owner, await ProjectsApi.OrderAsync(owner, products, ProjectsApi.Customer(), id, 500m, "الطابق 2"));
        await ProjectsApi.OrderAsync(owner, products, ProjectsApi.Customer(), id, 300m, "الطابق 3");
        return (owner, await ProjectsApi.GetAsync(owner, id));
    }

    [Fact]
    public async Task S20_5_the_retention_is_a_percentage_of_the_invoiced_total_only()
    {
        var (owner, project) = await ThreeOrdersAsync();
        using var _ = owner;

        Assert.Equal(1500m, project.GetProperty("invoiced").GetDecimal());
        Assert.Equal(150m, project.GetProperty("retention").GetProperty("held").GetDecimal());
        Assert.Equal(1800m, project.GetProperty("total").GetDecimal());
        Assert.Equal(3, project.GetProperty("orders").GetArrayLength());
        var row = (await IdentityApi.JsonAsync(await owner.GetAsync($"{ProjectsApi.Projects}?customerId={ProjectsApi.Customer()}"))).GetProperty("items")[0];
        Assert.Equal(150m, row.GetProperty("retentionHeld").GetDecimal());
        Assert.Equal(3, row.GetProperty("ordersCount").GetInt32());
    }

    [Fact]
    public async Task S20_6_a_handover_in_the_future_is_400_and_a_valid_one_sets_the_retention_due_date()
    {
        using var owner = await OwnerAsync();
        var project = await ProjectsApi.CreateOkAsync(owner, ProjectsApi.Body(ProjectsApi.Customer(), retentionPercent: 10));
        var id = ProjectsApi.IdOf(project);

        var future = await ProjectsApi.PostAsync(owner, id, "handover", ProjectsApi.Etag(project), new { on = OrdersApi.DaysFromToday(1) });
        var handed = await ProjectsApi.PostAsync(owner, id, "handover", ProjectsApi.Etag(project), new { on = OrdersApi.Today() });
        var body = await IdentityApi.JsonAsync(handed);
        var again = await ProjectsApi.PostAsync(owner, id, "handover", OrdersApi.EtagOf(handed), new { on = OrdersApi.Today() });

        Assert.Equal(HttpStatusCode.BadRequest, future.StatusCode);
        Assert.Equal("Project.HandoverInFuture", await IdentityApi.CodeAsync(future));
        Assert.Equal("handed-over", body.GetProperty("status").GetString());
        var expectedDue = DateOnly.ParseExact(OrdersApi.Today(), "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture).AddMonths(12).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal(expectedDue, body.GetProperty("retention").GetProperty("dueOn").GetString());
        Assert.Equal("Project.NotActive", await IdentityApi.CodeAsync(again));
    }

    [Fact]
    public async Task S20_7_the_retention_is_released_once_and_early_only_when_asked()
    {
        var (owner, project) = await ThreeOrdersAsync();
        using var _ = owner;
        var id = ProjectsApi.IdOf(project);
        var handed = await ProjectsApi.PostAsync(owner, id, "handover", ProjectsApi.Etag(project), new { on = OrdersApi.Today() });

        var early = await ProjectsApi.PostAsync(owner, id, "release-retention", OrdersApi.EtagOf(handed), new { on = OrdersApi.Today() });
        var released = await ProjectsApi.PostAsync(owner, id, "release-retention", OrdersApi.EtagOf(handed), new { on = OrdersApi.Today(), early = true });
        var retention = (await IdentityApi.JsonAsync(released)).GetProperty("retention");
        var twice = await ProjectsApi.PostAsync(owner, id, "release-retention", OrdersApi.EtagOf(released), new { on = OrdersApi.Today(), early = true });

        Assert.Equal(HttpStatusCode.Conflict, early.StatusCode);
        Assert.Equal("Project.RetentionNotDue", await IdentityApi.CodeAsync(early));
        Assert.Equal(150m, retention.GetProperty("releasedAmount").GetDecimal());
        Assert.Equal(OrdersApi.Today(), retention.GetProperty("releasedOn").GetString());
        Assert.Equal(0m, retention.GetProperty("held").GetDecimal());
        Assert.Equal(HttpStatusCode.Conflict, twice.StatusCode);
        Assert.Equal("Project.RetentionAlreadyReleased", await IdentityApi.CodeAsync(twice));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM crm.activities WHERE kind = 'project' AND text LIKE '%محتجزات%'"));
    }

    [Fact]
    public async Task S20_8_releasing_the_retention_needs_accounting_create()
    {
        using var owner = await OwnerAsync();
        var project = await ProjectsApi.CreateOkAsync(owner, ProjectsApi.Body(ProjectsApi.Customer(), retentionPercent: 5));
        var handed = await ProjectsApi.PostAsync(owner, ProjectsApi.IdOf(project), "handover", ProjectsApi.Etag(project), new { on = OrdersApi.Today() });
        var editorId = Guid.CreateVersion7();
        factory.Permissions.Grant(editorId, "orders.edit");
        factory.Permissions.Grant(editorId, "orders.view");
        using var editor = factory.ClientFor(editorId);

        var denied = await ProjectsApi.PostAsync(editor, ProjectsApi.IdOf(project), "release-retention", OrdersApi.EtagOf(handed), new { on = OrdersApi.Today(), early = true });

        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
    }

    [Fact]
    public async Task S20_9_a_project_with_an_order_in_production_does_not_close()
    {
        using var owner = await OwnerAsync();
        var products = await OrdersApi.ProductsAsync(owner);
        var project = await ProjectsApi.CreateOkAsync(owner, ProjectsApi.Body(ProjectsApi.Customer(), retentionPercent: 0));
        var id = ProjectsApi.IdOf(project);
        await ProjectsApi.OrderAsync(owner, products, ProjectsApi.Customer(), id, 100m, "الطابق 1");
        var fresh = await ProjectsApi.GetAsync(owner, id);
        var handed = await ProjectsApi.PostAsync(owner, id, "handover", ProjectsApi.Etag(fresh), new { on = OrdersApi.Today() });

        var response = await ProjectsApi.PostAsync(owner, id, "close", OrdersApi.EtagOf(handed));
        var problem = await IdentityApi.JsonAsync(response);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Project.CannotClose", problem.GetProperty("code").GetString());
        Assert.Contains("orders", problem.GetProperty("reasons").EnumerateArray().Select(r => r.GetString()));
    }

    [Fact]
    public async Task S20_10_a_project_with_an_order_is_not_deleted_and_an_empty_one_is()
    {
        using var owner = await OwnerAsync();
        var products = await OrdersApi.ProductsAsync(owner);
        var used = await ProjectsApi.CreateOkAsync(owner, ProjectsApi.Body(ProjectsApi.Customer(), "مشروع مستعمل"));
        await ProjectsApi.OrderAsync(owner, products, ProjectsApi.Customer(), ProjectsApi.IdOf(used), 100m);
        var usedNow = await ProjectsApi.GetAsync(owner, ProjectsApi.IdOf(used));
        var empty = await ProjectsApi.CreateOkAsync(owner, ProjectsApi.Body(ProjectsApi.Customer(), "مشروع فاضي"));

        var refused = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"{ProjectsApi.Projects}/{ProjectsApi.IdOf(used)}", ProjectsApi.Etag(usedNow));
        var deleted = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"{ProjectsApi.Projects}/{ProjectsApi.IdOf(empty)}", ProjectsApi.Etag(empty));

        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        var problem = await IdentityApi.JsonAsync(refused);
        Assert.Equal("Project.InUse", problem.GetProperty("code").GetString());
        Assert.Equal("orders", problem.GetProperty("usage")[0].GetProperty("source").GetString());
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
    }

    [Fact]
    public async Task S20_20_a_payment_on_an_order_of_a_project_updates_the_project_and_sends_its_event()
    {
        using var owner = await OwnerAsync();
        var products = await OrdersApi.ProductsAsync(owner);
        var project = await ProjectsApi.CreateOkAsync(owner, ProjectsApi.Body(ProjectsApi.Customer(), retentionPercent: 10));
        var id = ProjectsApi.IdOf(project);
        var order = await ProjectsApi.OrderAsync(owner, products, ProjectsApi.Customer(), id, 200m, "الطابق 1");
        var cached = await ProjectsApi.GetAsync(owner, id);
        await factory.DrainOutboxAsync();
        await using var stream = await SseClient.ConnectAsync(owner);

        var paid = await OrdersApi.PayAsync(owner, OrdersApi.IdOf(order), OrdersApi.Etag(order), 50m);
        await factory.DrainOutboxAsync();
        var topics = new List<string>();
        for (var i = 0; i < 3; i++)
        {
            var change = (await stream.NextOfTypeAsync("change")).Json;
            topics.Add(change.GetProperty("topic").GetString() + "/" + change.GetProperty("action").GetString());
        }

        var fresh = await ProjectsApi.GetAsync(owner, id);
        Assert.Equal(HttpStatusCode.Created, paid.StatusCode);
        Assert.Contains("projects/updated", topics);
        Assert.Equal(0m, cached.GetProperty("paid").GetDecimal());
        Assert.Equal(50m, fresh.GetProperty("paid").GetDecimal());
        Assert.Equal(150m, fresh.GetProperty("due").GetDecimal());
        Assert.NotEqual(ProjectsApi.Etag(cached), ProjectsApi.Etag(fresh));
    }
}
