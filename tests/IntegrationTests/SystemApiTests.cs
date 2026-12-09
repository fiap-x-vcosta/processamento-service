using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Domain.Entities;
using Infrastructure.Database;
using IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace IntegrationTests;

[Collection(nameof(IntegrationFixture))]
public sealed class SystemApiTests(CustomWebApplicationFactory factory)
{
    [Fact]
    public async Task Progresso_ComServiceKey_RetornaDados()
    {
        var videoId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        await SeedAsync(videoId, userId, totalFrames: 300);

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Service-Key", CustomWebApplicationFactory.ServiceAuthKey);

        var response = await client.GetAsync(
            $"/system/processamento/videos/{videoId}/progresso?userId={userId:D}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(videoId, body.GetProperty("videoId").GetGuid());
        Assert.Equal(300, body.GetProperty("totalFrames").GetInt32());
    }

    [Fact]
    public async Task Progresso_OutroUsuario_NotFound()
    {
        var videoId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        await SeedAsync(videoId, userId, totalFrames: 300);

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Service-Key", CustomWebApplicationFactory.ServiceAuthKey);

        var response = await client.GetAsync(
            $"/system/processamento/videos/{videoId}/progresso?userId={Guid.NewGuid():D}");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Cancelamento_Aceito()
    {
        var videoId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        await SeedAsync(videoId, userId, totalFrames: 90);

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Service-Key", CustomWebApplicationFactory.ServiceAuthKey);

        var response = await client.PostAsJsonAsync(
            $"/system/processamento/videos/{videoId}/cancelamento",
            new { videoId, userId });

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
    }

    [Fact]
    public async Task SemServiceKey_Unauthorized()
    {
        var client = factory.CreateClient();
        var response = await client.GetAsync($"/system/processamento/videos/{Guid.NewGuid()}/progresso");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private async Task SeedAsync(Guid videoId, Guid userId, int totalFrames)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Processamentos.Add(Processamento.Criar(videoId, userId, totalFrames, "https://signed.read", DateTimeOffset.UtcNow));
        await db.SaveChangesAsync();
    }
}
