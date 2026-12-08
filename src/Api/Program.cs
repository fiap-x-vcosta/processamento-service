var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

app.MapGet("/processamento/health", () => Results.Ok(new { status = "ok" }));

app.Run();

public partial class Program;
