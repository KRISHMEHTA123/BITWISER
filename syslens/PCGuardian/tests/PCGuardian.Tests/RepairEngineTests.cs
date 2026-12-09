using PCGuardian.Core.Interfaces;
using PCGuardian.Core.Models;
using PCGuardian.RepairEngine;

namespace PCGuardian.Tests;

public sealed class RepairEngineTests
{
    [Fact]
    public void Catalog_contains_only_predefined_safe_operation_ids()
    {
        var engine = new PredefinedRepairEngine(new FakePrivilegeService(false));
        var operations = engine.GetAvailableOperations();

        Assert.NotEmpty(operations);
        Assert.All(operations, operation =>
        {
            Assert.False(string.IsNullOrWhiteSpace(operation.Id));
            Assert.False(string.IsNullOrWhiteSpace(operation.Executable));
            Assert.True(operation.Arguments.Count > 0);
            Assert.True(operation.RequiresExplicitConfirmation);
        });
    }

    [Fact]
    public async Task Unconfirmed_operation_does_not_start_a_process()
    {
        var engine = new PredefinedRepairEngine(new FakePrivilegeService(true));

        var result = await engine.ExecuteAsync(new RepairExecutionRequest("network.flush-dns", false));

        Assert.False(result.Started);
        Assert.False(result.Succeeded);
        Assert.Contains("confirmation", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Administrator_operation_is_blocked_for_standard_user()
    {
        var engine = new PredefinedRepairEngine(new FakePrivilegeService(false));

        var result = await engine.ExecuteAsync(new RepairExecutionRequest("sfc.verify", true));

        Assert.False(result.Started);
        Assert.Contains("Administrator", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    private sealed class FakePrivilegeService(bool isAdministrator) : IPrivilegeService
    {
        public bool IsAdministrator { get; } = isAdministrator;
    }
}
