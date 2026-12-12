using System;
using System.Collections.Generic;
using Npgsql;
using InvoicingApp.Core;

namespace InvoicingApp.Data;

/// <summary>Read-only solidtime access. The session is forced read-only
/// (default_transaction_read_only=on) and the app issues no writes.</summary>
public sealed class NpgsqlSolidtimeConnector : ISolidtimeConnector
{
    private static string ConnectionString(SolidtimeSettings settings) =>
        new NpgsqlConnectionStringBuilder
        {
            Host = settings.Host,
            Port = settings.Port,
            Database = settings.Database,
            Username = settings.User,
            Password = settings.Password,
        }.ToString();

    private static NpgsqlConnection OpenReadOnly(SolidtimeSettings settings)
    {
        var connection = new NpgsqlConnection(ConnectionString(settings));
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SET default_transaction_read_only = on";
        command.ExecuteNonQuery();
        return connection;
    }

    public string? TestConnection(SolidtimeSettings settings)
    {
        try
        {
            using var connection = OpenReadOnly(settings);
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT 1";
            command.ExecuteScalar();
            return null;
        }
        catch (Exception ex)
        {
            return ex.Message;
        }
    }

    public IReadOnlyList<SolidtimeEntry> RunScript(SolidtimeSettings settings)
    {
        try
        {
            using var connection = OpenReadOnly(settings);
            using var command = connection.CreateCommand();
            command.CommandText = settings.Script;
            using var reader = command.ExecuteReader();
            // solidtime_id is optional: custom scripts may omit it, and a missing id only
            // means the entry cannot be tagged after finalization.
            var idIndex = -1;
            try { idIndex = reader.GetOrdinal("solidtime_id"); }
            catch (IndexOutOfRangeException) { }
            var entries = new List<SolidtimeEntry>();
            while (reader.Read())
            {
                T Required<T>(string name, Func<object, T> convert)
                {
                    var index = reader.GetOrdinal(name);
                    return convert(reader.GetValue(index));
                }

                entries.Add(new SolidtimeEntry(
                    Required("project", v => Convert.ToString(v) ?? ""),
                    Required("task_date", v => Convert.ToString(v) ?? ""),
                    Required("hours_decimal", v => Convert.ToDecimal(v)),
                    Required("description", v => Convert.ToString(v) ?? ""),
                    Required("time_spent", v => Convert.ToString(v) ?? ""),
                    reader.IsDBNull(reader.GetOrdinal("billable_rate"))
                        ? null
                        : Required("billable_rate", v => Convert.ToDecimal(v) / 100m),
                    idIndex >= 0 && !reader.IsDBNull(idIndex)
                        ? Convert.ToString(reader.GetValue(idIndex))
                        : null));
            }

            return entries;
        }
        catch (IndexOutOfRangeException ex)
        {
            throw new InvalidOperationException(
                $"The script must return columns named project, task_date, hours_decimal, description, time_spent, billable_rate. ({ex.Message})");
        }
    }

    public void TagEntries(SolidtimeSettings settings, IReadOnlyList<string> entryIds, IReadOnlyList<string> tagNames) =>
        throw new InvalidOperationException(
            "Tagging solidtime entries requires API connection mode; direct database access is read-only.");
}
