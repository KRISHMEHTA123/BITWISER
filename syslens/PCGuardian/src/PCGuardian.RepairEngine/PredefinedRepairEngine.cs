using System.Diagnostics;
using System.ComponentModel;
using System.Text.Json;
using PCGuardian.Core.Interfaces;
using PCGuardian.Core.Models;

namespace PCGuardian.RepairEngine;

public sealed class PredefinedRepairEngine(IPrivilegeService privilegeService) : IRepairEngine
{
    private static readonly IReadOnlyList<RepairOperationDefinition> Operations =
    [
        new("sfc.verify", "Verify Windows system files", "Checks protected system files without repairing them.", RepairRisk.Low, PermissionRequirement.Administrator, "sfc.exe", ["/verifyonly"], "SFC completes and its output is reviewed.", true, true),
        new("dism.scan-health", "Scan component store health", "Scans the Windows component store without changing it.", RepairRisk.Low, PermissionRequirement.Administrator, "dism.exe", ["/Online", "/Cleanup-Image", "/ScanHealth"], "DISM completes and its output is reviewed.", true, true),
        new("network.flush-dns", "Clear DNS cache", "Clears the local DNS resolver cache when a DNS issue has been diagnosed.", RepairRisk.Low, PermissionRequirement.StandardUser, "ipconfig.exe", ["/flushdns"], "The DNS cache is cleared.", true),
        new("disk.scan", "Scan a disk for file-system errors", "Runs a non-destructive online scan of the system volume.", RepairRisk.Moderate, PermissionRequirement.StandardUser, "chkdsk.exe", ["C:", "/scan"], "CHKDSK completes without scheduling a repair.", true, true),
        new("windows-update.download-drivers", "Download available Windows driver updates", "Searches Windows Update for applicable driver packages and downloads them without installing or rebooting.", RepairRisk.Moderate, PermissionRequirement.StandardUser, "powershell.exe", ["-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-Command", "$session = New-Object -ComObject Microsoft.Update.Session; $searcher = $session.CreateUpdateSearcher(); $result = $searcher.Search(\"IsInstalled=0 and Type='Driver' and IsHidden=0\"); if ($result.Updates.Count -eq 0) { Write-Output 'No applicable driver updates were offered by Windows Update.'; exit 0 }; $updates = New-Object -ComObject Microsoft.Update.UpdateColl; foreach ($update in $result.Updates) { if (-not $update.EulaAccepted) { $update.AcceptEula() }; [void]$updates.Add($update); Write-Output $update.Title }; $downloader = $session.CreateUpdateDownloader(); $downloader.Updates = $updates; $download = $downloader.Download(); Write-Output (\"Windows Update download result: {0}; updates: {1}\" -f $download.ResultCode, $updates.Count); if ($download.ResultCode -eq 2 -or $download.ResultCode -eq 3) { exit 0 } else { exit 1 }"], "Driver packages are downloaded to the Windows Update cache; installation remains a separate Windows Update action.", true)
    ];

    public IReadOnlyList<RepairOperationDefinition> GetAvailableOperations() => Operations;

    public async Task<RepairExecutionResult> ExecuteAsync(RepairExecutionRequest request, CancellationToken cancellationToken = default)
    {
        var operation = Operations.FirstOrDefault(item => string.Equals(item.Id, request.OperationId, StringComparison.OrdinalIgnoreCase));
        if (operation is null)
        {
            return NotStarted(request.OperationId, "The requested operation is not approved by the repair catalog.");
        }

        if (operation.RequiresExplicitConfirmation && !request.Confirmed)
        {
            return NotStarted(operation.Id, "Explicit user confirmation is required before this operation can run.");
        }

        if (operation.Permission == PermissionRequirement.Administrator && !privilegeService.IsAdministrator)
            return await ExecuteElevatedAsync(operation, cancellationToken);

        var startInfo = new ProcessStartInfo
        {
            FileName = operation.Executable,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (var argument in operation.Arguments) startInfo.ArgumentList.Add(argument);

        using var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
        try
        {
            if (!process.Start()) return NotStarted(operation.Id, "Windows did not start the approved operation.");
            var outputTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var errorTask = process.StandardError.ReadToEndAsync(cancellationToken);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromMinutes(30));
            await process.WaitForExitAsync(timeout.Token);
            var output = await outputTask;
            var error = await errorTask;
            var succeeded = process.ExitCode == 0;
            var message = succeeded
                ? "Operation completed; review the captured result."
                : operation.IsDiagnosticOnly
                    ? "Diagnostic command completed and reported findings in its output."
                    : "Operation returned a failure exit code.";
            return new RepairExecutionResult(operation.Id, true, succeeded, process.ExitCode, output, error, message, false, !operation.IsDiagnosticOnly && succeeded);
        }
        catch (OperationCanceledException)
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); } catch { }
            return new RepairExecutionResult(operation.Id, true, false, null, string.Empty, string.Empty, "Operation was cancelled or exceeded its timeout.", true, false);
        }
        catch (Exception ex)
        {
            return new RepairExecutionResult(operation.Id, false, false, null, string.Empty, string.Empty, ex.Message, false, false);
        }
    }

    private static RepairExecutionResult NotStarted(string operationId, string message) => new(operationId, false, false, null, string.Empty, string.Empty, message, false, false);

    private static async Task<RepairExecutionResult> ExecuteElevatedAsync(RepairOperationDefinition operation, CancellationToken cancellationToken)
    {
        var helperPath = Path.Combine(AppContext.BaseDirectory, "PCGuardian.ElevatedHelper.exe");
        if (!File.Exists(helperPath)) return NotStarted(operation.Id, "Administrator permission is required, but the elevated helper is not installed with this build.");
        var resultPath = Path.Combine(Path.GetTempPath(), $"pcguardian-repair-{Guid.NewGuid():N}.json");
        var startInfo = new ProcessStartInfo
        {
            FileName = helperPath,
            Verb = "runas",
            UseShellExecute = true,
            Arguments = $"--operation {Quote(operation.Id)} --result {Quote(resultPath)}"
        };
        try
        {
            using var process = Process.Start(startInfo);
            if (process is null) return NotStarted(operation.Id, "Windows could not start the elevated helper.");
            await process.WaitForExitAsync(cancellationToken);
            if (!File.Exists(resultPath))
                return process.ExitCode == 1223
                    ? NotStarted(operation.Id, "Administrator approval was cancelled; no operation was run.")
                    : NotStarted(operation.Id, "The elevated helper exited without returning a result.");
            var json = await File.ReadAllTextAsync(resultPath, cancellationToken);
            return JsonSerializer.Deserialize<RepairExecutionResult>(json) ?? NotStarted(operation.Id, "The elevated helper returned an unreadable result.");
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            return NotStarted(operation.Id, "Administrator approval was cancelled; no operation was run.");
        }
        catch (OperationCanceledException)
        {
            return new RepairExecutionResult(operation.Id, true, false, null, string.Empty, string.Empty, "The elevated operation was cancelled.", true, false);
        }
        catch (Exception ex)
        {
            return NotStarted(operation.Id, $"The elevated helper could not run: {ex.Message}");
        }
        finally
        {
            try { if (File.Exists(resultPath)) File.Delete(resultPath); } catch { }
        }
    }

    private static string Quote(string value) => $"\"{value.Replace("\"", "\\\"")}\"";
}
