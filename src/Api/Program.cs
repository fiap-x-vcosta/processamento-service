using Api.Extensions;
using BuildingBlocks.Http.Logging;
using Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Serilog;
using Serilog.Formatting.Compact;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console(new RenderedCompactJsonFormatter())
    .CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.Host.UseSerilog(DatadogLogging.Configure);
    builder.Services.AddApiServices(builder.Configuration);
    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen(options =>
    {
        options.CustomSchemaIds(type => type.FullName?.Replace("+", ".", StringComparison.Ordinal) ?? type.Name);
    });

    var app = builder.Build();
    app.UseApiConfiguration();

    if (builder.Configuration.GetValue("Hosting:MigrateOnStartup", true))
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.MigrateAsync();
    }

    app.MapGet("/processamento/health", async (AppDbContext appDbContext) =>
    {
        var isDbOk = await appDbContext.Database.CanConnectAsync();
        return isDbOk ? Results.Text("OK") : Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
    });

    await app.RunAsync();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "Aplicação encerrada inesperadamente");
    throw;
}
finally
{
    await Log.CloseAndFlushAsync();
}

public partial class Program;
