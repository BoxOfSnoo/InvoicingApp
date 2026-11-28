using System.Collections.Generic;

namespace InvoicingApp.Core;

/// <summary>One unbilled time entry as returned by the extraction script. Columns are read by name; extras are ignored.</summary>
public sealed record SolidtimeEntry(
    string Project,
    string TaskDate,
    decimal Hours,
    string Description,
    string TimeSpent,
    decimal? BillableRate);

public sealed record SolidtimeSettings(string Host, int Port, string Database, string User, string Password, string Script);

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
            string.IsNullOrWhiteSpace(settings.SolidtimeScript) ? Script : settings.SolidtimeScript);
}

/// <summary>Projection of selected entries into a summary line plus one child line per entry; the children roll into the summary.</summary>
public static class SolidtimeProjection
{
    /// <summary>Summary line (qty = total hours, price = blended rate) with one child line per entry.
    /// The blended rate is the effective entry amount divided by total hours, so qty × rate equals
    /// the exact sum of the entries. Entry rate falls back to the customer rate. All entries share one
    /// project name, else the summary is left for the user to title.</summary>
    public static IReadOnlyList<InvoiceLine> ToLines(IReadOnlyList<SolidtimeEntry> entries, decimal customerRate)
    {
        var hours = entries.Sum(e => e.Hours);
        var blended = hours == 0 ? 0 : entries.Sum(e => e.Hours * (e.BillableRate ?? customerRate)) / hours;
        var lines = new List<InvoiceLine>
        {
            new()
            {
                Description = entries.Select(e => e.Project).Distinct().Count() == 1 ? entries[0].Project : "",
                UnitPrice = blended,
            },
        };
        foreach (var entry in entries)
            lines.Add(new InvoiceLine
            {
                Description = Detail(entry),
                Quantity = entry.Hours,
                UnitPrice = entry.BillableRate ?? customerRate,
                Level = 1,
            });
        InvoiceLineHierarchy.Apply(lines);
        return lines;
    }

    public static string Detail(SolidtimeEntry entry) => $"{entry.TaskDate} – {entry.Description} ({entry.TimeSpent})";
}
