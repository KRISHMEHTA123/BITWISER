namespace PCGuardian.Core.Models;

public sealed record HistoryActivity(DateTimeOffset Timestamp, string Category, string Status, string Description);
