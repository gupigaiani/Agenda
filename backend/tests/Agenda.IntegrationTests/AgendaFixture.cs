using System.Net.Http.Json;
using Agenda.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace Agenda.IntegrationTests;

public sealed class AgendaFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly RabbitMqContainer rabbit = new RabbitMqBuilder("rabbitmq:4-alpine").Build();
    private IHost? workers;
    public string ConnectionString => postgres.GetConnectionString();
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Database", ConnectionString);
        builder.UseSetting("Swagger:Enabled", "true");
        builder.UseSetting("RateLimit:AuthPermitLimit", "1000");
        builder.UseSetting("Logging:LogLevel:Default", "Warning");
    }
    public async Task InitializeAsync()
    {
        await Task.WhenAll(postgres.StartAsync(), rabbit.StartAsync());
        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AgendaDbContext>().Database.MigrateAsync();
        workers = Host.CreateDefaultBuilder().ConfigureAppConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Database"] = ConnectionString,
            ["RabbitMQ:Host"] = rabbit.Hostname,
            ["RabbitMQ:Port"] = rabbit.GetMappedPublicPort(5672).ToString(),
            ["RabbitMQ:Username"] = "rabbitmq",
            ["RabbitMQ:Password"] = "rabbitmq",
            ["Logging:LogLevel:Default"] = "Warning"
        })).ConfigureServices((context, services) =>
        {
            services.AddInfrastructure(context.Configuration);
            services.AddHostedService<OutboxPublisher>();
            services.AddHostedService<AuditWorker>();
        }).Build();
        await workers.StartAsync();
    }
    async Task IAsyncLifetime.DisposeAsync()
    {
        if (workers is not null) { await workers.StopAsync(); workers.Dispose(); }
        await DisposeAsync();
        await rabbit.DisposeAsync();
        await postgres.DisposeAsync();
    }
    public HttpClient Client() => CreateClient(new() { AllowAutoRedirect = false, HandleCookies = true });
    public async Task<HttpClient> RegisteredClient()
    {
        var client = Client();
        var response = await Send(client, HttpMethod.Post, "/api/auth/register", new { email = $"user-{Guid.NewGuid():N}@example.com", password = "Strong123!" });
        response.EnsureSuccessStatusCode();
        return client;
    }
    public static async Task<HttpResponseMessage> Send(HttpClient client, HttpMethod method, string url, object? body = null)
    {
        var csrf = await client.GetFromJsonAsync<Csrf>("/api/auth/csrf");
        var request = new HttpRequestMessage(method, url);
        request.Headers.Add("X-CSRF-TOKEN", csrf!.Token);
        if (body is not null) request.Content = JsonContent.Create(body);
        return await client.SendAsync(request);
    }
    private sealed record Csrf(string Token);
}
