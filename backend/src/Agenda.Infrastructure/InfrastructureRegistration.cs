using Agenda.Application;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Agenda.Infrastructure;

public static class InfrastructureRegistration
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        services.AddDbContext<AgendaDbContext>(options => options.UseNpgsql(config.GetConnectionString("Database")
            ?? throw new InvalidOperationException("Configure ConnectionStrings:Database.")));
        services.AddScoped<IContactRepository, ContactRepository>();
        services.AddScoped<AuditConsumer>();
        services.Configure<RabbitOptions>(config.GetSection("RabbitMQ"));
        return services;
    }
}
