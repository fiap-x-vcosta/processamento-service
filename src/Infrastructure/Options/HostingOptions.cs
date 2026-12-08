namespace Infrastructure.Options;

public sealed class HostingOptions
{
    public const string SectionName = "Hosting";

    public bool RunWorkers { get; set; } = true;

    public bool MigrateOnStartup { get; set; } = true;
}
