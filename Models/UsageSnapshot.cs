namespace ClaudeUsageHUD.Models;

public record UsageWindow(double? UtilizationPercent, DateTimeOffset? ResetsAt);

public record AccountInfo(
    string? DisplayName,
    string? OrganizationName,
    string? SeatTier,
    string? SubscriptionType);

public record UsageSnapshot(
    AccountInfo Account,
    UsageWindow? Session,
    UsageWindow? Week,
    DateTimeOffset FetchedAt);
