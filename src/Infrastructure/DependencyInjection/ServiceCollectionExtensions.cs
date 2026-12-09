using Application.Abstractions.Media;
using Application.Abstractions.Messaging;
using Application.Abstractions.Persistence;
using Application.Abstractions.Storage;
using Application.Options;
using BuildingBlocks.Events;
using BuildingBlocks.Messaging;
using Infrastructure.Database;
using Infrastructure.Database.Repositories;
using Infrastructure.Media;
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
        services.Configure<WorkerOptions>(configuration.GetSection(WorkerOptions.SectionName));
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
        var useStubMedia = configuration.GetValue("Media:UseStub", false) || useInMemoryStorage;

        if (useInMemoryStorage)
        {
            services.AddSingleton<IObjectStorage, InMemoryObjectStorage>();
        }
        else
        {
            services.AddSingleton<IObjectStorage, GcsObjectStorage>();
        }

        if (useStubMedia)
        {
            services.AddSingleton<IFrameExtractor, StubFrameExtractor>();
            services.AddSingleton<IOriginalDownloader, StubOriginalDownloader>();
        }
        else
        {
            services.AddSingleton<IFrameExtractor, FfmpegFrameExtractor>();
            services.AddHttpClient<IOriginalDownloader, HttpOriginalDownloader>();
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
            services.AddSingleton<IPubSubTransport>(sp =>
            {
                var memory = sp.GetRequiredService<InMemoryPubSubTransport>();
                var hosting = configuration.GetSection(HostingOptions.SectionName).Get<HostingOptions>()
                    ?? new HostingOptions();
                memory.BindSubscription(TopicIds.UploadVideoAtualizado, hosting.UploadVideoSubscriptionId);
                memory.BindSubscription(TopicIds.CancelamentoSolicitado, hosting.CancelamentoSubscriptionId);
                return memory;
            });
        }

        var hosting = configuration.GetSection(HostingOptions.SectionName).Get<HostingOptions>()
            ?? new HostingOptions();
        var runWorkers = configuration.GetValue("Hosting:RunWorkers", hosting.RunWorkers);

        if (runWorkers)
        {
            services.AddHostedService<OutboxRelayHostedService>();
            services.AddHostedService<ProcessamentoWorkerHostedService>();
        }

        if (configuration.GetValue("Hosting:ConsumeUploadVideo", hosting.ConsumeUploadVideo))
        {
            services.AddEventSubscriptionWorker<UploadVideoAtualizadoData, UploadVideoAtualizadoConsumer>(
                hosting.UploadVideoSubscriptionId);
        }

        if (configuration.GetValue("Hosting:ConsumeCancelamento", hosting.ConsumeCancelamento))
        {
            services.AddEventSubscriptionWorker<CancelamentoSolicitadoData, CancelamentoSolicitadoConsumer>(
                hosting.CancelamentoSubscriptionId);
        }

        return services;
    }
}
