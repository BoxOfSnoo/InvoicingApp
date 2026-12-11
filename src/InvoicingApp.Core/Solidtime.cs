using System;
using System.Collections.Generic;
using System.Globalization;

namespace InvoicingApp.Core;

/// <summary>One unbilled time entry as returned by the extraction script. Columns are read by name; extras are ignored.</summary>
public sealed record SolidtimeEntry(
    string Project,
    string TaskDate,
    decimal Hours,
    string Description,
    string TimeSpent,
    decimal? BillableRate);

public enum SolidtimeConnectionMode { Database, Api }

public enum SolidtimeAuthMode { Token, OAuth }

public sealed record SolidtimeSettings(
    string Host, int Port, string Database, string User, string Password, string Script,
    SolidtimeConnectionMode ConnectionMode = SolidtimeConnectionMode.Database,
    string ApiEndpoint = "",
    SolidtimeAuthMode AuthMode = SolidtimeAuthMode.Token,
    string ApiToken = "",
    string OAuthClientId = "",
    string OAuthAccessToken = "",
    string OAuthRefreshToken = "",
    DateTimeOffset OAuthExpiresAt = default,
    string ApiOrganizationId = "",
    int RoundingIncrementMinutes = 15,
    RoundingDirection RoundingDirection = RoundingDirection.Up)
{
    /// <summary>Bearer token for API calls: the personal token, or the OAuth access token. Trimmed — pasted tokens pick up stray whitespace that turns into a 401.</summary>
    public string BearerToken => (AuthMode == SolidtimeAuthMode.OAuth ? OAuthAccessToken : ApiToken).Trim();
}

public interface ISolidtimeConnector
{
    /// <summary>Opens a read-only session. Returns an error message, or null on success.</summary>
    string? TestConnection(SolidtimeSettings settings);

    /// <summary>Runs the extraction script. Throws InvalidOperationException when the script fails or returns unexpected columns.</summary>
    IReadOnlyList<SolidtimeEntry> RunScript(SolidtimeSettings settings);
}

public static class SolidtimeDefaults
{
    /// <summary>Editable default extraction script. Must return columns BY NAME:
    /// project, task_date, hours_decimal, description, time_spent, billable_rate.
    /// Unbilled = billable entries with empty tags; you tag entries in solidtime after invoicing.
    /// Replace with your own script in Settings if your solidtime schema differs.</summary>
    public const string Script = """
        SELECT
            p.name AS project,
            to_char(te.start, 'Mon DD') AS task_date,
            -- quarter-hour ceiling with 5-minute grace
            CEILING((EXTRACT(EPOCH FROM (te."end" - te.start)) / 60.0 - 5) / 15.0) / 4.0 AS hours_decimal,
            te.description AS description,
            to_char(te."end" - te.start, 'HH24:MI') AS time_spent,
            te.billable_rate AS billable_rate
        FROM time_entries te
        JOIN projects p ON p.id = te.project_id
        WHERE te.is_billable
          AND te.tags = '[]'::jsonb
        ORDER BY p.name, te.start;
        """;

    public static SolidtimeSettings FromAppSettings(AppSettings settings) =>
        new(settings.SolidtimeHost, settings.SolidtimePort, settings.SolidtimeDatabase,
            settings.SolidtimeUser, settings.SolidtimePassword,
            string.IsNullOrWhiteSpace(settings.SolidtimeScript) ? Script : settings.SolidtimeScript)
        {
            ConnectionMode = settings.SolidtimeConnectionType.Equals("api", StringComparison.OrdinalIgnoreCase)
                ? SolidtimeConnectionMode.Api : SolidtimeConnectionMode.Database,
            ApiEndpoint = settings.SolidtimeApiEndpoint,
            AuthMode = settings.SolidtimeAuthMode.Equals("oauth", StringComparison.OrdinalIgnoreCase)
                ? SolidtimeAuthMode.OAuth : SolidtimeAuthMode.Token,
            ApiToken = settings.SolidtimeApiToken,
            OAuthClientId = settings.SolidtimeOAuthClientId,
            OAuthAccessToken = settings.SolidtimeOAuthAccessToken,
            OAuthRefreshToken = settings.SolidtimeOAuthRefreshToken,
            OAuthExpiresAt = settings.SolidtimeOAuthExpiresAt,
            ApiOrganizationId = settings.SolidtimeApiOrganizationId,
        };
}

