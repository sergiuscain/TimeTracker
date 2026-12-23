using System.Data.Common;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore.Diagnostics;
using TimeTracker.Core.Services;

namespace TimeTracker.Infrastructure.Persistence;

internal sealed class LegacyApplicationNameFunction : DbConnectionInterceptor
{
    internal static readonly LegacyApplicationNameFunction Instance = new();

    private static void Register(DbConnection connection)
    {
        if (connection is SqliteConnection sqlite)
        {
            sqlite.CreateFunction<string, string?>("timetracker_legacy_application_name", name =>
            {
                string trimmed = name.Trim();
                return trimmed.Length == 0 || TrackedResource.IsWebsite(trimmed)
                    ? null
                    : TrackedResource.NormalizeTaskName(trimmed);
            }, isDeterministic: true);
        }
    }

    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData) =>
        Register(connection);

    public override Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        Register(connection);
        return Task.CompletedTask;
    }
}
