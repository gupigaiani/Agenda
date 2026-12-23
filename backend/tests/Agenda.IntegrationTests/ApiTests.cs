using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Agenda.Application;
using Agenda.Domain;
using Agenda.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static Agenda.IntegrationTests.AgendaFixture;

namespace Agenda.IntegrationTests;

public sealed class ApiTests(AgendaFixture fixture) : IClassFixture<AgendaFixture>
{
    private static ContactInput Input(string email = "ana@example.com") => new(" Ana Silva ", email, "(11) 99999-1234");
    private static async Task<ContactDto> Create(HttpClient client, ContactInput? input = null)
    {
        var response = await Send(client, HttpMethod.Post, "/api/contacts", input ?? Input());
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        return (await response.Content.ReadFromJsonAsync<ContactDto>())!;
    }

    [Fact]
    public async Task Crud_roundtrip_normalizes_persists_and_deletes()
    {
        using var client = await fixture.RegisteredClient();
        var created = await Create(client, Input(" ANA@EXAMPLE.COM "));
        Assert.Equal("Ana Silva", created.Name);
        Assert.Equal("ana@example.com", created.Email);
        Assert.Equal("11999991234", created.Phone);
        Assert.Equal(created, await client.GetFromJsonAsync<ContactDto>($"/api/contacts/{created.Id}"));
        var update = await Send(client, HttpMethod.Put, $"/api/contacts/{created.Id}", new ContactInput("Beatriz", "bea@example.com", "(21) 3333-4444"));
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        var updated = (await update.Content.ReadFromJsonAsync<ContactDto>())!;
        Assert.Equal(created.CreatedAt, updated.CreatedAt);
        Assert.Equal("Beatriz", updated.Name);
        Assert.Equal("2133334444", updated.Phone);
        Assert.Equal(HttpStatusCode.NoContent, (await Send(client, HttpMethod.Delete, $"/api/contacts/{created.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/contacts/{created.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(client, HttpMethod.Delete, $"/api/contacts/{created.Id}")).StatusCode);
    }

    [Fact]
    public async Task Duplicate_email_is_case_insensitive_and_scoped_to_owner()
    {
        using var owner = await fixture.RegisteredClient();
        using var other = await fixture.RegisteredClient();
        var created = await Create(owner);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(owner, HttpMethod.Post, "/api/contacts", Input("ANA@EXAMPLE.COM"))).StatusCode);
        await Create(other);
        Assert.Equal(HttpStatusCode.OK, (await Send(owner, HttpMethod.Put, $"/api/contacts/{created.Id}", Input())).StatusCode);
        var second = await Create(owner, Input("second@example.com"));
        Assert.Equal(HttpStatusCode.Conflict, (await Send(owner, HttpMethod.Put, $"/api/contacts/{second.Id}", Input())).StatusCode);
    }

    [Fact]
    public async Task Owner_isolation_applies_to_list_read_update_delete_and_history()
    {
        using var owner = await fixture.RegisteredClient();
        using var other = await fixture.RegisteredClient();
        var contact = await Create(owner);
        Assert.Empty((await other.GetFromJsonAsync<Page<ContactDto>>("/api/contacts"))!.Items);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/contacts/{contact.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(other, HttpMethod.Put, $"/api/contacts/{contact.Id}", Input())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(other, HttpMethod.Delete, $"/api/contacts/{contact.Id}")).StatusCode);
        Assert.Empty((await other.GetFromJsonAsync<AuditDto[]>($"/api/contacts/{contact.Id}/history"))!);
        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync($"/api/contacts/{contact.Id}")).StatusCode);
    }

    [Fact]
    public async Task Anonymous_requests_are_rejected_and_missing_csrf_cannot_mutate()
    {
        using var anonymous = fixture.Client();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/contacts")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(anonymous, HttpMethod.Post, "/api/contacts", Input())).StatusCode);
        using var owner = await fixture.RegisteredClient();
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync("/api/contacts", Input())).StatusCode);
        Assert.Empty((await owner.GetFromJsonAsync<Page<ContactDto>>("/api/contacts"))!.Items);
    }

    [Fact]
    public async Task Validation_returns_field_errors_and_rejects_invalid_query()
    {
        using var client = await fixture.RegisteredClient();
        var response = await Send(client, HttpMethod.Post, "/api/contacts", new ContactInput("A", "invalid", "123"));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(problem.GetProperty("errors").TryGetProperty("Name", out _));
        Assert.True(problem.GetProperty("errors").TryGetProperty("Email", out _));
        Assert.True(problem.GetProperty("errors").TryGetProperty("Phone", out _));
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/contacts?page=0&pageSize=101&sort=sql")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(client, HttpMethod.Post, "/api/contacts", new { })).StatusCode);
    }

    [Fact]
    public async Task Search_supports_name_email_formatted_phone_pagination_and_sort()
    {
        using var client = await fixture.RegisteredClient();
        await Create(client, new("Zoe", "zoe@example.com", "(21) 3333-4444"));
        await Create(client, new("Ana Silva", "ana@example.com", "(11) 99999-1234"));
        await Create(client, new("Bruno", "bruno@example.com", "(31) 3333-4444"));
        var page = (await client.GetFromJsonAsync<Page<ContactDto>>("/api/contacts?page=2&pageSize=1&sort=name"))!;
        Assert.Equal(3, page.Total);
        Assert.Equal("Bruno", Assert.Single(page.Items).Name);
        Assert.Equal("Zoe", Assert.Single((await client.GetFromJsonAsync<Page<ContactDto>>("/api/contacts?sort=email&descending=true&pageSize=1"))!.Items).Name);
        foreach (var search in new[] { "ANA", "ana@", "(11) 99999-1234" })
            Assert.Equal("Ana Silva", Assert.Single((await client.GetFromJsonAsync<Page<ContactDto>>($"/api/contacts?search={Uri.EscapeDataString(search)}"))!.Items).Name);
    }

    [Fact]
    public async Task Identity_register_login_logout_and_lockout_work()
    {
        using var client = fixture.Client();
        var email = $"auth-{Guid.NewGuid():N}@example.com";
        var weak = await Send(client, HttpMethod.Post, "/api/auth/register", new { email, password = "password" });
        Assert.Equal(HttpStatusCode.BadRequest, weak.StatusCode);
        var registered = await Send(client, HttpMethod.Post, "/api/auth/register", new { email, password = "Strong123!" });
        Assert.Equal(HttpStatusCode.Created, registered.StatusCode);
        Assert.Contains(registered.Headers.GetValues("Set-Cookie"), x => x.Contains("agenda.session=") && x.Contains("httponly", StringComparison.OrdinalIgnoreCase) && x.Contains("samesite=strict", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Send(client, HttpMethod.Post, "/api/auth/logout")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(client, HttpMethod.Post, "/api/auth/login", new { email, password = "Strong123!" })).StatusCode);
        await Send(client, HttpMethod.Post, "/api/auth/logout");
        for (var i = 0; i < 5; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await Send(client, HttpMethod.Post, "/api/auth/login", new { email, password = "Wrong123!" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(client, HttpMethod.Post, "/api/auth/login", new { email, password = "Strong123!" })).StatusCode);
    }

    [Fact]
    public async Task Real_broker_delivers_all_changes_and_consumer_deduplicates()
    {
        using var client = await fixture.RegisteredClient();
        var created = await Create(client);
        await Send(client, HttpMethod.Put, $"/api/contacts/{created.Id}", Input("updated@example.com"));
        await Send(client, HttpMethod.Delete, $"/api/contacts/{created.Id}");
        AuditDto[] history = [];
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        while (!timeout.IsCancellationRequested)
        {
            history = (await client.GetFromJsonAsync<AuditDto[]>($"/api/contacts/{created.Id}/history"))!;
            if (history.Length == 3) break;
            await Task.Delay(300, timeout.Token);
        }
        Assert.Equal(new[] { "created", "deleted", "updated" }, history.Select(x => x.Action).Order().ToArray());
        using var scope = fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AgendaDbContext>();
        var entry = await db.Audit.SingleAsync(x => x.EventId == history[0].EventId);
        var message = new ContactChanged(entry.EventId, entry.ContactId, entry.OwnerId, entry.Action, entry.OccurredAt);
        var consumer = scope.ServiceProvider.GetRequiredService<AuditConsumer>();
        await consumer.Consume(message, default);
        await consumer.Consume(message, default);
        Assert.Equal(3, await db.Audit.CountAsync(x => x.ContactId == created.Id));
        var ids = history.Select(x => x.EventId).ToArray();
        Assert.Equal(3, await db.Outbox.CountAsync(x => x.PublishedAt != null && ids.Contains(x.Id)));
    }

    [Fact]
    public async Task Database_constraint_prevents_duplicates_and_rolls_back_outbox_atomically()
    {
        using var client = await fixture.RegisteredClient();
        var created = await Create(client);
        using var scope = fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AgendaDbContext>();
        var ownerId = (await db.Contacts.SingleAsync(x => x.Id == created.Id)).OwnerId;
        var duplicate = Contact.Create(ownerId, "Duplicate", created.Email, created.Phone, DateTimeOffset.UtcNow);
        var eventId = Guid.NewGuid();
        var repository = new ContactRepository(db);
        repository.Add(duplicate);
        repository.Enqueue(new(eventId, duplicate.Id, ownerId, "created", duplicate.CreatedAt));
        await Assert.ThrowsAsync<ConflictException>(() => repository.Save(default));
        db.ChangeTracker.Clear();
        Assert.False(await db.Outbox.AnyAsync(x => x.Id == eventId));
        Assert.False(await db.Contacts.AnyAsync(x => x.Id == duplicate.Id));
    }

    [Fact]
    public async Task Swagger_and_health_are_accessible()
    {
        using var client = fixture.Client();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health")).StatusCode);
        var swagger = await client.GetStringAsync("/swagger/v1/swagger.json");
        Assert.Contains("/api/contacts", swagger);
        Assert.Contains("/api/auth/login", swagger);
    }
}
