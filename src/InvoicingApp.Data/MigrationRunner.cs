using System.Globalization;
using System.Text;
using Microsoft.Data.Sqlite;

namespace InvoicingApp.Data;

/// <summary>Sequential embedded-SQL migration runner. Each script applies once, in a transaction.</summary>
public static class MigrationRunner
{
    public static void Apply(SqliteConnection connection)
    {
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                CREATE TABLE IF NOT EXISTS _schema_migrations (
                    version INTEGER PRIMARY KEY,
                    applied_at TEXT NOT NULL
                );
                """;
            command.ExecuteNonQuery();
        }

        var applied = new HashSet<int>();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT version FROM _schema_migrations";
            using var reader = command.ExecuteReader();
            while (reader.Read())
                applied.Add(reader.GetInt32(0));
        }

        foreach (var (version, sql) in LoadScripts().OrderBy(s => s.Version))
        {
            if (applied.Contains(version))
                continue;

            using var transaction = connection.BeginTransaction();
            try
            {
                using (var command = connection.CreateCommand())
                {
                    command.Transaction = transaction;
                    command.CommandText = sql;
                    command.ExecuteNonQuery();
                }

                using (var command = connection.CreateCommand())
                {
                    command.Transaction = transaction;
                    command.CommandText = "INSERT INTO _schema_migrations (version, applied_at) VALUES ($v, $t)";
                    command.Parameters.AddWithValue("$v", version);
                    command.Parameters.AddWithValue("$t", DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture));
                    command.ExecuteNonQuery();
                }

                transaction.Commit();
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        }
    }

    private static IEnumerable<(int Version, string Sql)> LoadScripts()
    {
        var assembly = typeof(MigrationRunner).Assembly;
        var prefix = $"{assembly.GetName().Name}.Migrations.";
        foreach (var name in assembly.GetManifestResourceNames())
        {
            if (!name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ||
                !name.EndsWith(".sql", StringComparison.OrdinalIgnoreCase))
                continue;

            var version = int.Parse(name[prefix.Length..].Split('_')[0], CultureInfo.InvariantCulture);
            using var stream = assembly.GetManifestResourceStream(name)!;
            using var reader = new StreamReader(stream, Encoding.UTF8);
            yield return (version, reader.ReadToEnd());
        }
    }
}
