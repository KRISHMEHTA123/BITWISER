using Serilog;

namespace PCGuardian.Infrastructure.Logging;

public static class GuardianLogging
{
    public static ILogger Configure(string applicationDataDirectory)
    {
        Directory.CreateDirectory(applicationDataDirectory);
        return new LoggerConfiguration()
            .MinimumLevel.Information()
            .Enrich.WithProperty("Application", "PCGuardian")
            .WriteTo.File(
                Path.Combine(applicationDataDirectory, "pcguardian-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 14,
                shared: true)
            .CreateLogger();
    }
}
