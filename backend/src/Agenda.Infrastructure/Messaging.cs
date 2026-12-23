using System.Text;
using System.Text.Json;
using Agenda.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Agenda.Infrastructure;

public sealed class RabbitOptions
{
    public string Host { get; set; } = "localhost";
    public string Username { get; set; } = "agenda";
    public string Password { get; set; } = "";
    public int Port { get; set; } = 5672;
}
public static class RabbitTopology
{
    public const string Exchange = "agenda.contacts";
    public const string Queue = "agenda.audit";
    public const string DeadExchange = "agenda.dead";
    public static async Task Declare(IChannel channel, CancellationToken ct)
    {
        await channel.ExchangeDeclareAsync(Exchange, ExchangeType.Fanout, durable: true, cancellationToken: ct);
        await channel.ExchangeDeclareAsync(DeadExchange, ExchangeType.Fanout, durable: true, cancellationToken: ct);
        await channel.QueueDeclareAsync("agenda.audit.dead", true, false, false, cancellationToken: ct);
        await channel.QueueBindAsync("agenda.audit.dead", DeadExchange, "", cancellationToken: ct);
        await channel.QueueDeclareAsync(Queue, true, false, false,
            new Dictionary<string, object?> { ["x-dead-letter-exchange"] = DeadExchange }, cancellationToken: ct);
        await channel.QueueBindAsync(Queue, Exchange, "", cancellationToken: ct);
    }
    public static ConnectionFactory Factory(RabbitOptions options) => new()
    {
        HostName = options.Host, Port = options.Port, UserName = options.Username, Password = options.Password,
        AutomaticRecoveryEnabled = true, ClientProvidedName = "agenda-worker"
    };
}
public sealed class AuditConsumer(AgendaDbContext db)
{
    public async Task Consume(ContactChanged message, CancellationToken ct)
    {
        // Atomic deduplication handles concurrent and repeated deliveries.
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "Audit" ("EventId", "ContactId", "OwnerId", "Action", "OccurredAt")
            VALUES ({message.EventId}, {message.ContactId}, {message.OwnerId}, {message.Action}, {message.OccurredAt})
            ON CONFLICT ("EventId") DO NOTHING
            """, ct);
    }
}
public sealed class OutboxPublisher(IServiceScopeFactory scopes, IOptions<RabbitOptions> options, ILogger<OutboxPublisher> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var connection = await RabbitTopology.Factory(options.Value).CreateConnectionAsync(stoppingToken);
                await using var channel = await connection.CreateChannelAsync(new CreateChannelOptions(true, true), stoppingToken);
                await RabbitTopology.Declare(channel, stoppingToken);
                while (!stoppingToken.IsCancellationRequested)
                {
                    using var scope = scopes.CreateScope();
                    var db = scope.ServiceProvider.GetRequiredService<AgendaDbContext>();
                    await using var transaction = await db.Database.BeginTransactionAsync(stoppingToken);
                    var messages = await db.Outbox.FromSqlRaw("""
                        SELECT * FROM "Outbox" WHERE "PublishedAt" IS NULL
                        ORDER BY "OccurredAt" LIMIT 20 FOR UPDATE SKIP LOCKED
                        """).ToListAsync(stoppingToken);
                    foreach (var message in messages)
                    {
                        await channel.BasicPublishAsync(RabbitTopology.Exchange, "", true,
                            new BasicProperties { Persistent = true, MessageId = message.Id.ToString(), ContentType = "application/json" },
                            Encoding.UTF8.GetBytes(message.Payload), stoppingToken);
                        message.PublishedAt = DateTimeOffset.UtcNow;
                    }
                    await db.SaveChangesAsync(stoppingToken);
                    await transaction.CommitAsync(stoppingToken);
                    await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Falha ao publicar outbox; nova tentativa em 5 segundos.");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }
}
public sealed class AuditWorker(IServiceScopeFactory scopes, IOptions<RabbitOptions> options, ILogger<AuditWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var connection = await RabbitTopology.Factory(options.Value).CreateConnectionAsync(stoppingToken);
                await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);
                await RabbitTopology.Declare(channel, stoppingToken);
                await channel.BasicQosAsync(0, 1, false, stoppingToken);
                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.ReceivedAsync += async (_, delivery) =>
                {
                    try
                    {
                        var message = JsonSerializer.Deserialize<ContactChanged>(delivery.Body.Span) ?? throw new JsonException("Evento vazio.");
                        if (message.EventId == Guid.Empty || message.ContactId == Guid.Empty || string.IsNullOrWhiteSpace(message.OwnerId)
                            || message.Action is not ("created" or "updated" or "deleted")) throw new JsonException("Evento inválido.");
                        using var scope = scopes.CreateScope();
                        await scope.ServiceProvider.GetRequiredService<AuditConsumer>().Consume(message, stoppingToken);
                        await channel.BasicAckAsync(delivery.DeliveryTag, false, stoppingToken);
                    }
                    catch (JsonException ex)
                    {
                        logger.LogError(ex, "Mensagem inválida enviada para dead-letter.");
                        await channel.BasicNackAsync(delivery.DeliveryTag, false, false, stoppingToken);
                    }
                    catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                    {
                        logger.LogWarning(ex, "Falha transitória no histórico; mensagem será reentregue.");
                        await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
                        await channel.BasicNackAsync(delivery.DeliveryTag, false, true, stoppingToken);
                    }
                };
                await channel.BasicConsumeAsync(RabbitTopology.Queue, false, consumer, stoppingToken);
                await Task.Delay(Timeout.Infinite, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Consumidor indisponível; nova tentativa em 5 segundos.");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }
}
