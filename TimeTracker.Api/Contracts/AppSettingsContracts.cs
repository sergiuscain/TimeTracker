using System.ComponentModel.DataAnnotations;

namespace TimeTracker.Api.Contracts;

public sealed record AppSettingsResponse(
    string ConnectionString,
    int GracePeriodSeconds,
    int MinActiveSessionDurationSeconds,
    bool LaunchAtStartup,
    string? Theme,
    string? CloseBehavior,
    bool BrowserFallback,
    bool JournalUntrackedDomains);

public sealed class UpdateAppSettingsRequest
{
    [Required, StringLength(1024, MinimumLength = 1)]
    public string ConnectionString { get; init; } = string.Empty;

    [Range(0, 3600)]
    public int GracePeriodSeconds { get; init; }

    [Range(0, 3600)]
    public int MinActiveSessionDurationSeconds { get; init; }

    public bool BrowserFallback { get; init; }
    public bool JournalUntrackedDomains { get; init; }
    public bool LaunchAtStartup { get; init; }

    [Required]
    public string Theme { get; init; } = string.Empty;

    public string? CloseBehavior { get; init; }
}
