using Application.Abstractions.Messaging;
using Application.Abstractions.Persistence;
using Application.Abstractions.Storage;
using Application.Options;
using BuildingBlocks.Events;
using BuildingBlocks.Messaging;
using Infrastructure.Database;
using Infrastructure.Database.Repositories;
using Infrastructure.Messaging;
using Infrastructure.Options;
using Infrastructure.Storage;
using Infrastructure.Workers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Infrastructure.DependencyInjection;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<StorageOptions>(configuration.GetSection(StorageOptions.SectionName));
        services.Configure<CheckpointOptions>(configuration.GetSection(CheckpointOptions.SectionName));
        services.Configure<HostingOptions>(configuration.GetSection(HostingOptions.SectionName));

        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(configuration.GetConnectionString("DefaultConnection")));

        services.AddScoped<IProcessamentoRepository, ProcessamentoRepository>();
        services.AddScoped<IOutboxRepository, OutboxRepository>();
        services.AddScoped<IInboxRepository, InboxRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddSingleton<IProcessamentoEventFactory, ProcessamentoEventFactory>();

        var isTesting = string.Equals(
            configuration["ASPNETCORE_ENVIRONMENT"],
            "Testing",
            StringComparison.OrdinalIgnoreCase);

        var useInMemoryStorage = configuration.GetValue("Storage:UseInMemory", false) || isTesting;

        if (useInMemoryStorage)
        {
            services.AddSingleton<IObjectStorage, InMemoryObjectStorage>();
        }
        else
        {
            services.AddSingleton<IObjectStorage, GcsObjectStorage>();
        }

        var useInMemoryPubSub = configuration.GetValue("PubSub:UseInMemory", false) || isTesting;

        services.AddBuildingBlocksMessaging(options =>
        {
            options.ProjectId = configuration["PubSub:ProjectId"] ?? "fiap-x-vcosta";
        });

        if (useInMemoryPubSub)
        {
            services.RemoveAll<IPubSubTransport>();
            services.AddSingleton<InMemoryPubSubTransport>();
            services.AddSingleton<IPubSubTransport>(sp => sp.GetRequiredService<InMemoryPubSubTransport>());
        }

        var runWorkers = configuration.GetValue("Hosting:RunWorkers", true);
        if (runWorkers)
        {
            services.AddHostedService<OutboxRelayHostedService>();
        }

        return services;
    }
}
