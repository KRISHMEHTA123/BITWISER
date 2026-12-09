using System.IO;
using System.Text.Json;

namespace PCGuardian.App.ViewModels;

internal sealed record AppPreferences(
    bool LiveMonitoring = true,
    int SamplingSeconds = 1,
    bool SavePerformanceHistory = true,
    bool PreferQuickScan = false,
    bool QuickScanAtLaunch = false,
    string Accent = "Violet",
    string? ReportFolder = null)
{
    public static async Task<AppPreferences> LoadAsync(string path)
    {
        if (!File.Exists(path)) return new AppPreferences();
        await using var stream = File.OpenRead(path);
        return await JsonSerializer.DeserializeAsync<AppPreferences>(stream)
            ?? throw new InvalidDataException("Preferences file is empty.");
    }

    public async Task SaveAsync(string path)
    {
        var stagingPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await File.WriteAllTextAsync(stagingPath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(stagingPath, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(stagingPath)) File.Delete(stagingPath);
        }
    }
}
