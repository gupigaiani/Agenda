using Agenda.Infrastructure;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddHostedService<OutboxPublisher>();
builder.Services.AddHostedService<AuditWorker>();

var host = builder.Build();
host.Run();