/// <summary>Customer rounding for tracked time. Up reproduces the historical quarter-hour ceiling with a 5-minute grace.</summary>
public static class SolidtimeRounding
{
    public static decimal Round(long durationSeconds, int incrementMinutes, RoundingDirection direction)
    {
        if (incrementMinutes <= 0) return (decimal)durationSeconds / 3600m;
        var inc = incrementMinutes * 60L;
        var units = direction == RoundingDirection.Up
            ? Math.Max(0L, (long)Math.Ceiling((durationSeconds - 300.0) / inc))
            : (long)Math.Round((double)durationSeconds / inc, MidpointRounding.AwayFromZero);
        return units * incrementMinutes / 60m;
    }
}

/// <summary>solidtime URL bases: v1 routes live under {origin}/api, Passport OAuth routes on the origin itself.
/// Users may enter the endpoint with or without the /api suffix; both forms normalize to one base each.</summary>
public static class SolidtimeUrls
{
    /// <summary>v1 API base: the origin with exactly one trailing "/api".</summary>
    public static string Api(string endpoint)
    {
        var origin = endpoint.Trim().TrimEnd('/');
        return origin.EndsWith("/api", StringComparison.OrdinalIgnoreCase) ? origin : origin + "/api";
    }

    /// <summary>OAuth base: the origin with any trailing "/api" removed.</summary>
    public static string Auth(string endpoint)
    {
        var origin = endpoint.Trim().TrimEnd('/');
        return origin.EndsWith("/api", StringComparison.OrdinalIgnoreCase) ? origin[..^"/api".Length] : origin;
    }
}

/// <summary>Projection of selected entries into one summary line per project, each with one child line per entry; the children roll into their project's summary.</summary>
public static class SolidtimeProjection
{
    /// <summary>One summary line per project (qty = that project's hours, price = its own blended
    /// rate) with one child line per entry. Each project's blended rate is its entries' effective
    /// amount divided by its hours, so qty × rate equals the exact sum of that project's entries.
    /// Entry rate falls back to the customer rate.</summary>
    public static IReadOnlyList<InvoiceLine> ToLines(IReadOnlyList<SolidtimeEntry> entries, decimal customerRate)
    {
        var lines = new List<InvoiceLine>();
        // GroupBy keeps first-seen order, so the script's ORDER BY p.name carries through.
        foreach (var group in entries.GroupBy(e => e.Project))
        {
            var hours = group.Sum(e => e.Hours);
            var blended = hours == 0 ? 0 : group.Sum(e => e.Hours * (e.BillableRate ?? customerRate)) / hours;
            lines.Add(new() { Description = group.Key, UnitPrice = blended });
            foreach (var entry in group)
            {
                var line = new InvoiceLine
                {
                    Quantity = entry.Hours,
                    UnitPrice = entry.BillableRate ?? customerRate,
                    Level = 1,
                };
                // TaskDate is a "Mon DD" string without a year; the entry's year is unknown
                // to the extraction script, so the current year is assumed.
                if (DateOnly.TryParse($"{entry.TaskDate} {DateTime.Today.Year}", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                {
                    line.Date = date;
                    line.Description = $"{entry.Description} ({entry.TimeSpent})";
                }
                else
                {
                    // Unrecognized date strings keep the old single-text form.
                    line.Description = Detail(entry);
                }
                lines.Add(line);
            }
        }
        InvoiceLineHierarchy.Apply(lines);
        return lines;
    }

    public static string Detail(SolidtimeEntry entry) => $"{entry.TaskDate} – {entry.Description} ({entry.TimeSpent})";
}
