using System.Text.Json;
using PCGuardian.Core.Models;
using PCGuardian.RepairEngine;
using PCGuardian.Windows;

var operationId = ReadArgument("--operation");
var resultPath = ReadArgument("--result");
if (string.IsNullOrWhiteSpace(operationId) || string.IsNullOrWhiteSpace(resultPath)) return 2;

var engine = new PredefinedRepairEngine(new WindowsPrivilegeService());
var result = await engine.ExecuteAsync(new RepairExecutionRequest(operationId, true));
await File.WriteAllTextAsync(resultPath, JsonSerializer.Serialize(result));
return result.Started && result.Succeeded ? 0 : 1;

string? ReadArgument(string name)
{
    var index = Array.FindIndex(args, value => string.Equals(value, name, StringComparison.OrdinalIgnoreCase));
    return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
}
