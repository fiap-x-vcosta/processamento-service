namespace Application.Options;

public sealed class WorkerOptions
{
    public const string SectionName = "Worker";

    public int MaxAttempts { get; set; } = 5;

    public int LeaseSeconds { get; set; } = 120;

    public string InstanceId { get; set; } =
        Environment.GetEnvironmentVariable("HOSTNAME")
        ?? Environment.MachineName;
}
